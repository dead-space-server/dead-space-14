// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Temperature.Systems;
using Content.Shared.Chasm;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Temperature.Components;
using Content.Shared.Tiles;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <inheritdoc cref="LavalandLeporidComponent"/>
public sealed partial class LavalandLeporidSystem : EntitySystem
{
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private LavalandTamingSystem _taming = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NPCRetaliationSystem _retaliation = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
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

    private const int TrustBarLength = 20;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandLeporidComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<LavalandLeporidComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<LavalandLeporidComponent, DamageChangedEvent>(OnDamageChanged, after: [typeof(NPCRetaliationSystem)]);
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
                WarmMaster(leporid, xform, tamed);
            }
            else
            {
                FollowLeader((uid, leporid));
            }
        }
    }

    #region Pack

    private void SpawnPack(Entity<LavalandLeporidPackComponent> ent, TransformComponent xform)
    {
        var spots = FreeSpots(xform, ent.Comp.Radius);
        var pack = new List<EntityUid>();
        var adults = _random.Next(ent.Comp.MinAdults, ent.Comp.MaxAdults + 1);
        var pups = _random.Next(ent.Comp.MinPups, ent.Comp.MaxPups + 1);
        for (var i = 0; i < adults + pups; i++)
        {
            var mob = Spawn(i < adults ? ent.Comp.Adult : ent.Comp.Pup, spots.Count > 0 ? _random.PickAndTake(spots) : xform.Coordinates);
            pack.Add(mob);
            if (TryComp<LavalandLeporidComponent>(mob, out var leporid))
                leporid.Pack = pack;
        }

        QueueDel(ent);
    }

    private List<EntityCoordinates> FreeSpots(TransformComponent xform, int radius)
    {
        var spots = new List<EntityCoordinates>();
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return spots;

        var center = _map.LocalToTile(gridUid, grid, xform.Coordinates);
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                var tile = center + new Vector2i(x, y);
                if (_map.TryGetTileRef(gridUid, grid, tile, out var tileRef) && !tileRef.Tile.IsEmpty &&
                    !_turf.IsTileBlocked(tileRef, CollisionGroup.MobMask) && !IsHazard(gridUid, grid, tile))
                {
                    spots.Add(_map.GridTileToLocal(gridUid, grid, tile));
                }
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
        if (!args.DamageIncreased || args.DamageDelta is not { } delta || args.Origin is not { } origin ||
            origin == ent.Owner || !HasComp<MobStateComponent>(origin))
        {
            return;
        }

        var lost = (float) delta.GetTotal() * ent.Comp.TrustPerDamage;
        if (TryComp<LavalandTamedComponent>(ent, out var tamed))
        {
            if (tamed.Tamer != origin)
                return;

            // It does not fight its master, but enough blows and it serves them no more.
            _faction.DeAggroEntity(ent.Owner, origin);
            if (ChangeTrust(ent, origin, -lost) > 0f || _mobState.IsDead(ent))
                return;

            _popup.PopupEntity(Loc.GetString("lavaland-leporid-left", ("target", ent.Owner)), ent, origin, PopupType.MediumCaution);
            ent.Comp.GrudgeUntil[origin] = _timing.CurTime + ent.Comp.GrudgeTime;
            _taming.Untame((ent, tamed));
            return;
        }

        ChangeTrust(ent, origin, -lost);
        ent.Comp.GrudgeUntil[origin] = _timing.CurTime + ent.Comp.GrudgeTime;

        var position = _transform.GetMapCoordinates(ent);
        foreach (var mob in ent.Comp.Pack)
        {
            if (mob == ent.Owner || TerminatingOrDeleted(mob) || _mobState.IsDead(mob) || HasComp<LavalandTamedComponent>(mob) ||
                !TryComp<LavalandLeporidComponent>(mob, out var mate) || !TryComp<NPCRetaliationComponent>(mob, out var retaliation) ||
                !_transform.GetMapCoordinates(mob).InRange(position, HelpRange))
            {
                continue;
            }

            mate.GrudgeUntil[origin] = _timing.CurTime + mate.GrudgeTime;
            _retaliation.TryRetaliate((mob, retaliation), origin);
        }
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

        if (ent.Comp.GrudgeUntil.TryGetValue(user, out var until) && now < until)
        {
            Refuse("lavaland-leporid-grudge");
            return;
        }

        var mine = isTamed && tamed!.Tamer == user;
        if (now < ent.Comp.NextFeed || mine && ent.Comp.Trust.GetValueOrDefault(user) >= ent.Comp.MaxTrust)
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
        {
            _popup.PopupEntity(Loc.GetString("lavaland-leporid-fed", ("target", ent.Owner), ("trust", Percent(ent.Comp, trust))), ent, user);
            return;
        }

        _taming.Tame(ent, user, ent.Comp.TamedFactions);
        _faction.DeAggroEntity(ent.Owner, user);
        _popup.PopupEntity(Loc.GetString("lavaland-leporid-tamed", ("target", ent.Owner)), ent, user, PopupType.Large);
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
        var trust = Math.Clamp(leporid.Trust.GetValueOrDefault(user) + change, 0f, leporid.MaxTrust);
        if (trust > 0f)
            leporid.Trust[user] = trust;
        else
            leporid.Trust.Remove(user);

        return trust;
    }

    private static int Percent(LavalandLeporidComponent leporid, float trust)
    {
        return (int) MathF.Round(trust / leporid.MaxTrust * 100f);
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

        var percent = Percent(ent.Comp, ent.Comp.Trust.GetValueOrDefault(args.Examiner));
        var filled = percent * TrustBarLength / 100;
        args.PushMarkup(Loc.GetString("lavaland-leporid-examine-trust",
            ("filled", new string('|', filled)),
            ("empty", new string('|', TrustBarLength - filled)),
            ("trust", percent)));
    }

    #endregion

    /// <summary>Near its master on the planet, it keeps them warm.</summary>
    private void WarmMaster(LavalandLeporidComponent leporid, TransformComponent xform, LavalandTamedComponent tamed)
    {
        if (tamed.Tamer is not { } master || TerminatingOrDeleted(master) || !HasComp<LavalandMapComponent>(xform.MapUid) ||
            !TryComp<TemperatureComponent>(master, out var temperature) ||
            temperature.CurrentTemperature >= leporid.WarmTemperature ||
            !_transform.InRange(xform.Coordinates, Transform(master).Coordinates, leporid.WarmRange))
        {
            return;
        }

        var degrees = Math.Min(leporid.WarmRate * (float) UpdateInterval.TotalSeconds, leporid.WarmTemperature - temperature.CurrentTemperature);
        _temperature.ChangeHeat(master, degrees * _temperature.GetHeatCapacity(master, temperature), true, temperature);
    }
}
