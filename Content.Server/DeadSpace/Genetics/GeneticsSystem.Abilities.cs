// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Slippery;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.RetractableItemAction;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticPullComponent : Component
{
    public EntityUid OwnerBody;
}

public sealed partial class GeneticsSystem
{
    private static readonly EntProtoId LightAction = "ActionGeneticsLight";
    private static readonly EntProtoId Glow = "GeneticsGlandGlow";

    [Dependency] private RetractableItemActionSystem _retractable = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private LimbWoundSystem _wounds = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private ThrowingSystem _geneticThrowing = default!;

    private void InitializeAbilities()
    {
        InitializeInheritedEffects();
        InitializeMorphogenicActions();
        InitializeRegulation();
        SubscribeLocalEvent<GenomeComponent, GeneticLightActionEvent>(OnLight);
        SubscribeLocalEvent<GenomeComponent, GeneticRepairActionEvent>(OnRepair);
        SubscribeLocalEvent<GenomeComponent, GeneticDischargeActionEvent>(OnDischarge);
        SubscribeLocalEvent<GenomeComponent, GeneticFilterActionEvent>(OnFilter);
        SubscribeLocalEvent<GenomeComponent, GeneticKinesisActionEvent>(OnKinesis);
        SubscribeLocalEvent<GeneticPullComponent, LandEvent>(OnPullLanded);
        SubscribeLocalEvent<GenomeComponent, GeneticHonkActionEvent>(OnHonk);
        SubscribeLocalEvent<GenomeComponent, GeneticPeelActionEvent>(OnPeel);
        SubscribeLocalEvent<GenomeComponent, SlippedEvent>(OnHonkSlip);
    }

    private void SyncAbilities(EntityUid patient, GenomeComponent genome)
    {
        var desired = new HashSet<EntProtoId>();
        foreach (var id in genome.Phenotypes)
        {
            if (_prototypes.TryIndex(id, out var trait) && trait.Action is { } action)
                desired.Add(action);
        }

        foreach (var id in genome.Actions.Keys.ToArray())
        {
            if (desired.Contains(id))
                continue;

            if (genome.Actions.Remove(id, out var action) && action is { } removed)
            {
                if (TryComp<RetractableItemActionComponent>(removed, out var retractable) &&
                    retractable.ActionItemUid is { } item && _hands.IsHolding(patient, item))
                    _retractable.RetractRetractableItem(patient, item, (removed, retractable));

                _actions.RemoveAction(patient, removed);
                QueueDel(removed);
            }
        }

        foreach (var id in desired)
        {
            if (!genome.Actions.TryGetValue(id, out var action) || action == null || TerminatingOrDeleted(action.Value))
                genome.Actions[id] = _actions.AddAction(patient, id.Id, patient);
        }

        if (!desired.Contains(LightAction))
            ExtinguishGland(genome);
    }

    private bool TryGetAbility(Entity<GenomeComponent> ent, BaseActionEvent args, out int strain)
    {
        strain = 0;
        if (args.Handled || args.Performer != ent.Owner || !IsSubject(ent))
            return false;

        foreach (var id in ent.Comp.Phenotypes)
        {
            if (_prototypes.TryIndex(id, out var trait) && trait.Action is { } action &&
                ent.Comp.Actions.GetValueOrDefault(action) == args.Action.Owner)
            {
                strain = trait.AbilityStrain;
                return true;
            }
        }

        return false;
    }

    private void ChargeAbility(Entity<GenomeComponent> ent, BaseActionEvent args, int strain)
    {
        args.Handled = true;
        ent.Comp.Strain = Math.Min(30, ent.Comp.Strain + strain);

        RefreshChamber(ent.Owner);
    }

    private void OnLight(Entity<GenomeComponent> ent, ref GeneticLightActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain))
            return;

        if (ent.Comp.Light != null)
        {
            ExtinguishGland(ent.Comp);
            SyncManifestedComponents(ent.Owner, ent.Comp);
            ChargeAbility(ent, args, 0);
            return;
        }

        if (ent.Comp.LumenUntil is { } deadline && deadline <= _timing.CurTime)
        {
            _popup.PopupEntity(Loc.GetString("genetics-lumen-empty"), ent, ent);
            return;
        }

        ent.Comp.LumenUntil ??= _timing.CurTime + TimeSpan.FromMinutes(12);
        ent.Comp.Light = SpawnAttachedTo(Glow, new EntityCoordinates(ent.Owner, Vector2.Zero));
        SyncManifestedComponents(ent.Owner, ent.Comp);
        _actions.SetToggled(args.Action.Owner, true);
        ChargeAbility(ent, args, strain);
    }

    private void ExtinguishGland(GenomeComponent genome)
    {
        if (genome.Light is not { } light)
            return;

        QueueDel(light);
        genome.Light = null;
        if (genome.Actions.GetValueOrDefault(LightAction) is { } action)
            _actions.SetToggled(action, false);
    }

    private void OnKinesis(Entity<GenomeComponent> ent, ref GeneticKinesisActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain) || !HasComp<ItemComponent>(args.Target) ||
            _containers.IsEntityInContainer(args.Target) || Transform(args.Target).Anchored)
            return;

        var source = _transform.GetMapCoordinates(ent.Owner);
        var target = _transform.GetMapCoordinates(args.Target);
        var travel = source.Position - target.Position;
        var distance = travel.Length();
        if (source.MapId != target.MapId || distance <= 0.8f || distance > 5f)
            return;

        EnsureComp<GeneticPullComponent>(args.Target).OwnerBody = ent.Owner;
        _geneticThrowing.TryThrow(args.Target, travel * ((distance - 0.8f) / distance), 6f, ent.Owner,
            pushbackRatio: 0f, recoil: false);
        ChargeAbility(ent, args, strain);
    }

    private void OnPullLanded(Entity<GeneticPullComponent> item, ref LandEvent args)
    {
        var owner = item.Comp.OwnerBody;
        RemCompDeferred<GeneticPullComponent>(item);
        if (args.User == owner && !TerminatingOrDeleted(owner) && _mobs.IsAlive(owner) &&
            !_containers.IsEntityInContainer(item.Owner) && _geneAuraInteraction.InRangeUnobstructed(owner, item.Owner, 1.5f))
            _hands.TryPickupAnyHand(owner, item.Owner);
    }

    private void OnRepair(Entity<GenomeComponent> ent, ref GeneticRepairActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain))
            return;

        var mend = new DamageSpecifier { DamageDict = { ["Slash"] = -7, ["Piercing"] = -5, ["Blunt"] = -5 } };
        var healed = _damage.TryChangeDamage(ent.Owner, mend, ignoreResistances: true, interruptsDoAfters: false);
        if (TryComp<LimbBodyComponent>(ent, out var limbs))
        {
            var worst = -1;
            var bleeding = 0f;
            for (var index = 0; index < Math.Min(limbs.Zones.Count, LimbWoundRules.BodyZoneCount); index++)
            {
                var wound = limbs.Zones[index];
                if (!wound.Severed && wound.Bleed > bleeding)
                {
                    worst = index;
                    bleeding = wound.Bleed;
                }
            }

            if (worst >= 0)
                healed |= _wounds.ApplyEdit(ent, (LimbZone) worst, new LimbEdit { Bleed = -2f, KeepLedger = true });
        }
        else
            healed |= _blood.TryModifyBleedAmount(ent.Owner, -2f);

        if (healed)
            ChargeAbility(ent, args, strain);
        else
            _popup.PopupEntity(Loc.GetString("genetics-repair-unneeded"), ent, ent);
    }

    private void OnDischarge(Entity<GenomeComponent> ent, ref GeneticDischargeActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain) || args.Target == ent.Owner ||
            !HasComp<MobStateComponent>(args.Target) || _mobs.IsDead(args.Target))
            return;

        var damage = new DamageSpecifier { DamageDict = { ["Shock"] = 4 } };
        _damage.TryChangeDamage(args.Target, damage, origin: ent.Owner);
        _stamina.TakeStaminaDamage(args.Target, 55, source: ent.Owner);
        ChargeAbility(ent, args, strain);
    }

    private void OnFilter(Entity<GenomeComponent> ent, ref GeneticFilterActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain))
            return;

        var filter = new DamageSpecifier { DamageDict = { ["Poison"] = -12, ["Radiation"] = -5 } };
        if (_damage.TryChangeDamage(ent.Owner, filter, ignoreResistances: true, interruptsDoAfters: false))
            ChargeAbility(ent, args, strain);
    }
}
