// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Explosion.EntitySystems;
using Content.Server.Materials;
using Content.Server.Power.Generator;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Hands;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Anomaly;

public sealed partial class PyroclasticShardSystem : EntitySystem
{
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MaterialStorageSystem _material = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private const string GlovesSlot = "gloves";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PyroclasticShardComponent, GotEquippedHandEvent>(OnEquippedHand);
        SubscribeLocalEvent<PyroclasticShardComponent, GotUnequippedHandEvent>(OnUnequippedHand);
        SubscribeLocalEvent<PyroclasticShardComponent, AfterInteractEvent>(OnAfterInteract);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PyroclasticShardComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.NextCheck is not { } next || _timing.CurTime < next)
                continue;

            comp.NextCheck = _timing.CurTime + comp.Interval;
            var holder = Transform(uid).ParentUid;
            if (_inventory.TryGetSlotEntity(holder, GlovesSlot, out _))
                continue;

            if (_random.Prob(comp.ExplosionChance))
            {
                comp.NextCheck = null;
                _explosion.TriggerExplosive(uid, user: holder);
                continue;
            }

            _popup.PopupEntity(Loc.GetString("pyroclastic-shard-unstable"), holder, holder, PopupType.MediumCaution);
            _audio.PlayPvs(comp.WarningSound, uid);
        }
    }

    private void OnEquippedHand(Entity<PyroclasticShardComponent> ent, ref GotEquippedHandEvent args)
    {
        ent.Comp.NextCheck = _timing.CurTime + ent.Comp.Interval;
    }

    private void OnUnequippedHand(Entity<PyroclasticShardComponent> ent, ref GotUnequippedHandEvent args)
    {
        ent.Comp.NextCheck = null;
    }

    private void OnAfterInteract(Entity<PyroclasticShardComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !TryFuel(ent, target))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("pyroclastic-shard-fuel", ("generator", target)), target, args.User);
        _audio.PlayPvs(ent.Comp.FuelSound, target);
        QueueDel(ent);
    }

    private bool TryFuel(Entity<PyroclasticShardComponent> ent, EntityUid target)
    {
        if (TryComp<SolidFuelGeneratorAdapterComponent>(target, out var solid))
            return _material.TryChangeMaterialAmount(target, solid.FuelMaterial, ent.Comp.SolidFuel);

        if (!TryComp<ChemicalFuelGeneratorAdapterComponent>(target, out var chemical) ||
            !_solution.TryGetSolution(target, chemical.SolutionName, out var tank, out _))
        {
            return false;
        }

        foreach (var reagent in chemical.Reagents.Keys)
        {
            if (_solution.TryAddReagent(tank.Value, reagent.Id, ent.Comp.LiquidFuel, out var accepted) || accepted > 0)
                return true;
        }

        return false;
    }
}
