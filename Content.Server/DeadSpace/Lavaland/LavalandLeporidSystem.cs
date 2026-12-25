// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Gatherable.Components;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Parallax;
using Content.Server.Temperature.Systems;
using Content.Shared.Alert;
using Content.Shared.Chasm;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Ghost;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Pulling.Events;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Temperature.Components;
using Content.Shared.Tiles;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Lavaland;

/// <inheritdoc cref="LavalandLeporidComponent"/>
public sealed partial class LavalandLeporidSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private BiomeSystem _biome = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedPlayerManager _players = default!;
    [Dependency] private LavalandTamingSystem _taming = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NPCRetaliationSystem _retaliation = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private TemperatureSystem _temperature = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly SoundSpecifier EatSound = new SoundCollectionSpecifier("eating");
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>Pack mates farther than this do not come to help.</summary>
    private const float HelpRange = 20f;

    /// <summary>One blow at any of the pack, and no one of it trusts the offender more than this ever again.</summary>
    private const float EnemyTrust = -1f;

    private static readonly ProtoId<TagPrototype> HideTag = "LavalandLeporidHide";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandLeporidComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<LavalandLeporidComponent, InteractHandEvent>(OnInteractHand, before: [typeof(InteractionPopupSystem)]);
        SubscribeLocalEvent<LavalandLeporidComponent, BeingPulledAttemptEvent>(OnPullAttempt);
        SubscribeLocalEvent<LavalandLeporidComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<LavalandLeporidComponent, LavalandTamedEvent>(OnTamed);
        SubscribeLocalEvent<LavalandLeporidComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<LavalandLeporidComponent, DamageChangedEvent>(OnDamageChanged, after: [typeof(NPCRetaliationSystem)]);
        // The same order as above: a system must subscribe to an event with one ordering only.
        SubscribeLocalEvent<HTNComponent, DamageChangedEvent>(OnCreatureHurt, after: [typeof(NPCRetaliationSystem)]);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var packs = EntityQueryEnumerator<LavalandLeporidPackComponent, TransformComponent>();
        while (packs.MoveNext(out var uid, out var pack, out var xform))
        {
            if (pack.SpawnAt == TimeSpan.Zero)
                pack.SpawnAt = now + pack.Delay;
            else if (now >= pack.SpawnAt && !TerminatingOrDeleted(uid))
                SpawnPack((uid, pack), xform);
        }

        var query = EntityQueryEnumerator<LavalandLeporidComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var leporid, out var xform))
        {
            if (now < leporid.NextUpdate)
                continue;

            leporid.NextUpdate = now + UpdateInterval;
            if (_mobState.IsDead(uid))
                continue;

            if (TryComp<LavalandTamedComponent>(uid, out var tamed))
            {
                leporid.Leader = null;
                // Tamed by something other than food, it trusts its master all the same.
                if (tamed.Tamer is { } master && leporid.Trust.GetValueOrDefault(master) < leporid.PullTrust)
                    leporid.Trust[master] = leporid.MaxTrust;
            }
            else
            {
                FollowLeader((uid, leporid));
                AttackEnemies((uid, leporid), xform);
            }

            WarmFriends(leporid, xform, now);
        }
    }

    #region Pack

    private void SpawnPack(Entity<LavalandLeporidPackComponent> ent, TransformComponent xform)
    {
        ClearRocks(xform, ent.Comp.Radius);
        var spots = FreeSpots(xform, ent.Comp.Radius);
        var taken = new List<Vector2>();
        var pack = new List<EntityUid>();
        var adults = _random.Next(ent.Comp.MinAdults, ent.Comp.MaxAdults + 1);
        var pups = _random.Next(ent.Comp.MinPups, ent.Comp.MaxPups + 1);
        for (var i = 0; i < adults + pups; i++)
        {
            // Each as far from the others as the place allows: an adult is several tiles long. No room left - fewer of them.
            if (spots.Count == 0)
                break;

            var spot = taken.Count == 0 ? _random.Pick(spots) : spots.MaxBy(s => taken.Min(t => Vector2.DistanceSquared(s.Position, t)));
            spots.Remove(spot);
            taken.Add(spot.Position);
            var mob = Spawn(i < adults ? ent.Comp.Adult : ent.Comp.Pup, spot);
            pack.Add(mob);
            if (TryComp<LavalandLeporidComponent>(mob, out var leporid))
                leporid.Pack = pack;
        }

        QueueDel(ent);
    }

    /// <summary>The pack lives in a clearing: no rocks there, nor will the biome put any later.</summary>
    private void ClearRocks(TransformComponent xform, int radius)
    {
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var rocks = new List<EntityUid>();
        var reserved = new List<(Vector2i, Tile)>();
        foreach (var tile in TilesAround(_map.LocalToTile(gridUid, grid, xform.Coordinates), radius))
        {
            reserved.Clear();
            _biome.ReserveTiles(gridUid, new Box2(tile.X + 0.1f, tile.Y + 0.1f, tile.X + 0.9f, tile.Y + 0.9f), reserved, mapGrid: grid);

            var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
            while (anchored.MoveNext(out var uid))
            {
                // What a pickaxe would take.
                if (TryComp<GatherableComponent>(uid, out var gatherable) && gatherable.ToolWhitelist?.Tags is { Count: > 0 })
                    rocks.Add(uid.Value);
            }
        }

        foreach (var rock in rocks)
        {
            Del(rock);
        }
    }

    private static IEnumerable<Vector2i> TilesAround(Vector2i center, int radius)
    {
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                if (x * x + y * y <= radius * (radius + 1))
                    yield return center + new Vector2i(x, y);
            }
        }
    }

    private List<EntityCoordinates> FreeSpots(TransformComponent xform, int radius)
    {
        var spots = new List<EntityCoordinates>();
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return spots;

        foreach (var tile in TilesAround(_map.LocalToTile(gridUid, grid, xform.Coordinates), radius))
        {
            if (_map.TryGetTileRef(gridUid, grid, tile, out var tileRef) && !tileRef.Tile.IsEmpty &&
                !_turf.IsTileBlocked(tileRef, CollisionGroup.MobMask) && !IsHazard(gridUid, grid, tile))
            {
                spots.Add(_map.GridTileToLocal(gridUid, grid, tile));
            }
        }

        return spots;
    }

    private bool IsHazard(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (HasComp<LavaComponent>(uid) || HasComp<ChasmComponent>(uid))
                return true;
        }

        return false;
    }

    /// <summary>The whole pack walks after one of them; that one dead or gone, after the next.</summary>
    private void FollowLeader(Entity<LavalandLeporidComponent> ent)
    {
        var leader = PickLeader(ent);
        if (leader == ent.Comp.Leader)
            return;

        ent.Comp.Leader = leader;
        if (!TryComp<HTNComponent>(ent, out var htn))
            return;

        if (htn.Plan != null)
            _htn.ShutdownPlan(htn);

        if (leader != ent.Owner)
            _npc.SetBlackboard(ent, NPCBlackboard.FollowTarget, new EntityCoordinates(leader, Vector2.Zero));
        else
            htn.Blackboard.Remove<EntityCoordinates>(NPCBlackboard.FollowTarget);

        _htn.Replan(htn);
    }

    /// <summary>The first wild adult; with none left, the first adult at all; with none, the first pup.</summary>
    private EntityUid PickLeader(Entity<LavalandLeporidComponent> ent)
    {
        EntityUid? best = null;
        var bestRank = int.MaxValue;
        foreach (var mob in ent.Comp.Pack)
        {
            if (TerminatingOrDeleted(mob) || _mobState.IsDead(mob) || !TryComp<LavalandLeporidComponent>(mob, out var leporid) ||
                Transform(mob).MapID != Transform(ent).MapID)
            {
                continue;
            }

            var tamed = HasComp<LavalandTamedComponent>(mob);
            var rank = leporid.Pup ? (tamed ? 3 : 2) : (tamed ? 1 : 0);
            if (rank >= bestRank)
                continue;

            bestRank = rank;
            best = mob;
        }

        return best ?? ent.Owner;
    }

    #endregion

    #region Trust

    private void OnDamageChanged(Entity<LavalandLeporidComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageDelta is not { } delta || args.Origin is not { } origin ||
            origin == ent.Owner || !HasComp<MobStateComponent>(origin))
        {
            return;
        }

        if (!args.DamageIncreased)
        {
            // Those it hates cannot win it back.
            if (ent.Comp.Trust.GetValueOrDefault(origin) >= 0f)
                ChangeTrust(ent, origin, -(float) delta.GetTotal() * ent.Comp.TrustPerHeal);
            return;
        }

        var lost = (float) delta.GetTotal() * ent.Comp.TrustPerDamage;
        if (TryComp<LavalandTamedComponent>(ent, out var tamed))
        {
            if (tamed.Tamer != origin)
                return;

            // It does not fight its master, but enough blows and it serves them no more.
            _faction.DeAggroEntity(ent.Owner, origin);
            if (ChangeTrust(ent, origin, -lost) >= ent.Comp.PullTrust || _mobState.IsDead(ent))
                return;

            _popup.PopupEntity(Loc.GetString("lavaland-leporid-left", ("target", ent.Owner)), ent, origin, PopupType.MediumCaution);
            ent.Comp.GrudgeUntil[origin] = _timing.CurTime + ent.Comp.GrudgeTime;
            _taming.Untame((ent, tamed));
            return;
        }

        MakeEnemy(ent, origin, lost);
        ent.Comp.GrudgeUntil[origin] = _timing.CurTime + ent.Comp.GrudgeTime;

        var position = _transform.GetMapCoordinates(ent);
        foreach (var mob in ent.Comp.Pack)
        {
            if (mob == ent.Owner || TerminatingOrDeleted(mob) || _mobState.IsDead(mob) || HasComp<LavalandTamedComponent>(mob) ||
                !TryComp<LavalandLeporidComponent>(mob, out var mate))
            {
                continue;
            }

            MakeEnemy(mate, origin, 0f);
            if (!TryComp<NPCRetaliationComponent>(mob, out var retaliation) ||
                !_transform.GetMapCoordinates(mob).InRange(position, HelpRange))
            {
                continue;
            }

            mate.GrudgeUntil[origin] = _timing.CurTime + mate.GrudgeTime;
            _retaliation.TryRetaliate((mob, retaliation), origin);
        }
    }

    /// <summary>
    /// A leporid never strikes a pup of its kind, wild or tamed, whoever orders it: it lets go of such a target.
    /// </summary>
    private void OnAttackAttempt(Entity<LavalandLeporidComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Target is not { } target || target == ent.Owner ||
            !TryComp<LavalandLeporidComponent>(target, out var other) || !other.Pup)
        {
            return;
        }

        args.Cancel();
        _faction.DeAggroEntity(ent.Owner, target);
        if (TryComp<LavalandTamedComponent>(ent, out var tamed) && tamed.Target == target)
            tamed.Target = null;
    }

    /// <summary>Its new master's enemies are its own now: whom it hated before is forgiven.</summary>
    private void OnTamed(Entity<LavalandLeporidComponent> ent, ref LavalandTamedEvent args)
    {
        foreach (var user in ent.Comp.Trust.Where(pair => pair.Value < 0f).Select(pair => pair.Key).ToList())
            ent.Comp.Trust.Remove(user);

        ent.Comp.GrudgeUntil.Clear();
    }

    private static void MakeEnemy(LavalandLeporidComponent leporid, EntityUid user, float lost)
    {
        if (ChangeTrust(leporid, user, -lost) > EnemyTrust)
            leporid.Trust[user] = EnemyTrust;
    }

    /// <summary>It goes for a creature that someone it is well-disposed to has hurt.</summary>
    private void OnCreatureHurt(Entity<HTNComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.Origin is not { } origin || origin == ent.Owner || !HasComp<ActorComponent>(origin) ||
            HasComp<ActorComponent>(ent) || HasComp<LavalandLeporidComponent>(ent) || !_mobState.IsAlive(ent))
        {
            return;
        }

        var position = Transform(ent).Coordinates;
        var query = EntityQueryEnumerator<LavalandLeporidComponent, NPCRetaliationComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var leporid, out var retaliation, out var xform))
        {
            if (leporid.Pup || leporid.Trust.GetValueOrDefault(origin) < leporid.PullTrust || !_mobState.IsAlive(uid) ||
                !_transform.InRange(xform.Coordinates, position, leporid.HostileRange))
            {
                continue;
            }

            if (TryComp<LavalandTamedComponent>(uid, out var tamed))
            {
                if (tamed.Tamer == origin)
                    _taming.Defend((uid, tamed), ent);
            }
            else if (!WearsHide(origin))
            {
                _retaliation.TryRetaliate((uid, retaliation), ent);
            }
        }
    }

    /// <summary>The hide of its kind on someone's shoulders or in their hands.</summary>
    private bool WearsHide(EntityUid user)
    {
        if (_inventory.TryGetSlotEntity(user, "neck", out var neck) && _tag.HasTag(neck.Value, HideTag))
            return true;

        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (_tag.HasTag(held, HideTag))
                return true;
        }

        return false;
    }

    private void OnInteractUsing(Entity<LavalandLeporidComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent) || GetFoodTrust(ent, args.Used) is not { } gain)
            return;

        args.Handled = true;
        var now = _timing.CurTime;
        var user = args.User;
        var isTamed = TryComp<LavalandTamedComponent>(ent, out var tamed);
        if (isTamed && tamed!.Tamer is { } master && master != user && !TerminatingOrDeleted(master) && !_mobState.IsDead(master))
        {
            Refuse("lavaland-leporid-loyal");
            return;
        }

        if (ent.Comp.Trust.GetValueOrDefault(user) < 0f || !isTamed && WearsHide(user) || ent.Comp.GrudgeUntil.TryGetValue(user, out var until) && now < until)
        {
            Refuse("lavaland-leporid-grudge");
            return;
        }

        var mine = isTamed && tamed!.Tamer == user;
        if (now < ent.Comp.NextFeed || ent.Comp.Trust.GetValueOrDefault(user) >= ent.Comp.MaxTrust)
        {
            Refuse("lavaland-leporid-full");
            return;
        }

        if (TryComp<StackComponent>(args.Used, out var stack))
        {
            if (!_stack.TryUse((args.Used, stack), 1))
                return;
        }
        else
        {
            QueueDel(args.Used);
        }

        ent.Comp.NextFeed = now + ent.Comp.FeedCooldown;
        _audio.PlayPvs(EatSound, ent);
        var trust = ChangeTrust(ent, user, gain);
        if (mine || trust < ent.Comp.MaxTrust)
            _popup.PopupEntity(Loc.GetString("lavaland-leporid-fed", ("target", ent.Owner), ("status", FormattedMessage.RemoveMarkupPermissive(Status(ent.Comp, trust)))), ent, user);
        else
            _popup.PopupEntity(Loc.GetString("lavaland-leporid-ready", ("target", ent.Owner)), ent, user, PopupType.Medium);
        return;

        void Refuse(string message)
        {
            _popup.PopupEntity(Loc.GetString(message, ("target", ent.Owner)), ent, user);
        }
    }

    /// <summary>What it thinks of this food; null - not food for it.</summary>
    private float? GetFoodTrust(LavalandLeporidComponent leporid, EntityUid food)
    {
        if (TryComp<StackComponent>(food, out var stack))
            return leporid.FoodStacks.TryGetValue(stack.StackTypeId, out var perPiece) ? perPiece : null;

        foreach (var (tag, gain) in leporid.FoodTags)
        {
            if (_tag.HasTag(food, tag))
                return gain;
        }

        return null;
    }

    private static float ChangeTrust(LavalandLeporidComponent leporid, EntityUid user, float change)
    {
        var trust = Math.Clamp(leporid.Trust.GetValueOrDefault(user) + change, -leporid.MaxTrust, leporid.MaxTrust);
        leporid.Trust[user] = trust;
        return trust;
    }

    /// <summary>
    /// It lets no one it does not know stroke it. The first one it fully trusts to do so becomes its master: always, not
    /// by the chance an ordinary stroke has.
    /// </summary>
    private void OnInteractHand(Entity<LavalandLeporidComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || _mobState.IsDead(ent))
            return;

        var trust = ent.Comp.Trust.GetValueOrDefault(args.User);
        var wild = !HasComp<LavalandTamedComponent>(ent);
        if (trust > 0f && !(wild && WearsHide(args.User)))
        {
            if (!wild || trust < ent.Comp.MaxTrust)
                return;

            args.Handled = true;
            _taming.Tame(ent, args.User, ent.Comp.TamedFactions);
            _faction.DeAggroEntity(ent.Owner, args.User);
            _popup.PopupEntity(Loc.GetString("lavaland-leporid-tamed", ("target", ent.Owner)), ent, args.User, PopupType.Large);
            return;
        }

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("lavaland-leporid-shy", ("target", ent.Owner)), ent, args.User);
    }

    private void OnPullAttempt(Entity<LavalandLeporidComponent> ent, ref BeingPulledAttemptEvent args)
    {
        if (_mobState.IsDead(ent) || ent.Comp.Trust.GetValueOrDefault(args.Puller) >= ent.Comp.PullTrust)
            return;

        // An admin ghost takes whatever it wants.
        if (TryComp<GhostComponent>(args.Puller, out var ghost) && ghost.CanGhostInteract)
            return;

        args.Cancel();
        var now = _timing.CurTime;
        if (now < ent.Comp.NextPullPopup)
            return;

        ent.Comp.NextPullPopup = now + TimeSpan.FromSeconds(1);
        _popup.PopupEntity(Loc.GetString("lavaland-leporid-no-pull", ("target", ent.Owner)), ent, args.Puller);
    }

    /// <summary>Those who have lost its trust for good or wear the hide of its kind, it goes for as soon as they come near.</summary>
    private void AttackEnemies(Entity<LavalandLeporidComponent> ent, TransformComponent xform)
    {
        if (ent.Comp.Pup || !TryComp<NPCRetaliationComponent>(ent, out var retaliation))
            return;

        foreach (var (user, trust) in ent.Comp.Trust)
        {
            if (trust < 0f && !TerminatingOrDeleted(user) && _mobState.IsAlive(user) &&
                _transform.InRange(xform.Coordinates, Transform(user).Coordinates, ent.Comp.HostileRange))
            {
                _retaliation.TryRetaliate((ent, retaliation), user);
            }
        }

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is { } player && _mobState.IsAlive(player) &&
                _transform.InRange(xform.Coordinates, Transform(player).Coordinates, ent.Comp.HostileRange) && WearsHide(player))
            {
                _retaliation.TryRetaliate((ent, retaliation), player);
            }
        }
    }

    private string Status(LavalandLeporidComponent leporid, float trust)
    {
        var status = trust < 0f ? "hostile"
            : trust == 0f ? "wary"
            : trust < leporid.PullTrust ? "curious"
            : trust < leporid.WarmTrust ? "friendly"
            : "trusting";
        return Loc.GetString($"lavaland-leporid-status-{status}");
    }

    private void OnExamined(Entity<LavalandLeporidComponent> ent, ref ExaminedEvent args)
    {
        if (_mobState.IsDead(ent) || !HasComp<MobStateComponent>(args.Examiner))
            return;

        if (TryComp<LavalandTamedComponent>(ent, out var tamed) && tamed.Tamer != args.Examiner)
        {
            args.PushMarkup(Loc.GetString("lavaland-leporid-examine-loyal"));
            return;
        }

        var trust = tamed == null && WearsHide(args.Examiner) ? EnemyTrust : ent.Comp.Trust.GetValueOrDefault(args.Examiner);
        args.PushMarkup(Status(ent.Comp, trust));
    }

    #endregion

    /// <summary>On the planet it keeps those it trusts warm while they are near, and they can see it does.</summary>
    private void WarmFriends(LavalandLeporidComponent leporid, TransformComponent xform, TimeSpan now)
    {
        if (!HasComp<LavalandMapComponent>(xform.MapUid))
            return;

        foreach (var (friend, trust) in leporid.Trust)
        {
            if (trust < leporid.WarmTrust || TerminatingOrDeleted(friend) || !TryComp<TemperatureComponent>(friend, out var temperature) ||
                !_transform.InRange(xform.Coordinates, Transform(friend).Coordinates, leporid.WarmRange))
            {
                continue;
            }

            _alerts.ShowAlert(friend, leporid.WarmAlert, cooldown: (now, now + UpdateInterval * 2), autoRemove: true, showCooldown: false);
            if (temperature.CurrentTemperature >= leporid.WarmTemperature)
                continue;

            var degrees = Math.Min(leporid.WarmRate * (float) UpdateInterval.TotalSeconds, leporid.WarmTemperature - temperature.CurrentTemperature);
            _temperature.ChangeHeat(friend, degrees * _temperature.GetHeatCapacity(friend, temperature), true, temperature);
        }
    }
}
