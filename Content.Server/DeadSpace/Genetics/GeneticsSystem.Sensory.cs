// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeviceLinking.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Flash.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Item;
using Content.Shared.Storage.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private ActionBlockerSystem _rogueBlocker = default!;
    private static readonly EntProtoId EyelidButton = "ActionGeneEyelids";

    private void InitializeSight()
    {
        SubscribeLocalEvent<GenomeComponent, GeneticEyelidEvent>(ToggleEyelids);
        SubscribeLocalEvent<GeneticSightComponent, GetEyeProtectionEvent>(ShieldEyes);
        SubscribeLocalEvent<TemporaryBlindnessComponent, ComponentStartup>(PreventBlindness);
    }

    private void SyncSight(EntityUid owner, GenomeComponent genome)
    {
        if (!genome.Phenotypes.Contains("GeneticsAlienHand"))
            genome.RogueHand = null;
        var lids = genome.Phenotypes.Contains("GeneticsFlashShield");
        var glare = genome.Phenotypes.Contains("GeneticsPhotophobia");
        if (!lids && !glare)
        {
            RemComp<GeneticSightComponent>(owner);
            return;
        }

        var sight = EnsureComp<GeneticSightComponent>(owner);
        if (!lids)
            sight.Covered = false;
        if (!glare)
            sight.Glare = 0;
        Dirty(owner, sight);
        if (genome.Actions.GetValueOrDefault(EyelidButton) is { } button)
            _actions.SetToggled(button, sight.Covered);
    }

    private void ToggleEyelids(Entity<GenomeComponent> ent, ref GeneticEyelidEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !_mobs.IsAlive(ent) ||
            !ent.Comp.Phenotypes.Contains("GeneticsFlashShield") ||
            !TryComp<GeneticSightComponent>(ent, out var sight) ||
            ent.Comp.Actions.GetValueOrDefault(EyelidButton) is not { } button || args.Action.Owner != button)
            return;
        sight.Covered = !sight.Covered;
        _actions.SetToggled(button, sight.Covered);
        Dirty(ent.Owner, sight);
        args.Handled = true;
    }

    private void ShieldEyes(Entity<GeneticSightComponent> ent, ref GetEyeProtectionEvent args)
    {
        if (ent.Comp.Covered)
            args.Protection += TimeSpan.FromSeconds(60);
    }

    private void PreventBlindness(Entity<TemporaryBlindnessComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<GeneticSightComponent>(ent, out var sight) && sight.Covered)
            RemCompDeferred<TemporaryBlindnessComponent>(ent);
    }

    internal void ExposeEyes(EntityUid patient, GenomeComponent genome, float intensity)
    {
        if (!TryComp<GeneticSightComponent>(patient, out var sight))
            return;

        var shaded = sight.Covered || genome.Phenotypes.Contains("GeneticsBlindness") ||
            _cranialInventory.TryGetSlotEntity(patient, "eyes", out var glasses) && HasComp<FlashImmunityComponent>(glasses);
        var protection = new GetEyeProtectionEvent();
        if (!shaded && intensity >= 0.45f)
            RaiseLocalEvent(patient, protection);
        var exposure = !shaded && protection.Protection <= TimeSpan.Zero && intensity >= 0.45f;
        var next = (byte) Math.Clamp(sight.Glare + (exposure ? 1 : -2), 0, 10);
        if (next != sight.Glare)
        {
            sight.Glare = next;
            Dirty(patient, sight);
        }
        if (!exposure || next < 3)
            return;
        if (next >= 6)
            _stamina.TakeStaminaDamage(patient, 2, visual: false);
        if (genome.NextGlare > _timing.CurTime)
            return;
        genome.NextGlare = _timing.CurTime + TimeSpan.FromSeconds(15);
        if (next >= 8)
            EntityManager.System<Content.Shared.Medical.VomitSystem>().Vomit(patient);
        _popup.PopupEntity(Loc.GetString(next >= 8 ? "genetics-glare-nausea" : "genetics-glare-pain"), patient, patient);
    }

    internal bool MoveRogueHand(EntityUid patient, GenomeComponent genome)
    {
        if (!genome.Phenotypes.Contains("GeneticsAlienHand") || HasComp<GeneticStickyHandsComponent>(patient) ||
            !_mobs.IsAlive(patient) || !_rogueBlocker.CanComplexInteract(patient) ||
            _containers.IsEntityOrParentInContainer(patient) || !TryComp<HandsComponent>(patient, out var hands))
            return false;

        var names = _hands.EnumerateHands((patient, hands)).ToArray();
        if (names.Length == 0)
            return false;
        if (genome.RogueHand == null || !names.Contains(genome.RogueHand))
            genome.RogueHand = _random.Pick(names);
        var rogue = genome.RogueHand;
        var old = hands.ActiveHandId;
        if (!_hands.TrySetActiveHand((patient, hands), rogue) && old != rogue)
            return false;
        try
        {
            if (_hands.TryGetHeldItem((patient, hands), rogue, out var held))
            {
                if (!_hands.TryDrop(patient, held.Value))
                    return false;
            }
            else
            {
                var options = new List<EntityUid>();
                foreach (var target in _geneAuraLookup.GetEntitiesInRange(Transform(patient).Coordinates, 1.4f))
                {
                    if (target == patient || _containers.IsEntityOrParentInContainer(target) ||
                        !(HasComp<SignalSwitchComponent>(target) ||
                          TryComp<EntityStorageComponent>(target, out var storage) && !storage.Open ||
                          HasComp<ItemComponent>(target) && !Transform(target).Anchored) ||
                        !_geneAuraInteraction.InRangeUnobstructed(patient, target, 1.4f))
                        continue;
                    options.Add(target);
                }

                var other = names.FirstOrDefault(name => name != rogue && _hands.TryGetHeldItem((patient, hands), name, out _));
                if (other != null && (options.Count == 0 || _random.Prob(0.5f)))
                {
                    if (!_hands.TryMoveHeldEntityToActiveHand(patient, other))
                        return false;
                }
                else if (options.Count != 0)
                {
                    var chosen = _random.Pick(options);
                    if (!_rogueBlocker.CanInteract(patient, chosen))
                        return false;
                    if (HasComp<SignalSwitchComponent>(chosen) || HasComp<EntityStorageComponent>(chosen))
                    {
                        if (!_geneAuraInteraction.InteractionActivate(patient, chosen))
                            return false;
                    }
                    else if (!_hands.TryPickup(patient, chosen, rogue))
                        return false;
                }
                else
                    return false;
            }

            _popup.PopupEntity(Loc.GetString("genetics-rogue-hand"), patient, patient);
            return true;
        }
        finally
        {
            if (old != null && old != rogue)
                _hands.TrySetActiveHand((patient, hands), old);
        }
    }
}
