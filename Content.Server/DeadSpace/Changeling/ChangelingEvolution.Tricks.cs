// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Flash;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Mind.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.SSDIndicator;
using Content.Shared.StatusIcon.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingHonkWallComponent : Component
{
    public bool Revealed;
}

[RegisterComponent]
public sealed partial class ChangelingHonkDoubleComponent : Component
{
    public Direction? Heading;
    public TimeSpan NextTurn;
    public EntityUid? Brawler;
}

[RegisterComponent]
public sealed partial class ChangelingShadowComponent : Component
{
    public HashSet<EntityUid>? RealmTargets;
}

[RegisterComponent]
public sealed partial class ChangelingScentComponent : Component
{
    public TimeSpan Until;
}

[RegisterComponent]
public sealed partial class ChangelingRemoteEyeComponent : Component
{
    public EntityUid Marker;
    public EntityUid? OldTarget;
    public (bool Light, bool Fov)? PreviousView;
    public EntityUid? Switch;
}

[RegisterComponent]
public sealed partial class ChangelingShadowSentinelComponent : Component
{
    public EntityUid OwnerBody;
    public TimeSpan Ends;
    public HashSet<EntityUid> Inside = [];
    public HashSet<EntityUid> Detected = [];
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedFlashSystem _flash = default!;
    [Dependency] private SharedPointLightSystem _lights = default!;
    [Dependency] private SharedCreamPieSystem _pie = default!;

    private static readonly EntProtoId HonkWall = "ChangelingHonkWall";
    private static readonly EntProtoId HonkDoor = "ChangelingHonkDoorTell";
    [Dependency] private SharedMoverController _mover = default!;

    private static readonly Direction[] EscapeDirections = [Direction.North, Direction.East, Direction.South, Direction.West];
    private static readonly EntProtoId HonkDouble = "ChangelingHonkDouble";
    private static readonly EntProtoId Confetti = "ChangelingHonkConfetti";
    private static readonly EntProtoId ShadowWatcher = "ChangelingShadowWatcher";
    private static readonly EntProtoId ShadowTell = "ChangelingShadowTell";
    private static readonly EntProtoId ViewEyeAction = "ActionChangelingViewEye";
    private static readonly SoundSpecifier Honk = new SoundCollectionSpecifier("BikeHorn");
    private TimeSpan _nextShadowCheck;

    private void InitializeTricks()
    {
        SubscribeLocalEvent<ChangelingHonkWallComponent, StartCollideEvent>(OnHonkWallHit);
        SubscribeLocalEvent<ChangelingHonkDoubleComponent, DamageChangedEvent>(OnDoubleDamaged);
        InitializeAim();
    }

    private bool FakeHonk(EntityCoordinates at)
    {
        _audio.PlayPvs(Honk, at);
        SpawnAtPosition("ChangelingHonkDecoyVisual", at);
        return true;
    }

    private bool PlaceHonkWall(EntityUid entity, EntityCoordinates point)
    {
        if (!GetClearTile(point, out var tile) ||
            _lookup.GetEntitiesInRange(_transform.ToMapCoordinates(point), 0.43f).Any(HasComp<MobStateComponent>))
            return false;
        var center = _map.GridTileToLocal(tile.GridUid, Comp<MapGridComponent>(tile.GridUid), tile.GridIndices);
        SpawnAtPosition(HonkWall, center);
        return true;
    }

    private void OnHonkWallHit(Entity<ChangelingHonkWallComponent> ent, ref StartCollideEvent args)
    {
        if (ent.Comp.Revealed || !HasComp<MobStateComponent>(args.OtherEntity))
            return;

        ent.Comp.Revealed = true;
        var at = Transform(ent).Coordinates;
        FakeHonk(at);
        SpawnAtPosition(HonkDoor, at);
    }

    private bool HonkPie(EntityUid user, EntityUid target)
    {
        if (_mobs.IsDead(target))
            return false;
        _flash.Flash(target, user, null, TimeSpan.FromSeconds(1.7), 0.85f);
        if (TryComp<CreamPiedComponent>(target, out var mess))
            _pie.SetCreamPied(target, mess, true);
        SpawnAtPosition("ChangelingHonkPieVisual", Transform(target).Coordinates);
        return true;
    }

    private bool HonkExit(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (!CanUseUltimate(ent, genome, 20))
            return false;
        SpendUltimate(ent, genome, 20);
        var at = Transform(ent).Coordinates;
        SpawnAtPosition(Confetti, at);
        var center = _transform.GetMapCoordinates(ent);
        var nearbyLights = _lookup.GetEntitiesInRange<PointLightComponent>(center, 2.6f)
            .Where(light => light.Comp.Enabled).Select(light => light.Owner).ToArray();
        foreach (var light in nearbyLights)
            _lights.SetEnabled(light, false);
        Robust.Shared.Timing.Timer.Spawn(TimeSpan.FromSeconds(0.9), () =>
        {
            foreach (var light in nearbyLights)
                if (!TerminatingOrDeleted(light))
                    _lights.SetEnabled(light, true);
        });

        var first = CreateDouble(ent, at);
        RunDouble(first);
        RunDouble(CreateDouble(ent, at), first.Comp.Heading);
        FakeHonk(at);
        return true;
    }

    private Entity<ChangelingHonkDoubleComponent> CreateDouble(EntityUid source, EntityCoordinates point)
    {
        var copy = SpawnAtPosition(HonkDouble, point);
        RemComp<SSDIndicatorComponent>(copy);
        RemComp<MindExaminableComponent>(copy);
        if (TryComp<JobStatusComponent>(source, out var job))
        {
            var badge = EnsureComp<JobStatusComponent>(copy);
            badge.JobStatusIcon = job.JobStatusIcon;
            Dirty(copy, badge);
        }

        var appearance = EnsureComp<RuneMirrorImageComponent>(copy);
        appearance.Source = source;
        appearance.ShowEquipment = true;
        Dirty(copy, appearance);
        _meta.SetEntityName(copy, Name(source));
        if (HasPair(source, ChangelingPair.Brawl))
            Comp<ChangelingHonkDoubleComponent>(copy).Brawler = source;
        return (copy, Comp<ChangelingHonkDoubleComponent>(copy));
    }

    private void RunDouble(Entity<ChangelingHonkDoubleComponent> clone, Direction? avoid = null)
    {
        var where = Transform(clone).Coordinates;
        var start = _random.Next(EscapeDirections.Length);
        var chase = Brawl(clone);
        Direction? selected = chase;
        for (var i = 0; chase == null && i < EscapeDirections.Length; i++)
        {
            var direction = EscapeDirections[(start + i) % EscapeDirections.Length];
            if (!GetClearTile(new EntityCoordinates(where.EntityId, where.Position + direction.ToVec()), out _))
                continue;
            selected = direction;
            if (direction != avoid)
                break;
        }

        var mover = Comp<InputMoverComponent>(clone);
        if (clone.Comp.Heading is { } old && old != selected)
            _mover.SetVelocityDirection((clone.Owner, mover), old, 0, false);
        if (selected is { } heading && heading != clone.Comp.Heading)
            _mover.SetVelocityDirection((clone.Owner, mover), heading, 0, true);
        clone.Comp.Heading = selected;
        clone.Comp.NextTurn = _timing.CurTime + TimeSpan.FromMilliseconds(_random.Next(750, 1450));
    }

    private void OnDoubleDamaged(Entity<ChangelingHonkDoubleComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.Origin == null && !args.InterruptsDoAfters)
            return;
        SpawnAtPosition(Confetti, Transform(ent).Coordinates);
        QueueDel(ent);
    }

    [Dependency] private SharedChangelingShadowSystem _shade = default!;

    private bool ShadowEye(EntityUid body, EntityCoordinates point)
    {
        if (!ShadowRoute(body, point, 7) || !HasComp<EyeComponent>(body))
            return PowerHint(body, "changeling-need-shadow");
        var remote = EnsureComp<ChangelingRemoteEyeComponent>(body);
        if (Exists(remote.Marker))
        {
            LeaveEye(body, remote);
            QueueDel(remote.Marker);
        }
        remote.Marker = SpawnAtPosition("ChangelingShadowEyeVisual", point);
        if (!Exists(remote.Switch))
            _actions.AddAction(body, ref remote.Switch, ViewEyeAction);
        var vitals = EnsureComp<ChangelingVitalsComponent>(body);
        vitals.Eye = GetNetEntity(remote.Marker);
        Dirty(body, vitals);
        return true;
    }

    private bool ViewEye(EntityUid body)
    {
        if (!TryComp<ChangelingRemoteEyeComponent>(body, out var remote) ||
            TerminatingOrDeleted(remote.Marker) || !TryComp<EyeComponent>(body, out var eye))
            return false;
        if (eye.Target == remote.Marker)
            LeaveEye(body, remote);
        else
        {
            remote.OldTarget = eye.Target;
            remote.PreviousView = (eye.DrawLight, eye.DrawFov);
            _eye.SetTarget(body, remote.Marker, eye);
            _eye.SetDrawLight((body, eye), true);
            _eye.SetDrawFov(body, true, eye);
            CallToEye(body, remote.Marker);
        }
        return true;
    }

    private void LeaveEye(EntityUid body, ChangelingRemoteEyeComponent remote)
    {
        if (remote.PreviousView is not { } previous || !TryComp<EyeComponent>(body, out var eye))
            return;

        if (eye.Target == remote.Marker || eye.Target == null)
            _eye.SetTarget(body, Exists(remote.OldTarget) ? remote.OldTarget : null, eye);
        _eye.SetDrawLight((body, eye), previous.Light);
        _eye.SetDrawFov(body, previous.Fov, eye);
        remote.PreviousView = null;
        remote.OldTarget = null;
    }

    private void ClearEye(EntityUid body)
    {
        if (!TryComp<ChangelingRemoteEyeComponent>(body, out var remote))
            return;
        if (!TerminatingOrDeleted(body))
        {
            LeaveEye(body, remote);
            if (remote.Switch is { } action)
                _actions.RemoveAction(body, action);
            if (TryComp<ChangelingVitalsComponent>(body, out var vitals))
            {
                vitals.Eye = null;
                Dirty(body, vitals);
            }
            RemComp<ChangelingRemoteEyeComponent>(body);
        }
        if (Exists(remote.Marker))
            QueueDel(remote.Marker);
    }

    private bool ShadowSnare(EntityUid body, EntityUid target)
    {
        if (!HasComp<MobStateComponent>(target) || _mobs.IsDead(target) ||
            !ShadowRoute(body, Transform(target).Coordinates, 5))
            return PowerHint(body, "changeling-need-shadow");
        SpawnAtPosition("ChangelingShadowSnareVisual", Transform(target).Coordinates);
        if (HasPair(body, ChangelingPair.Pit) && !ChangelingSkills.IsIpc(EntityManager, target) &&
            _shade.RealmLight<PointLightComponent>(Transform(body).Coordinates).Shadow &&
            !_containers.IsEntityOrParentInContainer(target) && !Transform(target).Anchored &&
            _interaction.InRangeUnobstructed(body, target, 5f))
        {
            _transform.SetCoordinates(target, Transform(body).Coordinates);
            TryShadowMeal(body, target);
        }
        return Slow(target, HasComp<ChangelingShadowComponent>(body) ? 2.8 : 1.65, 0.08f);
    }

    private bool SetShadowWatch(EntityUid body, EntityCoordinates point)
    {
        if (!ShadowRoute(body, point, 6))
            return PowerHint(body, "changeling-need-shadow");
        var existing = EntityQueryEnumerator<ChangelingShadowSentinelComponent>();
        while (existing.MoveNext(out var uid, out var watch))
        {
            if (watch.OwnerBody != body)
                continue;
            RemComp<ChangelingShadowSentinelComponent>(uid);
            QueueDel(uid);
        }
        var vitals = EnsureComp<ChangelingVitalsComponent>(body);
        vitals.Watched = [];
        vitals.WatchPoint = null;
        Dirty(body, vitals);
        var marker = SpawnAtPosition(ShadowWatcher, point);
        var sentinel = EnsureComp<ChangelingShadowSentinelComponent>(marker);
        sentinel.OwnerBody = body;
        sentinel.Ends = _timing.CurTime + TimeSpan.FromSeconds(38);
        return true;
    }

    private bool ShadowRoute(EntityUid body, EntityCoordinates destination, int reach)
        => _shade.CanReach<PointLightComponent>(body, destination, reach);

    private void ClearShadow(EntityUid body)
        => RemComp<ChangelingShadowComponent>(body);

    private bool GetClearTile(EntityCoordinates point, out TileRef tile)
    {
        tile = default;
        var map = _transform.ToMapCoordinates(point);
        return _map.TryFindGridAt(map, out var grid, out var comp) &&
            _map.TryGetTileRef(grid, comp, point, out tile) && !tile.Tile.IsEmpty &&
            !_turf.IsTileBlocked(tile, CollisionGroup.Impassable | CollisionGroup.InteractImpassable);
    }

    private void UpdateTricks(TimeSpan now)
    {
        var doubles = EntityQueryEnumerator<ChangelingHonkDoubleComponent>();
        while (doubles.MoveNext(out var uid, out var clone))
        {
            if (clone.Heading is { } direction && clone.NextTurn <= now)
                RunDouble((uid, clone), direction.GetOpposite());
        }

        if (now >= _nextShadowCheck)
        {
            _nextShadowCheck = now + TimeSpan.FromSeconds(0.25);
            UpdateShadows(now);
        }
        UpdateAim(now);
    }

    private void UpdateShadows(TimeSpan now)
    {
        UpdateShadowBindings();
        var shadows = EntityQueryEnumerator<ChangelingShadowComponent>();
        while (shadows.MoveNext(out var owner, out var shadow))
        {
            if (shadow.RealmTargets is { } targets)
            {
                targets.RemoveWhere(target => !HasComp<ChangelingShadowBoundComponent>(target));
                if (targets.Count == 0)
                    ClearShadow(owner);
            }
        }

        var eyes = EntityQueryEnumerator<ChangelingRemoteEyeComponent>();
        while (eyes.MoveNext(out var owner, out var eye))
        {
            if (TerminatingOrDeleted(eye.Marker) || _mobs.IsDead(owner) ||
                !TryComp<ChangelingBodyGenomeComponent>(owner, out var bank) ||
                bank.Stored?.Forms.Contains(ChangelingForm.Pride) != true)
                ClearEye(owner);
            else if (eye.PreviousView.HasValue && (_mobs.IsIncapacitated(owner) ||
                     !TryComp<EyeComponent>(owner, out var view) || view.Target != eye.Marker))
                LeaveEye(owner, eye);
        }

        var scents = EntityQueryEnumerator<ChangelingScentComponent>();
        while (scents.MoveNext(out var hunter, out var scent))
        {
            var active = now < scent.Until && _mobs.IsAlive(hunter);
            TrackBlood(hunter, active);
            if (!active)
                RemComp<ChangelingScentComponent>(hunter);
        }

        var watches = EntityQueryEnumerator<ChangelingShadowSentinelComponent>();
        while (watches.MoveNext(out var uid, out var watch))
        {
            var body = watch.OwnerBody;
            if (TerminatingOrDeleted(uid) || !TryComp<ChangelingVitalsComponent>(body, out var vitals))
            {
                QueueDel(uid);
                continue;
            }
            if (watch.Ends <= now || TerminatingOrDeleted(body) || !TryGenome(body, out _, out var genome) ||
                !genome.Forms.Contains(ChangelingForm.Pride) || _mobs.IsDead(body))
            {
                vitals.Watched = [];
                vitals.WatchPoint = null;
                Dirty(body, vitals);
                QueueDel(uid);
                continue;
            }

            var point = _transform.GetMapCoordinates(uid);
            var inside = watch.Detected;
            inside.Clear();
            var entered = false;
            foreach (var (mob, _) in _lookup.GetEntitiesInRange<MobStateComponent>(point, 4))
            {
                if (mob == body || _mobs.IsDead(mob) || _containers.IsEntityOrParentInContainer(mob) ||
                    Vector2.DistanceSquared(point.Position, _transform.GetWorldPosition(mob)) > 16)
                    continue;
                inside.Add(mob);
                entered |= !watch.Inside.Contains(mob);
            }
            if (entered)
                _popup.PopupEntity(Loc.GetString("changeling-genome-shadow-crossed"), body, body);
            if (!entered && watch.Inside.Count == inside.Count && vitals.WatchPoint == point)
                continue;
            (watch.Inside, watch.Detected) = (inside, watch.Inside);
            vitals.Watched = inside.Select(mob => GetNetEntity(mob)).ToArray();
            vitals.WatchPoint = point;
            Dirty(body, vitals);
        }
    }
}
