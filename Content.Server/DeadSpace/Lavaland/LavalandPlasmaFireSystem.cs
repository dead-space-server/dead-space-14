// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Atmos.EntitySystems;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Temperature.Systems;
using Content.Shared.Alert;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.CombatMode;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Lavaland.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Standing;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>
/// The violet plasma fire of Tau Volantis: burns with or without air, goes out from water poured over oneself or from
/// full turns on the spot. Its numbers are in <see cref="LavalandPlasmaFirePrototype"/>.
/// </summary>
public sealed partial class LavalandPlasmaFireSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TemperatureSystem _temperature = default!;

    /// <summary>Fire stacks one unit of reagent takes off in <see cref="Content.Shared.EntityEffects.Effects.Atmos.Extinguish"/>.</summary>
    private const float ExtinguishStacksPerUnit = 1.5f;

    /// <summary>Bigger single steps of rotation are jumps, not turning: their direction is unknown.</summary>
    private static readonly double MaxSpinStep = Math.PI * 0.75;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandPlasmaFireComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<LavalandPlasmaFireComponent, ExtinguishEvent>(OnExtinguish);
        SubscribeLocalEvent<LavalandPlasmaFireComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<LavalandPlasmaFireComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<LavalandPlasmaIgniterComponent, StepTriggerAttemptEvent>(OnStepAttempt);
        SubscribeLocalEvent<LavalandPlasmaIgniterComponent, StepTriggeredOffEvent>(OnStepped);
    }

    /// <summary>
    /// Sets it alight with the plasma fire if it stands on Tau Volantis; false elsewhere, where the ordinary fire is for
    /// the caller to light.
    /// </summary>
    public bool TryIgnite(EntityUid uid, float stacks)
    {
        if (!HasComp<LavalandMapComponent>(Transform(uid).MapUid))
            return false;

        Ignite(uid, stacks);
        return true;
    }

    public void Ignite(EntityUid uid, float stacks)
    {
        if (stacks <= 0f ||
            HasComp<LavalandFaunaComponent>(uid) ||
            !TryComp<FlammableComponent>(uid, out var flammable) ||
            flammable.MaximumFireStacks <= 0f)
        {
            return;
        }

        var fire = EnsureComp<LavalandPlasmaFireComponent>(uid);
        var wasBurning = fire.Stacks > 0f;
        SetStacks((uid, fire), fire.Stacks + stacks);
        if (wasBurning)
            return;

        var proto = _proto.Index(fire.Fire);
        fire.NextTick = _timing.CurTime + proto.Interval;
        _alerts.ShowAlert(uid, proto.Alert);
        _popup.PopupEntity(Loc.GetString("lavaland-plasma-fire-ignited"), uid, uid, PopupType.MediumCaution);
    }

    public void Extinguish(Entity<LavalandPlasmaFireComponent> ent)
    {
        RemCompDeferred<LavalandPlasmaFireComponent>(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<LavalandPlasmaFireComponent>();
        while (query.MoveNext(out var uid, out var fire))
        {
            if (now < fire.NextTick)
                continue;

            var proto = _proto.Index(fire.Fire);
            fire.NextTick = now + proto.Interval;

            var protection = new GetFireProtectionEvent();
            RaiseLocalEvent(uid, ref protection);
            if (TryComp<InventoryComponent>(uid, out var inventory))
                _inventory.RelayEvent((uid, inventory), ref protection);

            _damageable.TryChangeDamage(uid, proto.Damage * fire.Stacks * protection.Multiplier, interruptsDoAfters: false);
            if (proto.HeatPerStack != 0f)
                _temperature.ChangeHeat(uid, proto.HeatPerStack * fire.Stacks);
            SetStacks((uid, fire), fire.Stacks - proto.Fade);
        }
    }

    private void SetStacks(Entity<LavalandPlasmaFireComponent> ent, float stacks)
    {
        stacks = Math.Clamp(stacks, 0f, _proto.Index(ent.Comp.Fire).MaxStacks);
        if (stacks <= 0f)
        {
            Extinguish(ent);
            return;
        }

        if (MathHelper.CloseTo(stacks, ent.Comp.Stacks))
            return;

        ent.Comp.Stacks = stacks;
        Dirty(ent);
    }

    private void OnShutdown(Entity<LavalandPlasmaFireComponent> ent, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(ent.Owner, _proto.Index(ent.Comp.Fire).Alert);
    }

    private void OnRejuvenate(Entity<LavalandPlasmaFireComponent> ent, ref RejuvenateEvent args)
    {
        Extinguish(ent);
    }

    /// <summary>Water and the like: <see cref="LavalandPlasmaFirePrototype.WaterToExtinguish"/> units take off a full fire.</summary>
    private void OnExtinguish(Entity<LavalandPlasmaFireComponent> ent, ref ExtinguishEvent args)
    {
        if (args.FireStacksAdjustment >= 0f)
            return;

        var units = -args.FireStacksAdjustment / ExtinguishStacksPerUnit;
        var proto = _proto.Index(ent.Comp.Fire);
        var stacks = ent.Comp.Stacks - units * proto.MaxStacks / proto.WaterToExtinguish;
        SetStacks(ent, stacks);
        if (stacks <= 0f)
            _popup.PopupEntity(Loc.GetString("lavaland-plasma-fire-doused"), ent, ent);
    }

    /// <summary>Full turns on the spot (lying, in combat mode, as the prototype says) beat the fire down.</summary>
    private void OnMove(Entity<LavalandPlasmaFireComponent> ent, ref MoveEvent args)
    {
        if (args.OldRotation.EqualsApprox(args.NewRotation) || _mobState.IsIncapacitated(ent))
            return;

        var proto = _proto.Index(ent.Comp.Fire);
        if (proto.SpinRequiresCombatMode && !_combat.IsInCombatMode(ent) ||
            proto.SpinRequiresLying && !_standing.IsDown(ent.Owner))
        {
            return;
        }

        var step = Angle.ShortestDistance(args.OldRotation, args.NewRotation).Theta;
        if (Math.Abs(step) > MaxSpinStep)
            return;

        var now = _timing.CurTime;
        var spin = ent.Comp.SpinAngle;
        var sinceLast = now - ent.Comp.LastSpinStep;
        if (sinceLast > proto.SpinGap)
            spin = 0;
        // The first step after a pause counts as made in a gap's time at most.
        if (sinceLast > proto.SpinGap)
            sinceLast = proto.SpinGap;

        // A turn back takes off all it turned, however fast: the mouse trembling doesn't lose the roll, and swinging
        // to and fro adds up to nothing.
        var back = spin != 0 && Math.Sign(step) != Math.Sign(spin);
        if (proto.MaxSpinsPerSecond > 0f && !back)
            step = Math.Sign(step) * Math.Min(Math.Abs(step), proto.MaxSpinsPerSecond * Math.Tau * sinceLast.TotalSeconds);

        spin += step;
        ent.Comp.LastSpinStep = now;
        ent.Comp.SpinAngle = spin;

        if (Math.Abs(spin) < proto.SpinsToExtinguish * Math.Tau)
            return;

        _popup.PopupEntity(Loc.GetString("lavaland-plasma-fire-spun-out"), ent, ent);
        Extinguish(ent);
    }

    private void OnStepAttempt(Entity<LavalandPlasmaIgniterComponent> ent, ref StepTriggerAttemptEvent args)
    {
        args.Continue = true;
    }

    private void OnStepped(Entity<LavalandPlasmaIgniterComponent> ent, ref StepTriggeredOffEvent args)
    {
        var tripper = args.Tripper;
        var burning = TryComp<LavalandPlasmaFireComponent>(tripper, out var fire) && fire.Stacks > 0f;
        var stacks = burning ? ent.Comp.StacksOnExisting : ent.Comp.Stacks;

        if (TryIgnite(tripper, stacks))
            return;

        // Away from Tau Volantis the liquid plasma lights the ordinary fire, as it always did.
        if (!TryComp<FlammableComponent>(tripper, out var flammable))
            return;

        _flammable.AdjustFireStacks(tripper, flammable.OnFire ? ent.Comp.StacksOnExisting : ent.Comp.Stacks, flammable, true);
        _flammable.Ignite(tripper, ent, flammable);
    }
}
