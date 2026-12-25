using Content.Shared.DeadSpace.Movement.Components;
using Content.Shared.DeadSpace.Sandevistan;
using Content.Shared.Fluids.Components;
using Content.Shared.Gravity;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Slippery;
using Content.Shared.StepTrigger.Components;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.Movement.Systems;

public sealed partial class SpeedModifierContactsSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private MovementSpeedModifierSystem _speedModifierSystem = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private StepTriggerSystem _stepTrigger = default!; //DS-14

    // TODO full-game-save
    // Either these need to be processed before a map is saved, or slowed/slowing entities need to update on init.
    private readonly HashSet<EntityUid> _toUpdate = new();
    private readonly HashSet<EntityUid> _toRemove = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SpeedModifierContactsComponent, StartCollideEvent>(OnEntityEnter);
        SubscribeLocalEvent<SpeedModifierContactsComponent, EndCollideEvent>(OnEntityExit);
        SubscribeLocalEvent<SpeedModifiedByContactComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeedModifiers);
        SubscribeLocalEvent<SpeedModifierContactsComponent, ComponentShutdown>(OnShutdown);

        UpdatesAfter.Add(typeof(SharedPhysicsSystem));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        //DS-14 start
        var covered = EntityQueryEnumerator<StepTriggerActiveComponent, StepTriggerComponent, SpeedModifierContactsComponent>();
        while (covered.MoveNext(out _, out _, out var trigger, out _))
        {
            if (trigger.Blacklist == null)
                continue;

            foreach (var mob in trigger.Colliding)
                _toUpdate.Add(mob);
        }
        //DS-14 end

        _toRemove.Clear();

        foreach (var ent in _toUpdate)
        {
            _speedModifierSystem.RefreshMovementSpeedModifiers(ent);
        }

        foreach (var ent in _toRemove)
        {
            RemComp<SpeedModifiedByContactComponent>(ent);
        }

        _toUpdate.Clear();
    }

    public void ChangeSpeedModifiers(EntityUid uid, float speed, SpeedModifierContactsComponent? component = null)
    {
        ChangeSpeedModifiers(uid, speed, speed, component);
    }

    public void ChangeSpeedModifiers(EntityUid uid, float walkSpeed, float sprintSpeed, SpeedModifierContactsComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (MathHelper.CloseTo(component.WalkSpeedModifier, walkSpeed) &&
            MathHelper.CloseTo(component.SprintSpeedModifier, sprintSpeed))
            return;

        component.WalkSpeedModifier = walkSpeed;
        component.SprintSpeedModifier = sprintSpeed;
        Dirty(uid, component);
        _toUpdate.UnionWith(_physics.GetContactingEntities(uid));
    }

    private void OnShutdown(EntityUid uid, SpeedModifierContactsComponent component, ComponentShutdown args)
    {
        if (!TryComp(uid, out PhysicsComponent? phys))
            return;

        // Note that the entity may not be getting deleted here. E.g., glue puddles.
        _toUpdate.UnionWith(_physics.GetContactingEntities(uid, phys));
    }

    private void OnRefreshMovementSpeedModifiers(EntityUid uid, SpeedModifiedByContactComponent component, RefreshMovementSpeedModifiersEvent args)
    {
        if (!TryComp<PhysicsComponent>(uid, out var physicsComponent))
            return;

        // DS14-start
        if (HasComp<HoverIgnoresContactSlowdownComponent>(uid))
        {
            _toRemove.Add(uid);
            return;
        }
        // DS14-end

        var walkSpeed = 0.0f;
        var sprintSpeed = 0.0f;

        // Cache the result of the airborne check, as it's expensive and independent of contacting entities, hence need only be done once.
        var isAirborne = physicsComponent.BodyStatus == BodyStatus.InAir || _gravity.IsWeightless(uid);
        // DS14-start
        var ignoresPuddleSlowdown = TryComp<ActiveSandevistanComponent>(uid, out var sandevistan) &&
            _timing.CurTime < sandevistan.EndTime &&
            sandevistan.LifeStage <= ComponentLifeStage.Running;
        // DS14-end

        bool remove = true;
        var entries = 0;
        // DS14-Start
        var contactEntries = 0;
        var slipperyEntries = 0;
        var slipperyWalk = 0.0f;
        var slipperySprint = 0.0f;
        var surfaceSlow = 1f;
        // DS14-end
        foreach (var ent in _physics.GetContactingEntities(uid, physicsComponent))
        {
            // DS14-start
            if (ignoresPuddleSlowdown && HasComp<PuddleComponent>(ent))
            {
                // Keep listening to contacts so the slowdown returns immediately when Sandevistan ends.
                remove = false;
                continue;
            }
            // DS14-end

            bool speedModified = false;

            if (TryComp<SpeedModifierContactsComponent>(ent, out var slowContactsComponent))
            {
                if (_whitelistSystem.IsWhitelistPass(slowContactsComponent.IgnoreWhitelist, uid))
                    continue;

                // Entities that are airborne should not be affected by contact slowdowns that are specified to not affect airborne entities.
                if (isAirborne && !slowContactsComponent.AffectAirborne)
                    continue;

                //DS-14 start
                if (_stepTrigger.IsBlacklistBlocked(ent))
                {
                    remove = false;
                    continue;
                }
                //DS-14 end

                walkSpeed += slowContactsComponent.WalkSpeedModifier;
                sprintSpeed += slowContactsComponent.SprintSpeedModifier;
                contactEntries++; // DS14
                speedModified = true;
            }

            // SpeedModifierContactsComponent takes priority over SlowedOverSlipperyComponent, effectively overriding the slippery slow.
            if (HasComp<SlipperyComponent>(ent) && speedModified == false)
            {
                var evSlippery = new GetSlowedOverSlipperyModifierEvent();
                RaiseLocalEvent(uid, ref evSlippery);

                if (evSlippery.SlowOnSurface) //DS-14
                    surfaceSlow = MathF.Min(surfaceSlow, evSlippery.SlowdownModifier); //DS-14

                if (!MathHelper.CloseTo(evSlippery.SlowdownModifier, 1))
                {
                    // DS14-start
                    slipperyWalk += evSlippery.SlowdownModifier;
                    slipperySprint += evSlippery.SlowdownModifier;
                    slipperyEntries++;
                    // DS14-end
                    speedModified = true;
                }
            }
            //DS-14 start
            else if (speedModified && HasComp<SlipperyComponent>(ent))
            {
                var evSlippery = new GetSlowedOverSlipperyModifierEvent();
                RaiseLocalEvent(uid, ref evSlippery);

                if (evSlippery.SlowOnSurface)
                    surfaceSlow = MathF.Min(surfaceSlow, evSlippery.SlowdownModifier);
            }
            //DS-14 end

            if (speedModified)
            {
                remove = false;
                entries++;
            }
        }

        if (entries > 0 && (!MathHelper.CloseTo(walkSpeed, contactEntries) || !MathHelper.CloseTo(sprintSpeed, contactEntries) || slipperyEntries > 0 || surfaceSlow < 1f)) // DS14
        {
            // DS14-start
            var evMax = new GetSpeedModifierContactCapEvent();
            RaiseLocalEvent(uid, ref evMax);

            if (contactEntries > 0)
            {
                walkSpeed /= contactEntries;
                sprintSpeed /= contactEntries;

                var resistance = Math.Clamp(evMax.SlowdownResistance, 0f, 1f);
                if (resistance > 0f)
                {
                    if (walkSpeed < 1f)
                        walkSpeed = 1f - (1f - walkSpeed) * (1f - resistance);

                    if (sprintSpeed < 1f)
                        sprintSpeed = 1f - (1f - sprintSpeed) * (1f - resistance);
                }
            }
            else
            {
                walkSpeed = 1f;
                sprintSpeed = 1f;
            }

            if (slipperyEntries > 0)
            {
                walkSpeed *= slipperyWalk / slipperyEntries;
                sprintSpeed *= slipperySprint / slipperyEntries;
            }

            walkSpeed = MathF.Max(walkSpeed, evMax.MaxWalkSlowdown);
            sprintSpeed = MathF.Max(sprintSpeed, evMax.MaxSprintSlowdown);

            if (surfaceSlow < 1f) //DS-14
            {
                walkSpeed = MathF.Min(walkSpeed, surfaceSlow); //DS-14
                sprintSpeed = MathF.Min(sprintSpeed, surfaceSlow); //DS-14
            }

            args.ModifySpeed(walkSpeed, sprintSpeed);
            // DS14-end
        }

        // no longer colliding with anything
        if (remove)
            _toRemove.Add(uid);
    }

    private void OnEntityExit(EntityUid uid, SpeedModifierContactsComponent component, ref EndCollideEvent args)
    {
        var otherUid = args.OtherEntity;
        _toUpdate.Add(otherUid);
    }

    private void OnEntityEnter(EntityUid uid, SpeedModifierContactsComponent component, ref StartCollideEvent args)
    {
        AddModifiedEntity(args.OtherEntity);
    }

    /// <summary>
    /// Add an entity to be checked for speed modification from contact with another entity.
    /// </summary>
    /// <param name="uid">The entity to be added.</param>
    public void AddModifiedEntity(EntityUid uid)
    {
        if (!HasComp<MovementSpeedModifierComponent>(uid))
            return;

        EnsureComp<SpeedModifiedByContactComponent>(uid);
        _toUpdate.Add(uid);
    }
}
