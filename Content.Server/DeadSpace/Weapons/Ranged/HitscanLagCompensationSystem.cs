// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Runtime.InteropServices;
using Content.Server.Movement.Components;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Weapons.Ranged;

/// <summary>
/// Checks a player's hitscan shot against mobs where that player saw them, not where they are by the time the shot
/// reaches the server. Switched by <see cref="CCCCVars.HitscanNewMode"/>.
/// </summary>
public sealed partial class HitscanLagCompensationSystem : EntitySystem
{
    /// <summary>A mob further than this from its old position was teleported, not moving: it is not rewound.</summary>
    private const float MaxShift = 3f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// Where the moving mobs were, by how far back the shooter looks. Worked out once a tick and shared by all its
    /// shots: with many mobs and shots, going over every mob's history for each ray is far too slow.
    /// </summary>
    private readonly Dictionary<float, SeenMobs> _seen = new();
    private readonly Stack<SeenMobs> _pool = new();
    private GameTick _seenTick;

    private bool _enabled;
    private float _maxRewind;

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_cfg, CCCCVars.HitscanNewMode, value => _enabled = value, true);
        Subs.CVar(_cfg, CCCCVars.HitscanLagCompensationMax, value => _maxRewind = value, true);
        SubscribeLocalEvent<HitscanLagCompensationEvent>(OnRaycast);
    }

    private void OnRaycast(ref HitscanLagCompensationEvent args)
    {
        if (!_enabled || !TryComp<ActorComponent>(args.Shooter, out var actor))
            return;

        // The same 1.5 trip factor as the melee lag compensation.
        var rewind = Math.Clamp(actor.PlayerSession.Ping * 1.5f, 0f, _maxRewind);
        if (rewind <= 0f)
            return;

        var seen = GetSeenMobs(rewind);
        if (seen.Mobs.Count == 0)
            return;

        // These are checked below where the shooter saw them.
        for (var i = args.Results.Count - 1; i >= 0; i--)
        {
            if (seen.Uids.Contains(args.Results[i].HitEntity))
                args.Results.RemoveAt(i);
        }

        Ray ray = args.Ray;
        var added = false;
        foreach (ref readonly var mob in CollectionsMarshal.AsSpan(seen.Mobs))
        {
            if (mob.MapId != args.MapId || !ray.Intersects(mob.Bounds, out _, out _))
                continue;

            // An earlier shot of this tick could have changed the mob.
            if (mob.Uid == args.Shooter ||
                TerminatingOrDeleted(mob.Uid) ||
                mob.Xform.MapID != args.MapId ||
                !mob.Body.CanCollide)
            {
                continue;
            }

            if (!TryHit(ray, args, mob.Fixtures, mob.Transform, out var distance, out var point))
                continue;

            args.Results.Add(new RayCastResults(distance, point, mob.Uid));
            added = true;
        }

        if (added)
            args.Results.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
    }

    private SeenMobs GetSeenMobs(float rewind)
    {
        if (_seenTick != _timing.CurTick)
        {
            _seenTick = _timing.CurTick;
            foreach (var old in _seen.Values)
            {
                old.Mobs.Clear();
                old.Uids.Clear();
                _pool.Push(old);
            }

            _seen.Clear();
        }

        if (_seen.TryGetValue(rewind, out var seen))
            return seen;

        if (!_pool.TryPop(out seen))
            seen = new SeenMobs();

        _seen.Add(rewind, seen);

        var seenAt = _timing.CurTime - TimeSpan.FromMilliseconds(rewind);
        var query = EntityQueryEnumerator<LagCompensationComponent, TransformComponent, PhysicsComponent, FixturesComponent>();
        while (query.MoveNext(out var uid, out var lag, out var xform, out var body, out var fixtures))
        {
            if (!body.CanCollide || !TryGetSeenPosition(lag, seenAt, xform.MapID, out var position, out var rotation))
                continue;

            if ((position - _transform.GetWorldPosition(xform)).LengthSquared() > MaxShift * MaxShift)
                continue;

            var transform = new Transform(position, rotation);
            seen.Uids.Add(uid);
            if (TryGetBounds(fixtures, transform, out var bounds))
                seen.Mobs.Add(new SeenMob(uid, xform.MapID, transform, bounds, xform, body, fixtures));
        }

        return seen;
    }

    private static bool TryGetBounds(FixturesComponent fixtures, Transform transform, out Box2 bounds)
    {
        bounds = default;
        var any = false;
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard)
                continue;

            for (var i = 0; i < fixture.Shape.ChildCount; i++)
            {
                var box = fixture.Shape.ComputeAABB(transform, i);
                bounds = any ? bounds.Union(box) : box;
                any = true;
            }
        }

        return any;
    }

    /// <returns>False if the mob has not moved since then, so the ordinary raycast is right.</returns>
    private bool TryGetSeenPosition(
        LagCompensationComponent lag,
        TimeSpan seenAt,
        MapId mapId,
        out Vector2 position,
        out Angle rotation)
    {
        position = default;
        rotation = default;

        // The last position before the moment the shooter saw, or the oldest one known.
        if (!lag.Positions.TryPeek(out var seen))
            return false;

        var moved = false;
        foreach (var entry in lag.Positions)
        {
            if (entry.Item1 > seenAt)
            {
                moved = true;
                break;
            }

            seen = entry;
        }

        if (!moved)
            return false;

        var parent = seen.Item2.EntityId;
        if (TerminatingOrDeleted(parent))
            return false;

        var map = _transform.ToMapCoordinates(seen.Item2, logError: false);
        if (map.MapId != mapId)
            return false;

        position = map.Position;
        rotation = _transform.GetWorldRotation(parent) + seen.Item3;
        return true;
    }

    /// <summary>Follows the engine raycast: hard fixtures on the ray's mask, tested by their bounds.</summary>
    private static bool TryHit(
        Ray ray,
        in HitscanLagCompensationEvent args,
        FixturesComponent fixtures,
        Transform transform,
        out float distance,
        out Vector2 point)
    {
        distance = float.MaxValue;
        point = default;

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard || (fixture.CollisionLayer & args.Ray.CollisionMask) == 0)
                continue;

            for (var i = 0; i < fixture.Shape.ChildCount; i++)
            {
                if (ray.Intersects(fixture.Shape.ComputeAABB(transform, i), out var hitDistance, out var hitPoint) &&
                    hitDistance <= args.MaxDistance &&
                    hitDistance < distance)
                {
                    distance = hitDistance;
                    point = hitPoint;
                }
            }
        }

        return distance < float.MaxValue;
    }

    private sealed class SeenMobs
    {
        public readonly List<SeenMob> Mobs = new();
        public readonly HashSet<EntityUid> Uids = new();
    }

    private readonly record struct SeenMob(
        EntityUid Uid,
        MapId MapId,
        Transform Transform,
        Box2 Bounds,
        TransformComponent Xform,
        PhysicsComponent Body,
        FixturesComponent Fixtures);
}
