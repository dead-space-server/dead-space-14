// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Sirena.Animations;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Camera;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Sirena.Animations;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>The fight of the wendigo, see <see cref="LavalandWendigoComponent"/>.</summary>
public sealed partial class LavalandWendigoSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EmoteAnimationSystem _emoteAnimation = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private LavalandBossArenaSystem _arenas = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCameraRecoilSystem _camera = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly float[] ShotgunOffsets = [-12f, 0f, 12f];
    private static readonly float[] EnragedShotgunOffsets = [-20f, -10f, 0f, 10f, 20f];

    private readonly List<Vector2i> _tiles = new();
    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandWendigoComponent, LavalandBossResetEvent>(OnReset);
        SubscribeLocalEvent<LavalandWendigoComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<LavalandWendigoComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnReset(Entity<LavalandWendigoComponent> ent, ref LavalandBossResetEvent args)
    {
        StopFight(ent);
    }

    private void OnShutdown(Entity<LavalandWendigoComponent> ent, ref ComponentShutdown args)
    {
        DeleteShockwaves(ent);
    }

    private void OnRefreshSpeed(Entity<LavalandWendigoComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Rooted)
            args.ModifySpeed(0f, 0f);
        else if (ent.Comp.Enraged)
            args.ModifySpeed(ent.Comp.EnragedSpeedMultiplier, ent.Comp.EnragedSpeedMultiplier);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        SteerShockwaves(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<LavalandWendigoComponent, LavalandBossComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var wendigo, out var boss, out var xform))
        {
            var ent = new Entity<LavalandWendigoComponent>(uid, wendigo);
            if (boss.Arena is not { Valid: true } arenaUid ||
                !TryComp<LavalandBossArenaComponent>(arenaUid, out var arena) ||
                arena.Ended ||
                !arena.FightStarted ||
                xform.GridUid != arena.Grid ||
                !TryComp<MapGridComponent>(arena.Grid, out var grid) ||
                !_mobState.IsAlive(uid))
            {
                if (wendigo.Fighting)
                    StopFight(ent);
                continue;
            }

            if (!wendigo.Fighting)
            {
                wendigo.Fighting = true;
                wendigo.NextAttack = now + TimeSpan.FromSeconds(2);
            }

            UpdateSpeed(ent, arena, now);
            UpdateSteps(ent, (arena.Grid, grid), xform);
            UpdateSlam(ent, (arena.Grid, grid), now);
            UpdateEdge(ent, arena, (arena.Grid, grid), now);

            if (wendigo.ScreamAt is { } screamAt && now >= screamAt)
            {
                wendigo.ScreamAt = null;
                Scream(ent, xform);
            }

            if (wendigo.PendingTeleport is { } teleport && now >= teleport.At)
            {
                wendigo.PendingTeleport = null;
                Teleport(ent, (arena.Grid, grid), teleport.Tile);
                QueueShotgun(ent, teleport.Target, now);
            }

            for (var i = wendigo.PendingShots.Count - 1; i >= 0; i--)
            {
                var shot = wendigo.PendingShots[i];
                if (now < shot.FireAt)
                    continue;

                wendigo.PendingShots.RemoveAt(i);
                Fire(ent, shot, xform);
            }

            // The next attack waits for the last one's shockwaves to be gone: two volleys at once leave no way through.
            if (now >= wendigo.NextAttack && now >= wendigo.RootedUntil &&
                wendigo.PendingShots.Count == 0 && !HasShockwaves(uid))
            {
                Attack(ent, arena, (arena.Grid, grid), xform, now);
            }
        }
    }

    private void UpdateSpeed(Entity<LavalandWendigoComponent> ent, LavalandBossArenaComponent arena, TimeSpan now)
    {
        var rooted = now < ent.Comp.RootedUntil;
        var enraged = TryComp<DamageableComponent>(ent, out var damageable) &&
                      damageable.TotalDamage.Float() >= arena.ScaledMaxHealth * (1f - ent.Comp.EnrageHealthFraction);
        if (rooted == ent.Comp.Rooted && enraged == ent.Comp.Enraged)
            return;

        ent.Comp.Rooted = rooted;
        ent.Comp.Enraged = enraged;
        _movement.RefreshMovementSpeedModifiers(ent);
    }

    #region Attacks

    private void Attack(
        Entity<LavalandWendigoComponent> ent,
        LavalandBossArenaComponent arena,
        Entity<MapGridComponent> grid,
        TransformComponent xform,
        TimeSpan now)
    {
        if (PickTarget(ent, arena) is not { } target)
            return;

        ent.Comp.NextAttack = now + ent.Comp.AttackCooldown;
        switch (_random.Next(3))
        {
            case 0:
                ent.Comp.Slam = new LavalandWendigoSlam
                {
                    Center = _map.LocalToTile(grid, grid, xform.Coordinates),
                    NextRing = now,
                };
                ent.Comp.RootedUntil = now + ent.Comp.SlamStep * (ent.Comp.SlamRange + 1);
                break;

            case 1:
                // Where it comes out is marked first, and it shoots only from there.
                if (PickTileAround(ent, target, arena, grid) is { } tile)
                {
                    Spawn(ent.Comp.TeleportMarker, _map.GridTileToLocal(grid, grid, tile));
                    ent.Comp.PendingTeleport = new LavalandWendigoPendingTeleport(now + ent.Comp.TeleportWarning, tile, target);
                    ent.Comp.RootedUntil = now + ent.Comp.TeleportWarning;
                }
                else
                {
                    QueueShotgun(ent, target, now);
                }

                break;

            default:
                Teleport(ent, grid, arena.BossSpawnTile);
                ent.Comp.ScreamAt = now + ent.Comp.ScreamDelay;
                var start = now + ent.Comp.ScreamDelay + ent.Comp.ScreamDuration;
                var end = _random.Next(ent.Comp.Enraged ? 3 : 2) switch
                {
                    0 => QueueCircles(ent, start),
                    1 => QueueSpiral(ent, start, target),
                    _ => QueuePinwheel(ent, start),
                };
                ent.Comp.RootedUntil = end + ent.Comp.ShockwaveRest;
                ent.Comp.NextAttack = ent.Comp.RootedUntil + ent.Comp.ShockwaveCooldown;
                break;
        }
    }

    private void QueueShotgun(Entity<LavalandWendigoComponent> ent, EntityUid target, TimeSpan now)
    {
        if (TerminatingOrDeleted(target) || !TryGetDirection(ent, target, out var aim))
            return;

        foreach (var offset in ent.Comp.Enraged ? EnragedShotgunOffsets : ShotgunOffsets)
            Queue(ent, now, aim + Angle.FromDegrees(offset), ent.Comp.Shockwave, ent.Comp.SlowShockwaveSpeed, ent.Comp.ShockwaveCurve);
    }

    /// <summary>Full circles one after another, each one shifted into the gaps of the last.</summary>
    private TimeSpan QueueCircles(Entity<LavalandWendigoComponent> ent, TimeSpan start)
    {
        const int circles = 8;
        const int shots = 24;
        var step = TimeSpan.FromSeconds(ent.Comp.Enraged ? 0.4 : 0.6);
        var speed = ent.Comp.ShockwaveSpeed * (ent.Comp.Enraged ? 1f : 0.66f);
        for (var circle = 0; circle < circles; circle++)
        {
            for (var shot = 0; shot < shots; shot++)
            {
                var angle = Angle.FromDegrees((shot + circle % 2 * 0.5f) * 360f / shots);
                Queue(ent, start + step * circle, angle, ent.Comp.Shockwave, speed, ent.Comp.ShockwaveCurve);
            }
        }

        return start + step * circles;
    }

    /// <summary>Arms of shockwaves sweeping around: five slow ones, or two ever faster ones when enraged.</summary>
    private TimeSpan QueueSpiral(Entity<LavalandWendigoComponent> ent, TimeSpan start, EntityUid target)
    {
        const int steps = 40;
        var step = TimeSpan.FromSeconds(0.1);
        var arms = ent.Comp.Enraged ? 2 : 5;
        var direction = _random.Prob(0.5f) ? 1f : -1f;
        TryGetDirection(ent, target, out var aim);
        for (var i = 1; i <= steps; i++)
        {
            var turn = (5f + (ent.Comp.Enraged ? i / 6f : 0f)) * direction * i;
            for (var arm = 0; arm < arms; arm++)
            {
                var angle = aim + Angle.FromDegrees(turn + arm * 360f / arms);
                Queue(ent, start + step * i, angle, ent.Comp.SpiralShockwave, ent.Comp.ShockwaveSpeed, ent.Comp.ShockwaveCurve);
            }
        }

        return start + step * steps;
    }

    /// <summary>Two pinwheels of bent rays turning against each other: the way through them keeps closing.</summary>
    private TimeSpan QueuePinwheel(Entity<LavalandWendigoComponent> ent, TimeSpan start)
    {
        const int volleys = 12;
        const int rays = 5;
        var step = TimeSpan.FromSeconds(0.6);
        for (var volley = 0; volley < volleys; volley++)
        {
            for (var ray = 0; ray < rays; ray++)
            {
                var angle = ray * 360f / rays;
                var turn = volley * 5f;
                Queue(ent, start + step * volley, Angle.FromDegrees(angle - turn), ent.Comp.Shockwave, ent.Comp.SlowShockwaveSpeed, ent.Comp.WaveCurve);
                Queue(ent, start + step * volley, Angle.FromDegrees(angle + 180f / rays + turn), ent.Comp.Shockwave, ent.Comp.SlowShockwaveSpeed, -ent.Comp.WaveCurve);
            }
        }

        return start + step * volleys;
    }

    private void Scream(Entity<LavalandWendigoComponent> ent, TransformComponent xform)
    {
        _audio.PlayPvs(ent.Comp.ScreamSound, ent);
        _popup.PopupEntity(Loc.GetString("lavaland-wendigo-scream"), ent, PopupType.LargeCaution);

        _mobs.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, ent.Comp.ScreamRange, _mobs);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner || _mobState.IsDead(mob, mob))
                continue;

            if (TryComp<EmoteAnimationComponent>(mob, out var animation))
                _emoteAnimation.PlayEmoteAnimation(mob, animation, ent.Comp.ScreamEmote);

            if (_random.Prob(ent.Comp.ScreamDropChance) &&
                _hands.GetActiveItem(mob.Owner) != null &&
                _hands.TryDrop(mob.Owner, checkActionBlocker: false))
            {
                _popup.PopupEntity(Loc.GetString("lavaland-wendigo-scream-drop"), mob, mob, PopupType.LargeCaution);
            }
        }
    }

    #endregion

    #region Slam and steps

    /// <summary>Walking it stomps: whoever is next to it on every step is thrown off.</summary>
    private void UpdateSteps(Entity<LavalandWendigoComponent> ent, Entity<MapGridComponent> grid, TransformComponent xform)
    {
        var tile = _map.LocalToTile(grid, grid, xform.Coordinates);
        if (ent.Comp.LastTile == tile)
            return;

        var first = ent.Comp.LastTile == null;
        ent.Comp.LastTile = tile;
        if (first)
            return;

        Spawn(ent.Comp.StompEffect, _map.GridTileToLocal(grid, grid, tile));
        _audio.PlayPvs(ent.Comp.SlamSound, ent);
        Shock(ent, grid, tile, ent.Comp.StompRange, null);
    }

    private void UpdateSlam(Entity<LavalandWendigoComponent> ent, Entity<MapGridComponent> grid, TimeSpan now)
    {
        if (ent.Comp.Slam is not { } slam || now < slam.NextRing)
            return;

        _audio.PlayPvs(ent.Comp.SlamSound, ent);
        for (var x = -slam.Ring; x <= slam.Ring; x++)
        {
            for (var y = -slam.Ring; y <= slam.Ring; y++)
            {
                if (Math.Max(Math.Abs(x), Math.Abs(y)) == slam.Ring)
                    Spawn(ent.Comp.SlamEffect, _map.GridTileToLocal(grid, grid, slam.Center + new Vector2i(x, y)));
            }
        }

        Shock(ent, grid, slam.Center, slam.Ring + 0.5f, slam.Hit);
        slam.Ring++;
        slam.NextRing = now + ent.Comp.SlamStep;
        if (slam.Ring > ent.Comp.SlamRange)
            ent.Comp.Slam = null;
    }

    /// <summary>Hurts and throws away everyone on the ground within the square reaching <paramref name="range"/> to each side.</summary>
    /// <param name="hit">Those already thrown by this slam.</param>
    private void Shock(
        Entity<LavalandWendigoComponent> ent,
        Entity<MapGridComponent> grid,
        Vector2i center,
        float range,
        HashSet<EntityUid>? hit)
    {
        var coordinates = _map.GridTileToLocal(grid, grid, center);
        var origin = _transform.ToMapCoordinates(coordinates).Position;

        _mobs.Clear();
        // The corners of the square are farther than its sides.
        _lookup.GetEntitiesInRange(coordinates, range * 1.5f, _mobs);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner ||
                _mobState.IsDead(mob, mob) ||
                HasComp<ThrownItemComponent>(mob) ||
                !TryComp(mob, out TransformComponent? mobXform) ||
                mobXform.GridUid != grid.Owner)
            {
                continue;
            }

            var offset = _transform.WithEntityId(mobXform.Coordinates, grid).Position - coordinates.Position;
            if (MathF.Max(MathF.Abs(offset.X), MathF.Abs(offset.Y)) > range || hit != null && !hit.Add(mob))
                continue;

            var away = _transform.GetWorldPosition(mobXform) - origin;
            away = away.LengthSquared() < 0.01f ? _random.NextAngle().ToVec() : Vector2.Normalize(away);
            away = Angle.FromDegrees(_random.NextFloat(-10f, 10f)).RotateVec(away);

            _damageable.TryChangeDamage(mob.Owner, ent.Comp.SlamDamage, origin: ent);
            _stun.TryKnockdown(mob.Owner, ent.Comp.Knockdown, drop: false);
            _throwing.TryThrow(mob, away * ent.Comp.ThrowDistance, ent.Comp.ThrowSpeed, ent, recoil: false, playSound: false);
            _camera.KickCamera(mob, away);
            _popup.PopupEntity(Loc.GetString("lavaland-wendigo-thrown"), mob, mob, PopupType.LargeCaution);
        }
    }

    /// <summary>Nobody stays by the walls: the blizzard there throws them back towards the middle. The shockwaves fly through.</summary>
    private void UpdateEdge(
        Entity<LavalandWendigoComponent> ent,
        LavalandBossArenaComponent arena,
        Entity<MapGridComponent> grid,
        TimeSpan now)
    {
        if (arena.EdgeWidth <= 0 || now < ent.Comp.NextEdge)
            return;

        ent.Comp.NextEdge = now + ent.Comp.EdgeInterval;
        foreach (var participant in arena.Participants)
        {
            if (!_players.TryGetSessionById(participant, out var session) ||
                session.AttachedEntity is not { Valid: true } mob ||
                !_arenas.IsCountedParticipant(mob, arena) ||
                HasComp<ThrownItemComponent>(mob))
            {
                continue;
            }

            var xform = Transform(mob);
            if (!LavalandBossArenaSystem.IsAtEdge(arena, _map.LocalToTile(grid, grid, xform.Coordinates)))
                continue;

            Spawn(ent.Comp.StompEffect, xform.Coordinates);
            var back = _transform.ToMapCoordinates(_map.GridTileToLocal(grid, grid, arena.Origin)).Position - _transform.GetWorldPosition(xform);
            _damageable.TryChangeDamage(mob, ent.Comp.EdgeDamage, origin: ent);
            _throwing.TryThrow(mob, Vector2.Normalize(back) * ent.Comp.EdgeThrowDistance, ent.Comp.ThrowSpeed, ent, recoil: false, playSound: false);
            _popup.PopupEntity(Loc.GetString("lavaland-wendigo-edge"), mob, mob, PopupType.MediumCaution);
        }
    }

    #endregion

    #region Teleport

    private Vector2i? PickTileAround(
        Entity<LavalandWendigoComponent> ent,
        EntityUid target,
        LavalandBossArenaComponent arena,
        Entity<MapGridComponent> grid)
    {
        var center = _map.LocalToTile(grid, grid, Transform(target).Coordinates);
        var radius = ent.Comp.TeleportRadius;
        _tiles.Clear();
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                var tile = center + new Vector2i(x, y);
                if (Math.Max(Math.Abs(x), Math.Abs(y)) == radius &&
                    LavalandColossusSystem.IsInsideArena(arena, tile) &&
                    !LavalandBossArenaSystem.IsAtEdge(arena, tile) &&
                    _map.TryGetTileRef(grid, grid, tile, out var tileRef) &&
                    !tileRef.Tile.IsEmpty &&
                    !_turf.IsTileBlocked(grid, tile, CollisionGroup.MobMask, grid))
                {
                    _tiles.Add(tile);
                }
            }
        }

        return _tiles.Count > 0 ? _random.Pick(_tiles) : null;
    }

    private void Teleport(Entity<LavalandWendigoComponent> ent, Entity<MapGridComponent> grid, Vector2i tile)
    {
        Spawn(ent.Comp.StompEffect, Transform(ent).Coordinates);
        var destination = _map.GridTileToLocal(grid, grid, tile);
        _transform.SetCoordinates(ent, destination);
        if (TryComp<PhysicsComponent>(ent, out var body))
            _physics.SetLinearVelocity(ent, Vector2.Zero, body: body);

        // Not a step of its own.
        ent.Comp.LastTile = tile;
        Spawn(ent.Comp.StompEffect, destination);
        _audio.PlayPvs(ent.Comp.TeleportSound, ent);
    }

    #endregion

    #region Shockwaves

    private static void Queue(
        Entity<LavalandWendigoComponent> ent,
        TimeSpan at,
        Angle angle,
        EntProtoId prototype,
        float speed,
        float curve)
    {
        ent.Comp.PendingShots.Add(new LavalandWendigoPendingShot(at, angle, prototype, speed, curve));
    }

    private void Fire(Entity<LavalandWendigoComponent> ent, LavalandWendigoPendingShot shot, TransformComponent xform)
    {
        var projectile = Spawn(shot.Prototype, xform.Coordinates);
        var shockwave = EnsureComp<LavalandWendigoShockwaveComponent>(projectile);
        shockwave.Boss = ent;
        shockwave.TurnRate = MathHelper.DegreesToRadians(shot.Curve) * shot.Speed;
        _gun.ShootProjectile(projectile, shot.Angle.ToVec(), Vector2.Zero, ent, ent, shot.Speed);
    }

    private void SteerShockwaves(float frameTime)
    {
        var query = EntityQueryEnumerator<LavalandWendigoShockwaveComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var shockwave, out var body, out var xform))
        {
            var turn = new Angle(shockwave.TurnRate * frameTime);
            _physics.SetLinearVelocity(uid, turn.RotateVec(body.LinearVelocity), body: body);
            _transform.SetLocalRotation(uid, xform.LocalRotation + turn, xform);
        }
    }

    private bool HasShockwaves(EntityUid boss)
    {
        var query = EntityQueryEnumerator<LavalandWendigoShockwaveComponent>();
        while (query.MoveNext(out _, out var shockwave))
        {
            if (shockwave.Boss == boss)
                return true;
        }

        return false;
    }

        private void DeleteShockwaves(EntityUid boss)
    {
        var query = EntityQueryEnumerator<LavalandWendigoShockwaveComponent>();
        while (query.MoveNext(out var uid, out var shockwave))
        {
            if (shockwave.Boss == boss)
                QueueDel(uid);
        }
    }

    #endregion

    private void StopFight(Entity<LavalandWendigoComponent> ent)
    {
        ent.Comp.Fighting = false;
        ent.Comp.Rooted = false;
        ent.Comp.Enraged = false;
        ent.Comp.RootedUntil = TimeSpan.Zero;
        ent.Comp.ScreamAt = null;
        ent.Comp.PendingTeleport = null;
        ent.Comp.LastTile = null;
        ent.Comp.Slam = null;
        ent.Comp.PendingShots.Clear();
        _movement.RefreshMovementSpeedModifiers(ent);
        DeleteShockwaves(ent);
    }

    /// <summary>The nearest of those fighting it.</summary>
    private EntityUid? PickTarget(EntityUid uid, LavalandBossArenaComponent arena)
    {
        EntityUid? nearest = null;
        var best = float.MaxValue;
        var origin = _transform.GetWorldPosition(uid);
        foreach (var participant in arena.Participants)
        {
            if (!_players.TryGetSessionById(participant, out var session) ||
                session.AttachedEntity is not { Valid: true } mob ||
                !_arenas.IsCountedParticipant(mob, arena))
            {
                continue;
            }

            var distance = Vector2.DistanceSquared(origin, _transform.GetWorldPosition(mob));
            if (distance >= best)
                continue;

            best = distance;
            nearest = mob;
        }

        return nearest;
    }

    private bool TryGetDirection(EntityUid from, EntityUid to, out Angle angle)
    {
        var direction = _transform.GetWorldPosition(to) - _transform.GetWorldPosition(from);
        angle = direction.ToAngle();
        return direction.LengthSquared() > 0.001f;
    }
}
