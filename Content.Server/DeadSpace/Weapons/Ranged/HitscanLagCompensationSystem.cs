// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Movement.Components;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.Configuration;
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

        var seenAt = _timing.CurTime - TimeSpan.FromMilliseconds(rewind);
        Ray ray = args.Ray;
        var changed = false;

        var query = EntityQueryEnumerator<LagCompensationComponent, TransformComponent, PhysicsComponent, FixturesComponent>();
        while (query.MoveNext(out var uid, out var lag, out var xform, out var body, out var fixtures))
        {
            // No recent positions: it stands still and the ordinary raycast is right.
            if (lag.Positions.Count == 0 || uid == args.Shooter || xform.MapID != args.MapId || !body.CanCollide)
                continue;

            if (!TryGetSeenPosition(lag, seenAt, args, out var position, out var rotation))
                continue;

            var shift = (position - _transform.GetWorldPosition(xform)).Length();
            if (shift > MaxShift)
                continue;

            args.Results.RemoveAll(hit => hit.HitEntity == uid);
            changed = true;

            if (TryHit(ray, args, fixtures, new Transform(position, rotation), out var distance, out var point))
                args.Results.Add(new RayCastResults(distance, point, uid));
        }

        if (changed)
            args.Results.Sort((a, b) => a.Distance.CompareTo(b.Distance));
    }

    private bool TryGetSeenPosition(
        LagCompensationComponent lag,
        TimeSpan seenAt,
        in HitscanLagCompensationEvent args,
        out Vector2 position,
        out Angle rotation)
    {
        position = default;
        rotation = default;

        // The last position before the moment the shooter saw, or the oldest one known.
        var seen = lag.Positions.Peek();
        foreach (var entry in lag.Positions)
        {
            if (entry.Item1 > seenAt)
                break;

            seen = entry;
        }

        var parent = seen.Item2.EntityId;
        if (TerminatingOrDeleted(parent))
            return false;

        var map = _transform.ToMapCoordinates(seen.Item2, logError: false);
        if (map.MapId != args.MapId)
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
}
