// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.DeadSpace.Lavaland.SecretBoss;
using Content.Server.Humanoid.Systems;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared.Body.Part;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.Ghost;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>
/// Necromorphs dig out from under the snow next to players far out on the land, see
/// <see cref="LavalandNecromorphAmbushConfig"/>.
/// </summary>
public sealed partial class LavalandNecromorphAmbushSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private RandomHumanoidSystem _randomHumanoid = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    /// <summary>When each player out there is rolled for next.</summary>
    private readonly Dictionary<EntityUid, TimeSpan> _nextRoll = new();

    private readonly List<PendingNecromorph> _pending = new();
    private readonly List<EntityUid> _gone = new();
    private TimeSpan _nextCheck;

    private readonly record struct PendingNecromorph(
        TimeSpan At,
        EntityCoordinates Coordinates,
        string Settings,
        ProtoId<NpcFactionPrototype> Faction,
        TimeSpan Emerge,
        EntProtoId? Effect);

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        SpawnPending(now);
        UpdateEmerging(now);
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;
        ForgetGone();

        var players = EntityQueryEnumerator<ActorComponent, MobStateComponent, TransformComponent>();
        while (players.MoveNext(out var player, out _, out var mobState, out var xform))
        {
            if (!TryComp<LavalandMapComponent>(xform.MapUid, out var lavaland) ||
                lavaland.Planet.Id == null ||
                !_prototype.TryIndex(lavaland.Planet, out var planet) ||
                !planet.NecromorphAmbush.Enabled ||
                !IsEligible(player, mobState, xform, planet.NecromorphAmbush))
            {
                continue;
            }

            var config = planet.NecromorphAmbush;
            // The first time out there only starts the count.
            if (!_nextRoll.TryGetValue(player, out var next))
            {
                _nextRoll[player] = now + config.PlayerCooldown;
                continue;
            }

            if (now < next)
                continue;

            _nextRoll[player] = now + config.PlayerCooldown;
            if (_random.Prob(config.Chance))
                Ambush(player, xform, config, now);
        }
    }

    /// <summary>Alive, out on the land itself (not on a grid of its own), far enough from the middle of the map.</summary>
    private bool IsEligible(EntityUid player, MobStateComponent mobState, TransformComponent xform, LavalandNecromorphAmbushConfig config)
    {
        if (HasComp<GhostComponent>(player) ||
            HasComp<BodyPartComponent>(player) ||
            // Asleep by the Celestial's pit: untouchable meanwhile.
            HasComp<LavalandCelestialDreamerComponent>(player) ||
            !_mobState.IsAlive(player, mobState) ||
            xform.GridUid != xform.MapUid)
        {
            return false;
        }

        var position = _transform.GetWorldPosition(xform);
        return MathF.Abs(position.X) >= config.MinAxisDistance || MathF.Abs(position.Y) >= config.MinAxisDistance;
    }

    private void Ambush(EntityUid player, TransformComponent xform, LavalandNecromorphAmbushConfig config, TimeSpan now)
    {
        if (config.Settings.Count == 0 ||
            xform.GridUid is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            return;
        }

        var count = _random.Next(Math.Max(1, config.MinCount), Math.Max(config.MinCount, config.MaxCount) + 1);
        var playerPos = _transform.GetWorldPosition(xform);
        var any = false;
        for (var i = 0; i < count; i++)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var offset = _random.NextAngle().ToVec() *
                             _random.NextFloat(config.SpawnDistanceMin, MathF.Max(config.SpawnDistanceMin, config.SpawnDistanceMax));
                var tile = _map.LocalToTile(gridUid, grid, _transform.ToCoordinates(gridUid, new MapCoordinates(playerPos + offset, xform.MapID)));
                if (!IsFreeTile(gridUid, grid, tile))
                    continue;

                var coordinates = _map.GridTileToLocal(gridUid, grid, tile);
                if (config.EmergeEffect is { } effect)
                    Spawn(effect, coordinates);
                if (config.EmergeSound != null)
                    _audio.PlayPvs(config.EmergeSound, coordinates);

                _pending.Add(new PendingNecromorph(now + config.EmergeDelay, coordinates, _random.Pick(config.Settings), config.Faction,
                    config.EmergeDuration, config.EmergeEffect));
                any = true;
                break;
            }
        }

        if (any)
            _popup.PopupEntity(Loc.GetString("lavaland-necromorph-ambush"), player, player, PopupType.LargeCaution);
    }

    /// <summary>Open snow: no rock, chasm, plasma pool or anything else standing on it.</summary>
    private bool IsFreeTile(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        if (!_map.TryGetTileRef(gridUid, grid, tile, out var tileRef) ||
            tileRef.Tile.IsEmpty ||
            _turf.IsSpace(tileRef) ||
            _turf.IsTileBlocked(tileRef, CollisionGroup.Impassable))
        {
            return false;
        }

        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        return !anchored.MoveNext(out _);
    }

    private void SpawnPending(TimeSpan now)
    {
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var pending = _pending[i];
            if (now < pending.At)
                continue;

            _pending.RemoveAt(i);
            if (TerminatingOrDeleted(pending.Coordinates.EntityId))
                continue;

            var mob = _randomHumanoid.SpawnRandomHumanoid(pending.Settings, pending.Coordinates, Loc.GetString("lavaland-necromorph-ambush-name"));

            // Turned right away, not a moment later: no living man is seen climbing out of the snow.
            if (HasComp<InitialNecroficationComponent>(mob))
            {
                var ev = new InitialNecroficationEvent();
                RaiseLocalEvent(mob, ref ev);
            }

            if (HasComp<NecromorfComponent>(mob))
            {
                _faction.ClearFactions(mob, dirty: false);
                _faction.AddFaction(mob, pending.Faction.Id);
            }

            if (pending.Emerge <= TimeSpan.Zero)
                continue;

            // Climbing out of the snow: drawn sunk in it, its brain off until it is all the way out.
            if (pending.Effect is { } effect)
                Spawn(effect, pending.Coordinates);
            var emerge = EnsureComp<LavalandSnowEmergeComponent>(mob);
            emerge.Start = now;
            emerge.Duration = (float) pending.Emerge.TotalSeconds;
            Dirty(mob, emerge);
            _npc.SleepNPC(mob);
        }
    }

    private void UpdateEmerging(TimeSpan now)
    {
        var query = EntityQueryEnumerator<LavalandSnowEmergeComponent, HTNComponent>();
        while (query.MoveNext(out var uid, out var emerge, out var htn))
        {
            if (now < emerge.Start + TimeSpan.FromSeconds(emerge.Duration))
            {
                // Anything waking it meanwhile (a change of its mob state) is undone.
                if (HasComp<ActiveNPCComponent>(uid))
                    _npc.SleepNPC(uid, htn);
                continue;
            }

            RemCompDeferred<LavalandSnowEmergeComponent>(uid);
            if (_mobState.IsAlive(uid))
                _npc.WakeNPC(uid, htn);
        }
    }

    private void ForgetGone()
    {
        _gone.Clear();
        foreach (var player in _nextRoll.Keys)
        {
            if (TerminatingOrDeleted(player))
                _gone.Add(player);
        }

        foreach (var player in _gone)
        {
            _nextRoll.Remove(player);
        }
    }
}
