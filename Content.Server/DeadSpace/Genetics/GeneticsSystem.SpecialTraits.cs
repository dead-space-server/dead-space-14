// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Movement.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Camera;
using Content.Shared.DeadSpace.Demons.Herald.Components;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Ghost;
using Content.Shared.Hands;
using Content.Shared.Movement.Systems;
using Content.Shared.Revenant.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Temperature;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private StatusEffectsSystem _specialStatus = default!;
    [Dependency] private FlammableSystem _geneticFire = default!;
    [Dependency] private SharedContentEyeSystem _specialEye = default!;
    [Dependency] private GeneticAdaptationSystem _geneticAdaptations = default!;

    private static readonly EntProtoId BreweryDrunk = "StatusEffectGeneticBrewery";
    private static readonly EntProtoId StickyHand = "GeneticsStickyHand";
    private TimeSpan _nextSpecialCheck;

    private void InitializeSpecialTraits()
    {
        SubscribeLocalEvent<GeneticStickyHandsComponent, ComponentStartup>(OnStickyHands);
        SubscribeLocalEvent<GeneticStickyHandsComponent, HandCountChangedEvent>(OnStickyHandCountChanged);
        SubscribeLocalEvent<GeneticStickyHandsComponent, DidUnequipHandEvent>(OnStickyHandEmptied);
        SubscribeLocalEvent<GeneticStickyHandsComponent, ComponentShutdown>(OnStickyHandsLost);
        SubscribeLocalEvent<GeneticBreweryComponent, ComponentStartup>(OnBrewery);
        SubscribeLocalEvent<GeneticBreweryComponent, ComponentShutdown>(OnBreweryLost);
        SubscribeLocalEvent<GeneticBreweryComponent, GeneticFireBreathActionEvent>(OnBreatheFire);
        SubscribeLocalEvent<GeneticSharpEyeComponent, GetEyePvsScaleEvent>(OnSharpEyeScale);
        SubscribeLocalEvent<GeneticSharpEyeComponent, ComponentShutdown>(OnSharpEyeLost);
    }

    private void OnStickyHands(Entity<GeneticStickyHandsComponent> ent, ref ComponentStartup args)
    {
        FillStickyHands(ent);
    }

    private void OnStickyHandCountChanged(Entity<GeneticStickyHandsComponent> ent, ref HandCountChangedEvent args)
    {
        ent.Comp.RefreshHands = true;
    }

    private void OnStickyHandEmptied(Entity<GeneticStickyHandsComponent> ent, ref DidUnequipHandEvent args)
    {
        ent.Comp.RefreshHands = true;
    }

    private void FillStickyHands(Entity<GeneticStickyHandsComponent> ent)
    {
        foreach (var hand in _hands.EnumerateHands(ent.Owner).ToArray())
        {
            if (_hands.TryGetHeldItem(ent.Owner, hand, out var item) &&
                (MetaData(item.Value).EntityPrototype?.ID == StickyHand.Id ||
                 !_hands.TryDrop(ent.Owner, hand, checkActionBlocker: false)))
                continue;

            var sticky = SpawnAtPosition(StickyHand, Transform(ent.Owner).Coordinates);
            if (!_hands.TryPickup(ent.Owner, sticky, hand, checkActionBlocker: false, animate: false))
                QueueDel(sticky);
        }
        ent.Comp.RefreshHands = false;
    }

    private void OnStickyHandsLost(Entity<GeneticStickyHandsComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        foreach (var held in _hands.EnumerateHeld(ent.Owner))
        {
            if (MetaData(held).EntityPrototype?.ID == StickyHand.Id)
                QueueDel(held);
        }
    }

    private void OnBrewery(Entity<GeneticBreweryComponent> ent, ref ComponentStartup args)
    {
        _specialStatus.TryUpdateStatusEffectDuration(ent.Owner, BreweryDrunk);
    }

    private void OnBreweryLost(Entity<GeneticBreweryComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent.Owner))
            _specialStatus.TryRemoveStatusEffect(ent.Owner, BreweryDrunk);
    }

    private bool HoldsFlame(EntityUid patient)
    {
        foreach (var held in _hands.EnumerateHeld(patient))
        {
            var heat = new IsHotEvent();
            RaiseLocalEvent(held, heat);
            if (heat.IsHot)
                return true;
        }
        return false;
    }

    private void OnBreatheFire(Entity<GeneticBreweryComponent> ent, ref GeneticFireBreathActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !_mobs.IsAlive(ent) ||
            _containers.IsEntityOrParentInContainer(ent.Owner))
            return;

        if (!HoldsFlame(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("genetics-fire-source-needed"), ent.Owner, ent.Owner);
            return;
        }

        var origin = _transform.GetMapCoordinates(ent.Owner);
        var destination = _transform.ToMapCoordinates(args.Target);
        var direction = destination.Position - origin.Position;
        if (destination.MapId != origin.MapId || direction.LengthSquared() < 0.01f)
            return;

        direction = direction.Normalized();
        for (var distance = 1; distance <= 4; distance++)
        {
            var point = origin.Offset(direction * distance);
            var position = _transform.ToCoordinates(point);
            if (!_geneAuraInteraction.InRangeUnobstructed(ent.Owner, position, 4.5f))
                break;

            SpawnAtPosition("GeneticsBreweryFlame", position);
            foreach (var target in _geneAuraLookup.GetEntitiesInRange<FlammableComponent>(point, 0.44f))
            {
                if (target.Owner == ent.Owner)
                    continue;

                _geneticFire.AdjustFireStacks(target.Owner, 2, target.Comp);
                _geneticFire.Ignite(target.Owner, ent.Owner, target.Comp);
            }
            args.Handled = true;
        }
    }

    private bool HasScopeWeapon(EntityUid patient) => _hands.GetActiveItem((patient, null)) is { } held &&
        _geneticAdaptations.CanUseSharpEye(held);

    private void OnSharpEyeScale(Entity<GeneticSharpEyeComponent> ent, ref GetEyePvsScaleEvent args)
    {
        if (ent.Comp.Scoped && _geneticAdaptations.GetSharpEyeScope<EyeCursorOffsetComponent>() is { } scope)
            args.Scale += scope.PvsIncrease;
    }

    private void OnSharpEyeLost(Entity<GeneticSharpEyeComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.Scoped = false;
        if (!TerminatingOrDeleted(ent.Owner))
            _specialEye.UpdatePvsScale(ent.Owner);
    }

    private void UpdateSpecialTraits(TimeSpan now)
    {
        var sticky = EntityQueryEnumerator<GeneticStickyHandsComponent>();
        while (sticky.MoveNext(out var owner, out var hands))
        {
            if (hands.RefreshHands)
                FillStickyHands((owner, hands));
        }

        var eyes = EntityQueryEnumerator<GeneticSharpEyeComponent>();
        while (eyes.MoveNext(out var patient, out var sharp))
        {
            var shouldScope = HasScopeWeapon(patient);
            if (sharp.Scoped == shouldScope)
                continue;
            sharp.Scoped = shouldScope;
            _specialEye.UpdatePvsScale(patient);
        }

        if (now < _nextSpecialCheck)
            return;
        _nextSpecialCheck = now + TimeSpan.FromSeconds(1);
        UpdateSymptoms(now);

        var breweries = EntityQueryEnumerator<GeneticBreweryComponent>();
        while (breweries.MoveNext(out var patient, out _))
        {
            if (_mobs.IsAlive(patient) && !_specialStatus.TryGetStatusEffect(patient, BreweryDrunk, out _))
                _specialStatus.TryUpdateStatusEffectDuration(patient, BreweryDrunk);
        }

        var sensors = EntityQueryEnumerator<GeneticSpiritSenseComponent>();
        while (sensors.MoveNext(out var patient, out var sense))
        {
            if (!_mobs.IsAlive(patient))
                continue;

            var origin = _transform.GetMapCoordinates(patient);
            byte signal = 0;
            if (_geneAuraLookup.GetEntitiesInRange<RevenantComponent>(origin, 12).Any() ||
                _geneAuraLookup.GetEntitiesInRange<HeraldGhostComponent>(origin, 12).Any())
                signal = 2;
            else if (_geneAuraLookup.GetEntitiesInRange<GhostComponent>(origin, 5)
                     .Any(ghost => MetaData(ghost.Owner).EntityPrototype?.ID != "AdminObserver"))
                signal = 1;

            if (signal > sense.Signal)
                _popup.PopupEntity(Loc.GetString(signal == 2 ? "genetics-spirit-strong" : "genetics-spirit-near"), patient, patient);
            sense.Signal = signal;
        }
    }
}
