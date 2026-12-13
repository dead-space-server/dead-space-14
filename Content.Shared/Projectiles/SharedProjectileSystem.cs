using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Weapons.Ranged; // DS14
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components; // DS14
using Content.Shared.Storage;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components; //DS-14
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Projectiles;

public abstract partial class SharedProjectileSystem : EntitySystem
{
    public const string ProjectileFixture = "projectile";

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedContainerSystem _container = default!; // DS14
    [Dependency] private IGameTiming _timing = default!; // DS14 - pre-v288 IoC
    [Dependency] private EntityWhitelistSystem _whitelist = default!; // DS14 - pre-v288 IoC
    [Dependency] private INetManager _net = default!; //DS-14

    //DS-14
    private readonly Dictionary<EntityUid, HashSet<EntityUid>> _projectilesByActor = new();

    // DS14-Start
    private readonly Dictionary<EntityUid, bool> _reflectResults = new();

    public bool WasReflected(EntityUid uid, ProjectileComponent component, EntityUid target)
    {
        if (!HasComp<ReflectiveComponent>(uid))
            return false;

        if (_reflectResults.TryGetValue(uid, out var reflected))
            return reflected;

        var ev = new ProjectileReflectAttemptEvent(uid, component, false);
        RaiseLocalEvent(target, ref ev);
        _reflectResults[uid] = ev.Cancelled;
        return ev.Cancelled;
    }

    public override void Update(float frameTime)
    {
        _reflectResults.Clear();
    }
    // DS14-End

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProjectileComponent, PreventCollideEvent>(PreventCollision);
        SubscribeLocalEvent<GunExecutionProjectileComponent, PreventCollideEvent>(PreventExecutionCollision); // DS14
        SubscribeLocalEvent<EmbeddableProjectileComponent, ProjectileHitEvent>(OnEmbedProjectileHit);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ThrowDoHitEvent>(OnEmbedThrowDoHit);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ActivateInWorldEvent>(OnEmbedActivate);
        SubscribeLocalEvent<EmbeddableProjectileComponent, RemoveEmbeddedProjectileEvent>(OnEmbedRemove);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ComponentShutdown>(OnEmbeddableCompShutdown);

        SubscribeLocalEvent<EmbeddedContainerComponent, EntityTerminatingEvent>(OnEmbeddableTermination);
        SubscribeLocalEvent<EmbeddedContainerComponent, ContainerGettingInsertedAttemptEvent>(OnEmbeddedContainerInsertAttempt); // DS14
        SubscribeLocalEvent<ComplexProjectileDamageComponent, BeforeProjectileHitEvent>(OnBeforeComplexProjectileHit);
        SubscribeLocalEvent<ProjectileComponent, ProjectileShotEvent>(OnBeingShot); // DS14 - pre-v288 explicit event subscription
        SubscribeLocalEvent<ProjectileComponent, ComponentShutdown>(OnProjectileShutdown); //DS-14
        SubscribeLocalEvent<EntityTerminatingEvent>(OnActorTerminating); //DS-14
    }

    private void OnEmbedActivate(Entity<EmbeddableProjectileComponent> embeddable, ref ActivateInWorldEvent args)
    {
        // Unremovable embeddables moment
        if (embeddable.Comp.RemovalTime == null)
            return;

        if (args.Handled || !args.Complex || !TryComp<PhysicsComponent>(embeddable, out var physics) ||
            physics.BodyType != BodyType.Static)
            return;

        args.Handled = true;

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
            args.User,
            embeddable.Comp.RemovalTime.Value,
            new RemoveEmbeddedProjectileEvent(),
            eventTarget: embeddable,
            target: embeddable));
    }

    private void OnEmbedRemove(Entity<EmbeddableProjectileComponent> embeddable, ref RemoveEmbeddedProjectileEvent args)
    {
        if (args.Cancelled)
            return;

        EmbedDetach(embeddable, embeddable.Comp, args.User);

        // try place it in the user's hand
        _hands.TryPickupAnyHand(args.User, embeddable);
    }

    private void OnEmbeddableCompShutdown(Entity<EmbeddableProjectileComponent> embeddable, ref ComponentShutdown arg)
    {
        EmbedDetach(embeddable, embeddable.Comp);
    }

    private void OnEmbedThrowDoHit(Entity<EmbeddableProjectileComponent> embeddable, ref ThrowDoHitEvent args)
    {
        if (!embeddable.Comp.EmbedOnThrow)
            return;

        EmbedAttach(embeddable, args.Target, null, embeddable.Comp);
    }

    private void OnEmbedProjectileHit(Entity<EmbeddableProjectileComponent> embeddable, ref ProjectileHitEvent args)
    {
        EmbedAttach(embeddable, args.Target, args.Shooter, embeddable.Comp);

        // Raise a specific event for projectiles.
        if (!TryComp<ProjectileComponent>(embeddable, out var projectile))
            return;

        var ev = new ProjectileEmbedEvent(projectile.Shooter, projectile.Weapon, args.Target);
        RaiseLocalEvent(embeddable, ref ev);
    }

    private void EmbedAttach(EntityUid uid, EntityUid target, EntityUid? user, EmbeddableProjectileComponent component)
    {
        TryComp<PhysicsComponent>(uid, out var physics);
        _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
        _physics.SetBodyType(uid, BodyType.Static, body: physics);
        var xform = Transform(uid);
        _transform.SetParent(uid, xform, target);

        if (component.Offset != Vector2.Zero)
        {
            var rotation = xform.LocalRotation;
            if (TryComp<ThrowingAngleComponent>(uid, out var throwingAngleComp))
                rotation += throwingAngleComp.Angle;
            _transform.SetLocalPosition(uid, xform.LocalPosition + rotation.RotateVec(component.Offset), xform);
        }

        _audio.PlayPredicted(component.Sound, uid, null);
        component.EmbeddedIntoUid = target;
        var ev = new EmbedEvent(user, target);
        RaiseLocalEvent(uid, ref ev);
        Dirty(uid, component);

        EnsureComp<EmbeddedContainerComponent>(target, out var embeddedContainer);

        //Assert that this entity not embed
        DebugTools.AssertEqual(embeddedContainer.EmbeddedObjects.Contains(uid), false);

        embeddedContainer.EmbeddedObjects.Add(uid);
    }

    public void EmbedDetach(EntityUid uid, EmbeddableProjectileComponent? component, EntityUid? user = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (component.EmbeddedIntoUid == null)
            return; // the entity is not embedded, so do nothing

        var embeddedInto = component.EmbeddedIntoUid;

        if (TryComp<EmbeddedContainerComponent>(component.EmbeddedIntoUid.Value, out var embeddedContainer))
        {
            embeddedContainer.EmbeddedObjects.Remove(uid);
            Dirty(component.EmbeddedIntoUid.Value, embeddedContainer);
            if (embeddedContainer.EmbeddedObjects.Count == 0)
                RemCompDeferred<EmbeddedContainerComponent>(component.EmbeddedIntoUid.Value);
        }

        if (component.DeleteOnRemove)
        {
            PredictedQueueDel(uid);
            return;
        }

        var xform = Transform(uid);
        if (TerminatingOrDeleted(xform.GridUid) && TerminatingOrDeleted(xform.MapUid))
            return;
        TryComp<PhysicsComponent>(uid, out var physics);
        _physics.SetBodyType(uid, BodyType.Dynamic, body: physics, xform: xform);
        _transform.AttachToGridOrMap(uid, xform);
        component.EmbeddedIntoUid = null;
        Dirty(uid, component);

        // Reset whether the projectile has damaged anything if it successfully was removed
        if (TryComp<ProjectileComponent>(uid, out var projectile))
        {
            AssignActor(uid, projectile, null, false); //DS-14
            AssignActor(uid, projectile, null, true); //DS-14
            projectile.ProjectileSpent = false;

            Dirty(uid, projectile);
        }

        var ev = new EmbedDetachEvent(user, embeddedInto.Value);
        RaiseLocalEvent(uid, ref ev);

        if (user != null)
        {
            // Land it just coz uhhh yeah
            var landEv = new LandEvent(user, true);
            RaiseLocalEvent(uid, ref landEv);
        }

        _physics.WakeBody(uid, body: physics);
    }

    private void OnEmbeddableTermination(Entity<EmbeddedContainerComponent> container, ref EntityTerminatingEvent args)
    {
        DetachAllEmbedded(container);
    }

    // DS14-start
    private void OnEmbeddedContainerInsertAttempt(EntityUid uid,
        EmbeddedContainerComponent component,
        ContainerGettingInsertedAttemptEvent args)
    {
        if (component.EmbeddedObjects.Count != 0 && HasComp<StorageComponent>(args.Container.Owner))
            args.Cancel();
    }
    // DS14-end

    private void OnBeforeComplexProjectileHit(Entity<ComplexProjectileDamageComponent> ent, ref BeforeProjectileHitEvent args)
    {
        foreach (var option in ent.Comp.DamageOptions)
        {
            if (!_whitelist.CheckBoth(args.Target, option.Blacklist, option.Whitelist))
                continue;
            args.Damage = option.Damage;
            return;
        }
    }

    private void OnBeingShot(Entity<ProjectileComponent> entity, ref ProjectileShotEvent args) // DS14
    {
        entity.Comp.WhenToStopIgnoringShooter = _timing.CurTime + entity.Comp.DelayToAcknowledgeShooter;
        entity.Comp.LimbShotOrigin = _transform.GetWorldPosition(entity); // DS14
        if (entity.Comp.Weapon is { } weapon // DS14
            && TryComp<GunComponent>(weapon, out var gun) // DS14
            && gun.ShootCoordinates is { } coords) // DS14
            entity.Comp.LimbAimPoint = _transform.ToMapCoordinates(coords).Position; // DS14
        Dirty(entity);
    }

    public void DetachAllEmbedded(Entity<EmbeddedContainerComponent> container)
    {
        foreach (var embedded in container.Comp.EmbeddedObjects)
        {
            if (!TryComp<EmbeddableProjectileComponent>(embedded, out var embeddedComp))
                continue;

            EmbedDetach(embedded, embeddedComp);
        }
    }

    private void PreventCollision(EntityUid uid, ProjectileComponent component, ref PreventCollideEvent args)
    {
        if (_timing.CurTime < component.WhenToStopIgnoringShooter
            && (args.OtherEntity == component.Shooter || args.OtherEntity == component.Weapon))
        {
            args.Cancelled = true;
            return; // DS14
        }

        // DS14-start
        if (component.Weapon is not { } weapon ||
            !HasComp<CanShootFromContainerComponent>(weapon))
        {
            return;
        }

        var current = weapon;
        while (_container.TryGetContainingContainer((current, null, null), out var container))
        {
            current = container.Owner;

            if (current == component.Shooter)
                continue;

            if (args.OtherEntity == current)
            {
                args.Cancelled = true;
                return;
            }
        }
        // DS14-end
    }

    // DS14-start
    private void PreventExecutionCollision(Entity<GunExecutionProjectileComponent> ent, ref PreventCollideEvent args)
    {
        if (ent.Comp.Target is not { } target || !Exists(target))
            return;

        if (args.OtherEntity == target)
            return;

        if (HasComp<MobStateComponent>(args.OtherEntity))
            args.Cancelled = true;
    }
    // DS14-end

    public void SetShooter(EntityUid id, ProjectileComponent component, EntityUid shooterId)
    {
        if (component.Shooter == shooterId)
            return;

        AssignActor(id, component, shooterId, false); //DS-14
        Dirty(id, component);
    }

    //DS-14 start
    public void SetWeapon(EntityUid id, ProjectileComponent component, EntityUid? weaponId)
    {
        if (component.Weapon == weaponId)
            return;

        AssignActor(id, component, weaponId, true);
        Dirty(id, component);
    }

    private void AssignActor(EntityUid projectile, ProjectileComponent component, EntityUid? actor, bool weapon)
    {
        var old = weapon ? component.Weapon : component.Shooter;
        if (old == actor)
            return;

        if (weapon)
            component.Weapon = actor;
        else
            component.Shooter = actor;

        if (old != null)
            UnlinkIfUnused(projectile, old.Value, component);
        if (actor is { } linked && linked.IsValid())
            Link(projectile, linked);
    }

    private void OnProjectileShutdown(Entity<ProjectileComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Shooter is { } shooter)
            Unlink(ent, shooter);
        if (ent.Comp.Weapon is { } weapon && weapon != ent.Comp.Shooter)
            Unlink(ent, weapon);
    }

    private void OnActorTerminating(ref EntityTerminatingEvent args)
    {
        var actor = args.Entity.Owner;
        if (!_projectilesByActor.Remove(actor, out var projectiles))
            return;

        foreach (var projectile in projectiles)
        {
            if (TerminatingOrDeleted(projectile) || !TryComp(projectile, out ProjectileComponent? component))
                continue;

            var clearedShooter = component.Shooter == actor;
            var clearedWeapon = component.Weapon == actor;
            if (!clearedShooter && !clearedWeapon)
                continue;

            if (clearedShooter)
                component.Shooter = null;
            if (clearedWeapon)
                component.Weapon = null;

            Dirty(projectile, component);

            if (!_net.IsServer)
                continue;

            var role = clearedShooter && clearedWeapon
                ? "shooter and weapon"
                : clearedShooter ? "shooter" : "weapon";
            Log.Warning($"Projectile {ToPrettyString(projectile)} dropped deleted {role} {ToPrettyString(actor)}");
        }
    }

    private void Link(EntityUid projectile, EntityUid actor)
    {
        if (!_projectilesByActor.TryGetValue(actor, out var set))
        {
            set = new HashSet<EntityUid>();
            _projectilesByActor.Add(actor, set);
        }

        set.Add(projectile);
    }

    private void UnlinkIfUnused(EntityUid projectile, EntityUid actor, ProjectileComponent component)
    {
        if (component.Shooter == actor || component.Weapon == actor)
            return;

        Unlink(projectile, actor);
    }

    private void Unlink(EntityUid projectile, EntityUid actor)
    {
        if (!_projectilesByActor.TryGetValue(actor, out var set))
            return;

        set.Remove(projectile);
        if (set.Count == 0)
            _projectilesByActor.Remove(actor);
    }
    //DS-14 end

    [Serializable, NetSerializable]
    private sealed partial class RemoveEmbeddedProjectileEvent : DoAfterEvent
    {
        public override DoAfterEvent Clone() => this;
    }
}

[Serializable, NetSerializable]
public sealed partial class ImpactEffectEvent : EntityEventArgs
{
    public string Prototype;
    public NetCoordinates Coordinates;

    public ImpactEffectEvent(string prototype, NetCoordinates coordinates)
    {
        Prototype = prototype;
        Coordinates = coordinates;
    }
}

/// <summary>
/// Raised when an entity is just about to be hit with a projectile but can reflect it
/// </summary>
[ByRefEvent]
public record struct ProjectileReflectAttemptEvent(EntityUid ProjUid, ProjectileComponent Component, bool Cancelled) : IInventoryRelayEvent
{
    SlotFlags IInventoryRelayEvent.TargetSlots => SlotFlags.WITHOUT_POCKET;
}

// DS14-start
/// <summary>
/// Raised whenever an existing projectile entity is fired from a gun.
/// </summary>
[ByRefEvent]
public record struct ProjectileShotEvent;
// DS14-end

/// <summary>
/// Raised when a projectile hits an entity
/// </summary>
[ByRefEvent]
public record struct ProjectileHitEvent(DamageSpecifier Damage, EntityUid Target, EntityUid? Shooter = null);

/// <summary>
/// Raised before a projectile hits an entity
/// </summary>
[ByRefEvent]
public record struct BeforeProjectileHitEvent(DamageSpecifier Damage, EntityUid Target, EntityUid? Shooter = null);
