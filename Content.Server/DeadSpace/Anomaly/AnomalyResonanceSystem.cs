// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Anomaly;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Anomaly;

public sealed partial class AnomalyResonanceSystem : EntitySystem
{
    [Dependency] private AnomalySystem _anomaly = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementModStatusSystem _movement = default!;
    [Dependency] private PlantHarvestSystem _plant = default!;
    [Dependency] private SharedAnomalyCoreSystem _core = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly EntProtoId HeavyStatus = "AnomalyHeavyGravityStatusEffect";
    private const float SpawnSpread = 1.5f;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AnomalyResonanceComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<AnomalyResonanceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.EndTime is not { } end || _timing.CurTime < comp.NextTick)
                continue;

            if (_timing.CurTime >= end)
            {
                comp.EndTime = null;
                continue;
            }

            comp.NextTick += comp.Interval;
            Tick((uid, comp, xform));
        }
    }

    private void OnExamined(Entity<AnomalyResonanceComponent> ent, ref ExaminedEvent args)
    {
        if (IsActive(ent))
            args.PushMarkup(Loc.GetString("anomaly-resonance-active", ("effect", Loc.GetString(ent.Comp.Description))));
    }

    public bool IsActive(Entity<AnomalyResonanceComponent> ent)
    {
        return ent.Comp.EndTime is { } end && _timing.CurTime < end;
    }

    /// <summary>Повторное облучение продлевает резонанс до полного времени.</summary>
    public void Activate(Entity<AnomalyResonanceComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        if (!IsActive((ent, ent.Comp)))
            ent.Comp.NextTick = _timing.CurTime + ent.Comp.Interval;

        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
    }

    /// <summary>Находится ли цель в поле подходящей резонирующей аномалии.</summary>
    public bool IsInField(EntityUid target, EntityWhitelist anomaly)
    {
        var coords = Transform(target).Coordinates;
        var query = EntityQueryEnumerator<AnomalyResonanceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (IsActive((uid, comp)) &&
                _transform.InRange(coords, xform.Coordinates, comp.Range) &&
                _whitelist.IsValid(anomaly, uid))
            {
                return true;
            }
        }

        return false;
    }

    private void Tick(Entity<AnomalyResonanceComponent, TransformComponent> ent)
    {
        var comp = ent.Comp1;
        var coords = _transform.GetMapCoordinates(ent, ent.Comp2);

        if (comp.Spawns.Count > 0)
            Spawn(_random.Pick(comp.Spawns), coords.Offset(_random.NextVector2(SpawnSpread)));

        if (comp.SpeedModifier < 1f || comp.Damage != null)
        {
            foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(coords, comp.Range))
            {
                if (comp.SpeedModifier < 1f)
                    _movement.TryUpdateMovementSpeedModDuration(mob, HeavyStatus, comp.Interval * 1.5, comp.SpeedModifier);

                if (comp.Damage != null && !_mobState.IsDead(mob, mob.Comp))
                    _damageable.TryChangeDamage(mob.Owner, comp.Damage, true, false);
            }
        }

        if (comp.Charge > 0f)
        {
            foreach (var battery in _lookup.GetEntitiesInRange<BatteryComponent>(coords, comp.Range))
            {
                _battery.ChangeCharge(battery.AsNullable(), comp.Charge);
            }
        }

        if (comp.PlantGrowth > 0)
        {
            foreach (var plant in _lookup.GetEntitiesInRange<PlantHolderComponent>(coords, comp.Range))
            {
                _plant.AffectGrowth(plant.AsNullable(), comp.PlantGrowth);
            }
        }

        if (comp.PreserveCores)
        {
            foreach (var core in _lookup.GetEntitiesInRange<AnomalyCoreComponent>(coords, comp.Range))
            {
                _core.DelayDecay(core, comp.Interval);
            }
        }

        // Последним: на пределе опасности аномалия уходит в коллапс.
        if (TryComp<AnomalyComponent>(ent, out var anomaly))
            _anomaly.ChangeAnomalySeverity(ent, comp.SeverityPerTick, anomaly);
    }
}
