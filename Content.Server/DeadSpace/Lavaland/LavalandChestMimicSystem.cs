// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Gatherable.Components;
using Content.Server.NameIdentifier;
using Content.Shared.Audio;
using Content.Shared.Body.Part;
using Content.Shared.Chasm;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.DeadSpace.Lavaland.Components;
using Content.Shared.Destructible;
using Content.Shared.EntityTable;
using Content.Shared.Ghost;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Tiles;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Lavaland;

/// <inheritdoc cref="LavalandChestMimicComponent"/>
public sealed partial class LavalandChestMimicSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityTableSystem _tables = default!;
    [Dependency] private FixtureSystem _fixtures = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedPlayerManager _players = default!;
    [Dependency] private LimbWoundSystem _limbs = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDestructibleSystem _destructible = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly TimeSpan ThinkInterval = TimeSpan.FromSeconds(0.15);

    /// <summary>Ways to run, from straight away from the chaser to almost past them.</summary>
    private static readonly float[] Turns = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f };

    /// <summary>It leaps only more or less away from the chaser.</summary>
    private const float MaxLeapTurn = 60f;

    private const string ChestFixture = "chest";

    private enum Ground : byte
    {
        Free,
        Lava,
        Blocked,
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandChestMimicComponent, MapInitEvent>(OnMapInit, after: [typeof(NameIdentifierSystem)]);
        SubscribeLocalEvent<LavalandChestMimicComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<LavalandChestMimicComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<LavalandChestMimicComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<LavalandChestMimicComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<LavalandChestMimicComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    /// <summary>Spawns a reward: next to a chest among them a mimic may lie, looking like one chest more.</summary>
    public EntityUid SpawnReward(EntProtoId reward, EntityCoordinates coordinates)
    {
        if (_proto.TryIndex(reward, out var prototype) &&
            prototype.TryGetComponent<LavalandMimicableChestComponent>(out var chest, _factory) &&
            _random.Prob(Math.Clamp(chest.Chance, 0f, 1f)))
        {
            Spawn(chest.Mimic, BesideChest(coordinates));
        }

        return Spawn(reward, coordinates);
    }

    /// <summary>A free tile next to the chest, a random one; the chest's own if there is none.</summary>
    private EntityCoordinates BesideChest(EntityCoordinates coordinates)
    {
        if (_transform.GetGrid(coordinates) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return coordinates;

        var origin = _transform.ToMapCoordinates(coordinates).Position;
        var turns = Turns.ToArray();
        _random.Shuffle(turns);
        foreach (var turn in turns)
        {
            var spot = origin + Angle.FromDegrees(turn).RotateVec(Vector2.UnitY) * 1.5f;
            if (GroundAt((gridUid, grid), spot) == Ground.Free)
                return _map.GridTileToLocal(gridUid, grid, _map.WorldToTile(gridUid, grid, spot));
        }

        return coordinates;
    }

    private void OnMapInit(Entity<LavalandChestMimicComponent> ent, ref MapInitEvent args)
    {
        SetState(ent, LavalandChestMimicState.Sleep);
        // A chest falls into a chasm, and has no number after its name: so does, and has not, the mimic.
        RemComp<LavalandChasmImmuneComponent>(ent);
        if (Prototype(ent) is { } prototype)
            _metaData.SetEntityName(ent, prototype.Name);
    }

    /// <summary>
    /// Until now it was a chest to the physics too: a body that bars the way, as two creatures never do for each other.
    /// </summary>
    private void BecomeCreature(EntityUid uid)
    {
        // First: whether it can move is checked anew when the body type changes, not when this is removed.
        RemComp<BlockMovementComponent>(uid);
        if (TryComp<PhysicsComponent>(uid, out var body) && body.BodyType == BodyType.Dynamic)
        {
            _fixtures.DestroyFixture(uid, ChestFixture, body: body);
            _physics.SetBodyType(uid, BodyType.KinematicController, body: body);
        }
    }

    #region Disguise

    private void OnInteractHand(Entity<LavalandChestMimicComponent> ent, ref InteractHandEvent args)
    {
        if (!args.Handled)
            args.Handled = TryOpen(ent, args.User);
    }

    private void OnActivate(Entity<LavalandChestMimicComponent> ent, ref ActivateInWorldEvent args)
    {
        if (!args.Handled && args.Complex)
            args.Handled = TryOpen(ent, args.User);
    }

    private void OnGetVerbs(Entity<LavalandChestMimicComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.State != LavalandChestMimicState.Sleep)
            return;

        var user = args.User;
        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("verb-common-open"),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/open.svg.192dpi.png")),
            Act = () => TryOpen(ent, user),
        });
    }

    /// <summary>Someone tries to open it: a bite in the leg, and away it runs.</summary>
    private bool TryOpen(Entity<LavalandChestMimicComponent> ent, EntityUid user)
    {
        if (ent.Comp.State != LavalandChestMimicState.Sleep || !_mobState.IsAlive(ent) ||
            !HasComp<MobStateComponent>(user) || HasComp<GhostComponent>(user))
        {
            return false;
        }

        Bite(ent, user);
        Reveal(ent, user);
        return true;
    }

    private void Bite(Entity<LavalandChestMimicComponent> ent, EntityUid target)
    {
        _limbs.SetLedgerZone(target, PickLeg(target));
        _damageable.TryChangeDamage(target, ent.Comp.BiteDamage, origin: ent);
        _limbs.SetLedgerZone(target, null);
        _movementMod.TryUpdateMovementSpeedModDuration(target, ent.Comp.BiteSlowEffect, ent.Comp.BiteSlowTime, ent.Comp.BiteSlowMultiplier);
        _audio.PlayPvs(ent.Comp.BiteSound, ent);
        _popup.PopupEntity(Loc.GetString("lavaland-chest-mimic-bite"), target, target, PopupType.LargeCaution);
    }

    /// <summary>A leg that is still there.</summary>
    private LimbZone? PickLeg(EntityUid target)
    {
        if (!TryComp<LimbBodyComponent>(target, out var limbs))
            return null;

        var first = _random.Prob(0.5f) ? LimbZone.LegLeft : LimbZone.LegRight;
        var second = first == LimbZone.LegLeft ? LimbZone.LegRight : LimbZone.LegLeft;
        if (HasZone(limbs, first))
            return first;

        return HasZone(limbs, second) ? second : null;
    }

    private static bool HasZone(LimbBodyComponent limbs, LimbZone zone)
    {
        var index = LimbWoundRules.Index(zone);
        return (uint) index < (uint) limbs.Zones.Count && !limbs.Zones[index].Severed;
    }

    /// <summary>Hit by someone, it stops pretending as well, but does not bite.</summary>
    private void OnDamageChanged(Entity<LavalandChestMimicComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased && args.Origin is { } origin && origin != ent.Owner && _mobState.IsAlive(ent) &&
            HasComp<ActorComponent>(origin))
        {
            Reveal(ent, origin);
        }
    }

    private void Reveal(Entity<LavalandChestMimicComponent> ent, EntityUid by)
    {
        if (ent.Comp.State != LavalandChestMimicState.Sleep)
            return;

        var now = _timing.CurTime;
        ent.Comp.Victim = by;
        ent.Comp.Threat = by;
        ent.Comp.LastSeen = now;
        ent.Comp.StateUntil = now + ent.Comp.OpenTime;
        ent.Comp.Speed = ent.Comp.BaseSpeed;
        SetState(ent, LavalandChestMimicState.Open);
        BecomeCreature(ent);
        _ambient.SetAmbience(ent, true);

        EnsureComp<LavalandChasmImmuneComponent>(ent);
        if (TryComp<PullableComponent>(ent, out var pullable))
        {
            _pulling.TryStopPull(ent, pullable);
            RemComp<PullableComponent>(ent);
        }

        // It has no AI: its mover listens to this system as to one while it is an active NPC.
        EnsureComp<ActiveNPCComponent>(ent);
    }

    private void OnMobStateChanged(Entity<LavalandChestMimicComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || ent.Comp.State == LavalandChestMimicState.Dead)
            return;

        SetState(ent, LavalandChestMimicState.Dead);
        BecomeCreature(ent);
        _ambient.SetAmbience(ent, false);
        RemComp<ActiveNPCComponent>(ent);

        var coordinates = Transform(ent).Coordinates;
        foreach (var loot in _tables.GetSpawns(_proto.Index(ent.Comp.Loot)))
        {
            Spawn(loot, coordinates);
        }
    }

    #endregion

    #region Flight

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<LavalandChestMimicComponent, InputMoverComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var mimic, out var mover, out var xform))
        {
            if (mimic.State is LavalandChestMimicState.Sleep or LavalandChestMimicState.Dead)
                continue;

            if (now >= mimic.NextThink)
            {
                mimic.NextThink = now + ThinkInterval;
                Think((uid, mimic), xform, now);
            }

            if (mimic.State != LavalandChestMimicState.Run || mimic.Heading == Vector2.Zero || HasComp<ThrownItemComponent>(uid))
                continue;

            mover.CurTickSprintMovement = mimic.Heading;
            mover.LastInputTick = _timing.CurTick;
            mover.LastInputSubTick = ushort.MaxValue;
        }
    }

    private void Think(Entity<LavalandChestMimicComponent> ent, TransformComponent xform, TimeSpan now)
    {
        var mimic = ent.Comp;
        var position = _transform.GetWorldPosition(xform);
        if (NearestWatcher(mimic, xform.MapID, position) is { } watcher)
        {
            mimic.Threat = watcher;
            mimic.LastSeen = now;
        }
        else if (now - mimic.LastSeen >= mimic.VanishTime)
        {
            if (mimic.Victim is { } victim && !TerminatingOrDeleted(victim))
                _popup.PopupEntity(Loc.GetString("lavaland-chest-mimic-escaped"), victim, victim, PopupType.Large);
            QueueDel(ent);
            return;
        }

        switch (mimic.State)
        {
            case LavalandChestMimicState.Open:
                if (now >= mimic.StateUntil)
                    SetState(ent, LavalandChestMimicState.Run);
                return;
            case LavalandChestMimicState.Crouch:
                if (now >= mimic.StateUntil)
                {
                    mimic.NextJump = now + mimic.JumpCooldown;
                    SetState(ent, LavalandChestMimicState.Run);
                    _throwing.TryThrow(ent, mimic.Leap, mimic.JumpSpeed, compensateFriction: true, playSound: false, doSpin: false);
                }
                else if (now >= mimic.NextSnow)
                {
                    mimic.NextSnow = now + mimic.SnowInterval;
                    Spawn(mimic.SnowEffect, xform.Coordinates.Offset(_random.NextVector2(0.5f)));
                }

                return;
        }

        if (HasComp<ThrownItemComponent>(ent))
            return;

        if (mimic.Threat is not { } threat || TerminatingOrDeleted(threat) || Transform(threat).MapID != xform.MapID ||
            xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            mimic.Heading = Vector2.Zero;
            return;
        }

        var away = position - _transform.GetWorldPosition(threat);
        var distance = away.Length();
        UpdateSpeed(ent, threat, distance);
        PickHeading(ent, (gridUid, grid), position, distance > 0.01f ? away / distance : _random.NextAngle().ToVec(), now);
    }

    /// <summary>A little faster than the chaser; once they fall behind, slower, until they have caught up.</summary>
    private void UpdateSpeed(Entity<LavalandChestMimicComponent> ent, EntityUid threat, float distance)
    {
        var mimic = ent.Comp;
        if (distance > mimic.FarRange)
            mimic.Slowed = true;
        else if (distance < mimic.CaughtUpRange)
            mimic.Slowed = false;

        var wanted = mimic.SlowSpeed;
        if (!mimic.Slowed)
        {
            var chaser = TryComp<MovementSpeedModifierComponent>(threat, out var speed) ? speed.CurrentSprintSpeed : 0f;
            wanted = Math.Clamp(chaser + mimic.SpeedLead, mimic.BaseSpeed, mimic.MaxSpeed);
        }

        var step = mimic.SpeedChange * (float) ThinkInterval.TotalSeconds;
        var next = mimic.Speed + Math.Clamp(wanted - mimic.Speed, -step, step);
        if (TryComp<MovementSpeedModifierComponent>(ent, out var own) && MathHelper.CloseTo(own.BaseSprintSpeed, next))
            return;

        mimic.Speed = next;
        _movement.ChangeBaseSpeed(ent, next, next, MovementSpeedModifierComponent.DefaultAcceleration);
    }

    /// <summary>
    /// Away from the chaser by the first free way. Lava in that way: it crouches to leap over, if there is a place to
    /// land; with none, or just after a leap, it runs along the shore.
    /// </summary>
    private void PickHeading(Entity<LavalandChestMimicComponent> ent, Entity<MapGridComponent> grid, Vector2 position, Vector2 away, TimeSpan now)
    {
        var mimic = ent.Comp;
        var fallback = Vector2.Zero;
        var gnawed = false;
        foreach (var turn in Turns)
        {
            // No way out ahead: through the rock, rather than back past the chaser.
            if (!gnawed && Math.Abs(turn) > MaxLeapTurn)
            {
                gnawed = true;
                if (TryGnaw(ent, grid, position, away, now))
                    return;
            }

            var direction = Angle.FromDegrees(turn).RotateVec(away);
            var near = GroundAt(grid, position + direction * 0.9f);
            var far = GroundAt(grid, position + direction * 1.8f);
            if (near == Ground.Free && far == Ground.Free)
            {
                mimic.Heading = direction;
                return;
            }

            if (near != Ground.Blocked && (near == Ground.Lava || far == Ground.Lava) && Math.Abs(turn) <= MaxLeapTurn &&
                now >= mimic.NextJump && TryFindLanding(mimic, grid, position, direction, out var leap))
            {
                mimic.Leap = leap;
                mimic.Heading = Vector2.Zero;
                mimic.StateUntil = now + mimic.JumpWindup;
                SetState(ent, LavalandChestMimicState.Crouch);
                return;
            }

            if (near == Ground.Free && fallback == Vector2.Zero)
                fallback = direction;
        }

        mimic.Heading = fallback;
    }

    /// <summary>
    /// Digs a tunnel straight away from the chaser: gnaws the rock of the next tile, then walks on along the middle of
    /// the tiles, so as not to catch on the corners. False if there is no rock in that way, or it cannot be mined.
    /// </summary>
    private bool TryGnaw(Entity<LavalandChestMimicComponent> ent, Entity<MapGridComponent> grid, Vector2 position, Vector2 away, TimeSpan now)
    {
        var mimic = ent.Comp;
        var tile = _map.WorldToTile(grid, grid, position);
        var step = Angle.FromWorldVec(away).GetCardinalDir().ToIntVec();
        var goal = tile;
        var rock = RockAt(grid, tile + step);
        if (rock == null)
        {
            if (GroundAt(grid, _map.GridTileToWorldPos(grid, grid, tile + step)) != Ground.Free || RockAt(grid, tile + step * 2) == null)
                return false;

            goal = tile + step;
        }
        else if (now >= mimic.NextGnaw)
        {
            mimic.NextGnaw = now + mimic.GnawTime;
            _audio.PlayPvs(mimic.BiteSound, ent);
            Spawn(mimic.SnowEffect, _map.GridTileToLocal(grid, grid, tile + step));
            _destructible.DestroyEntity(rock.Value);
        }

        var offset = _map.GridTileToWorldPos(grid, grid, goal) - position;
        mimic.Heading = offset.Length() > 0.1f ? offset.Normalized() : Vector2.Zero;
        return true;
    }

    /// <summary>The rock on the tile, if a pickaxe would take it.</summary>
    private EntityUid? RockAt(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (TryComp<GatherableComponent>(uid, out var gatherable) && gatherable.ToolWhitelist?.Tags is { Count: > 0 })
                return uid;
        }

        return null;
    }

    /// <summary>The farthest free tile past the lava that can be reached without hitting a wall.</summary>
    private bool TryFindLanding(LavalandChestMimicComponent mimic, Entity<MapGridComponent> grid, Vector2 position, Vector2 direction, out Vector2 leap)
    {
        leap = Vector2.Zero;
        var lava = false;
        for (var distance = 1; distance <= mimic.JumpRange; distance++)
        {
            var ground = GroundAt(grid, position + direction * distance);
            if (ground == Ground.Blocked)
                break;

            if (ground == Ground.Lava)
                lava = true;
            else if (lava)
                leap = direction * distance;
        }

        return leap != Vector2.Zero;
    }

    private Ground GroundAt(Entity<MapGridComponent> grid, Vector2 worldPosition)
    {
        var tile = _map.WorldToTile(grid, grid, worldPosition);
        if (!_map.TryGetTileRef(grid, grid, tile, out var tileRef) || tileRef.Tile.IsEmpty ||
            _turf.IsTileBlocked(tileRef, CollisionGroup.MobMask))
        {
            return Ground.Blocked;
        }

        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (HasComp<LavaComponent>(uid) || HasComp<ChasmComponent>(uid))
                return Ground.Lava;
        }

        return Ground.Free;
    }

    /// <summary>The nearest living player who has it on their screen.</summary>
    private EntityUid? NearestWatcher(LavalandChestMimicComponent mimic, MapId map, Vector2 position)
    {
        EntityUid? nearest = null;
        var best = float.MaxValue;
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { Valid: true } player || HasComp<GhostComponent>(player) || HasComp<BodyPartComponent>(player) ||
                !_mobState.IsAlive(player) || Transform(player).MapID != map)
            {
                continue;
            }

            var offset = _transform.GetWorldPosition(player) - position;
            if (Math.Abs(offset.X) > mimic.ScreenHalfSize.X || Math.Abs(offset.Y) > mimic.ScreenHalfSize.Y ||
                offset.LengthSquared() >= best)
            {
                continue;
            }

            best = offset.LengthSquared();
            nearest = player;
        }

        return nearest;
    }

    #endregion

    private void SetState(Entity<LavalandChestMimicComponent> ent, LavalandChestMimicState state)
    {
        ent.Comp.State = state;
        _appearance.SetData(ent, LavalandChestMimicVisuals.State, state);
    }
}
