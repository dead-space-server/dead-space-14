// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Traps;
using Content.Shared.DoAfter;
using Content.Shared.Ensnaring.Components;
using Content.Shared.Ensnaring;
using Content.Shared.Movement.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Stunnable;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Server.DeadSpace.Traps;

public sealed partial class BearTrapSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedEnsnareableSystem _ensnare = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private CollisionWakeSystem _collisionWake = default!;

    private readonly List<EntityUid> _activeToRemove = new();
    private readonly HashSet<EntityUid> _touching = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<BearTrapComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<BearTrapComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<BearTrapComponent, EndCollideEvent>(OnEndCollide);
        SubscribeLocalEvent<BearTrapComponent, BearTrapDisarmDoAfterEvent>(OnDisarmed);
    }

    public override void Update(float frameTime)
    {
        _activeToRemove.Clear();
        var query = EntityQueryEnumerator<BearTrapComponent, ActiveBearTrapComponent>();
        while (query.MoveNext(out var uid, out var trap, out _))
        {
            if (!trap.Arming)
            {
                if (trap.Armed)
                {
                    if (!WatchWalkers((uid, trap)))
                        _activeToRemove.Add(uid);
                }
                else
                {
                    if (!TryComp<EnsnaringComponent>(uid, out var inactive))
                    {
                        _activeToRemove.Add(uid);
                    }
                    else if (inactive.Ensnared == null)
                    {
                        RemComp<EnsnaringComponent>(uid);
                        _activeToRemove.Add(uid);
                    }
                }

                continue;
            }

            if (trap.ArmsAt == null)
            {
                trap.Arming = false;
                _activeToRemove.Add(uid);
                continue;
            }

            var left = trap.ArmsAt.Value - _timing.CurTime;
            var progress = 1f - Math.Clamp((float) (left.TotalSeconds / trap.ArmingTime.TotalSeconds), 0f, 1f);
            var opacity = MathHelper.Lerp(1f, trap.MinimumOpacity, progress);
            if (Math.Abs(trap.Opacity - opacity) >= 0.05f)
            {
                trap.Opacity = opacity;
                Dirty(uid, trap);
            }
            if (left > TimeSpan.Zero)
                continue;

            trap.Arming = false;
            trap.Opacity = trap.MinimumOpacity;
            trap.ArmsAt = null;
            CheckCurrentOverlaps((uid, trap));
            Dirty(uid, trap);
        }

        foreach (var uid in _activeToRemove)
        {
            RemComp<ActiveBearTrapComponent>(uid);
        }
    }

    private void OnGetVerbs(Entity<BearTrapComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Used || _containers.IsEntityInContainer(ent))
            return;

        var user = args.User;
        if (ent.Comp.Armed)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("bear-trap-disarm-verb"),
                Act = () => StartDisarm(ent, user),
            });
            return;
        }

        if (ent.Comp.Arming)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("bear-trap-arm-verb"),
            Act = () => Arm(ent, user),
        });
    }

    private void StartDisarm(Entity<BearTrapComponent> ent, EntityUid user)
    {
        var args = new DoAfterArgs(EntityManager, user, ent.Comp.DisarmTime,
            new BearTrapDisarmDoAfterEvent(), ent, target: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DistanceThreshold = 2f,
        };
        _doAfter.TryStartDoAfter(args);
    }

    private void OnDisarmed(Entity<BearTrapComponent> ent, ref BearTrapDisarmDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !ent.Comp.Armed)
            return;

        args.Handled = true;
        ent.Comp.Used = true;
        ent.Comp.Armed = false;
        ent.Comp.Arming = false;
        ent.Comp.ArmsAt = null;
        ent.Comp.Installer = null;
        ent.Comp.Opacity = 1f;
        _appearance.SetData(ent, BearTrapVisuals.Armed, false);
        RemCompDeferred<ActiveBearTrapComponent>(ent);
        if (TryComp<EnsnaringComponent>(ent, out var ensnaring) && ensnaring.Ensnared == null)
            RemComp<EnsnaringComponent>(ent);
        _transform.Unanchor(ent);
        _transform.SetLocalRotation(ent, Angle.Zero);
        _collisionWake.SetEnabled(ent, true);
        Dirty(ent);
    }

    /// <summary>Arms the trap where it lies. <paramref name="user"/> may step off it safely; null - nobody (placed traps).</summary>
    public void Arm(Entity<BearTrapComponent> ent, EntityUid? user)
    {
        ent.Comp.Arming = true;
        ent.Comp.ArmsAt = _timing.CurTime + ent.Comp.ArmingTime;
        _appearance.SetData(ent, BearTrapVisuals.Armed, true);
        _transform.AnchorEntity(ent);
        _transform.SetLocalRotation(ent, Angle.Zero);
        // An anchored body with nobody on it falls asleep and collision wake would switch its collision off.
        _collisionWake.SetEnabled(ent, false);
        ConfigureEnsnaring(ent);
        EnsureComp<ActiveBearTrapComponent>(ent);
        ent.Comp.Installer = user;
        ent.Comp.Armed = true;
        ent.Comp.Opacity = 1f;
        Dirty(ent);

        CheckCurrentOverlaps(ent);
    }

    private void OnCollide(Entity<BearTrapComponent> ent, ref StartCollideEvent args)
    {
        var target = args.OtherEntity;
        if (target == ent.Comp.Installer)
            return;

        if (ent.Comp.Armed && IsWalking(target))
        {
            EnsureComp<ActiveBearTrapComponent>(ent);
            return;
        }

        TryCatch(ent, target);
    }

    /// <summary>Catches whoever breaks into a run while still over the trap. False once there is nobody left to watch.</summary>
    private bool WatchWalkers(Entity<BearTrapComponent> ent)
    {
        _touching.Clear();
        _physics.GetContactingEntities(ent.Owner, _touching);

        var watched = false;
        foreach (var target in _touching)
        {
            if (target == ent.Comp.Installer || !TryComp<InputMoverComponent>(target, out var mover))
                continue;

            if (IsWalking(target) || !mover.HasDirectionalMovement)
                watched = true;
            else if (TryCatch(ent, target))
                return true;
        }

        return watched;
    }

    /// <summary>Stepping slowly on its own feet, neither thrown nor sliding through the air.</summary>
    private bool IsWalking(EntityUid uid)
    {
        return TryComp<InputMoverComponent>(uid, out var mover) && !mover.Sprinting &&
               TryComp<PhysicsComponent>(uid, out var body) && body.BodyStatus == BodyStatus.OnGround;
    }

    private void OnEndCollide(Entity<BearTrapComponent> ent, ref EndCollideEvent args)
    {
        if (args.OtherEntity != ent.Comp.Installer)
            return;

        foreach (var contact in args.OurFixture.Contacts.Values)
        {
            if (!contact.IsTouching)
                continue;

            var otherEnt = contact.OtherEnt(ent.Owner);
            var (otherFixtureId, _) = contact.OtherFixture(ent.Owner);

            // The ending contact can still be marked as touching while the event is handled.
            if (args.OtherEntity == otherEnt && args.OtherFixtureId == otherFixtureId)
                continue;

            if (otherEnt == ent.Comp.Installer)
                return;
        }

        ent.Comp.Installer = null;
    }

    private bool CheckCurrentOverlaps(Entity<BearTrapComponent> ent)
    {
        var xform = Transform(ent);
        var box = Box2.CenteredAround(_transform.GetWorldPosition(ent), new Vector2(0.8f, 0.8f));
        var installerPresent = false;

        foreach (var target in _lookup.GetEntitiesIntersecting(xform.MapID, box,
                     LookupFlags.Dynamic | LookupFlags.Sundries))
        {
            if (target == ent.Owner)
                continue;

            if (target == ent.Comp.Installer)
            {
                installerPresent = true;
                continue;
            }

            if (!IsWalking(target) && TryCatch(ent, target))
                return true;
        }

        if (!installerPresent)
            ent.Comp.Installer = null;

        return false;
    }

    private bool TryCatch(Entity<BearTrapComponent> ent, EntityUid target)
    {
        if (!ent.Comp.Armed || IsIgnored(ent, target) ||
            !TryComp<EnsnaringComponent>(ent, out var ensnaring) ||
            !_ensnare.TryEnsnare(target, ent, ensnaring))
            return false;

        ent.Comp.Installer = null;
        ent.Comp.Used = true;
        ent.Comp.Arming = false;
        ent.Comp.Armed = false;
        ent.Comp.ArmsAt = null;
        ent.Comp.Opacity = 1f;
        _appearance.SetData(ent, BearTrapVisuals.Armed, false);
        _collisionWake.SetEnabled(ent, true);
        EnsureComp<ActiveBearTrapComponent>(ent);
        _transform.SetLocalRotation(ent, Angle.Zero);
        Dirty(ent);
        _damage.TryChangeDamage(target, ent.Comp.Damage, origin: ent);
        _stun.TryUpdateParalyzeDuration(target, ent.Comp.StunTime);
        return true;
    }

    private bool IsIgnored(EntityUid trap, EntityUid target)
    {
        if (!TryComp<TrapIgnoreComponent>(trap, out var ignore))
            return false;

        if (ignore.Whitelist != null && _whitelist.IsValid(ignore.Whitelist, target))
            return true;

        return ignore.Factions.Count > 0 &&
               TryComp<NpcFactionMemberComponent>(target, out var member) &&
               _factions.IsMemberOfAny((target, member), ignore.Factions);
    }

    private EnsnaringComponent ConfigureEnsnaring(EntityUid uid)
    {
        var ensnaring = EnsureComp<EnsnaringComponent>(uid);
        ensnaring.FreeTime = 10f;
        ensnaring.BreakoutTime = 10f;
        ensnaring.WalkSpeed = 0.35f;
        ensnaring.SprintSpeed = 0.35f;
        ensnaring.StaminaDamage = 0f;
        ensnaring.MaxEnsnares = 1;
        ensnaring.CanMoveBreakout = false;
        return ensnaring;
    }
}
