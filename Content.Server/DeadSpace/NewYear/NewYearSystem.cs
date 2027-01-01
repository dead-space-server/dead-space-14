// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.AlertLevel;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.GameTicking;
using Content.Server.Inventory;
using Content.Server.Screens.Components;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.NewYear;
using Content.Shared.Doors.Components;
using Content.Shared.GameTicking;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Station.Components;
using Content.Shared.Tag;
using Content.Shared.TextScreen;
using Robust.Shared.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.NewYear;

internal sealed class NewYearChimes
{
    internal static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private TimeSpan _next = Hour;
    private int _strikes;
    internal bool Finished { get; private set; }

    internal bool TryRing(TimeSpan elapsed, bool green, out bool first)
    {
        first = false;
        if (Finished || elapsed < Hour)
            return false;

        if (!green || (_strikes == 0 && elapsed >= Hour + TimeSpan.FromSeconds(1)))
        {
            Finished = true;
            return false;
        }

        if (elapsed < _next)
            return false;

        first = _strikes == 0;
        _strikes++;
        Finished = _strikes == 12;
        _next = elapsed + TimeSpan.FromSeconds(1.6);
        return true;
    }
}

public sealed partial class NewYearSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> WindowTag = "Window";

    [Dependency] private ServerInventorySystem _inventory = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IChatManager _messages = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private StationSystem _stations = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IRobustRandom _random = default!;

    private readonly List<EntityCoordinates> _windows = new();
    private TimeSpan _next;
    private NewYearChimes _chimes = new();
    private int _lastSecond = int.MaxValue;
    private bool _decorated;
    private DateTimeOffset _previous = DateTimeOffset.UtcNow;

    public override void Initialize()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _windows.Clear();
            _decorated = false;
            _chimes = new NewYearChimes();
            _lastSecond = int.MaxValue;
            _next = TimeSpan.Zero;
        });
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _next)
            return;

        _next = _timing.CurTime + TimeSpan.FromSeconds(0.25);
        var now = DateTimeOffset.UtcNow;
        var crossed = _previous < NewYearSeason.Midnight && now >= NewYearSeason.Midnight;
        _previous = now;
        var enabled = NewYearSeason.Enabled(_cfg);
        if (_cfg.GetCVar(NewYearDisplay.Active) != enabled)
            _cfg.SetCVar(NewYearDisplay.Active, enabled);

        if (!enabled)
            return;

        var inRound = _ticker.RunLevel == GameRunLevel.InRound;
        if (inRound && !_decorated)
        {
            _decorated = true;
            Decorate();
        }

        if (crossed)
            _messages.DispatchServerAnnouncement(Loc.GetString("new-year-greeting"));

        if (!inRound || _chimes.Finished)
            return;

        var elapsed = _ticker.RoundDuration();
        var left = (int) Math.Ceiling((NewYearChimes.Hour - elapsed).TotalSeconds);
        if (left > 60)
            return;

        var green = IsGreen();
        if (green && left > 0 && left != _lastSecond)
        {
            if (left == 60)
                _messages.DispatchServerAnnouncement(Loc.GetString("new-year-minute"));
            else if (left <= 5)
                _messages.DispatchServerAnnouncement(Loc.GetString("new-year-countdown", ("seconds", left)));
        }

        _lastSecond = left;
        if (!_chimes.TryRing(elapsed, green, out var first))
            return;

        if (first)
            Celebrate(crossed);

        _audio.PlayGlobal(new SoundPathSpecifier("/Audio/Effects/church_bell1.ogg"),
            Filter.Broadcast(), true, AudioParams.Default.WithVolume(-10f));
        Fireworks();
    }

    private bool IsGreen()
    {
        var found = false;
        var stations = EntityQueryEnumerator<StationEventEligibleComponent, StationDataComponent>();
        while (stations.MoveNext(out var uid, out _, out _))
        {
            if (!TryComp<AlertLevelComponent>(uid, out var alert) || alert.CurrentLevel != "green")
                return false;

            found = true;
        }

        return found;
    }

    private void Celebrate(bool alreadyGreeted)
    {
        if (!alreadyGreeted)
            _chat.DispatchGlobalAnnouncement(Loc.GetString("new-year-greeting"), playSound: false);

        var trees = EntityQueryEnumerator<NewYearTreeComponent, TransformComponent>();
        while (trees.MoveNext(out _, out _, out var transform))
            SpawnAttachedTo("NewYearConfetti", transform.Coordinates);

        var stations = EntityQueryEnumerator<StationEventEligibleComponent, StationDataComponent, AlertLevelComponent>();
        while (stations.MoveNext(out _, out _, out var data, out var alert))
        {
            if (alert.CurrentLevel == "green")
                RaiseNetworkEvent(new NewYearLightsEvent(), _stations.GetInStation(data));
        }
    }

    private void Fireworks()
    {
        if (_windows.Count == 0)
            return;

        var start = _random.Next(_windows.Count);
        for (var i = 0; i < Math.Min(12, _windows.Count); i++)
        {
            var coords = _windows[(start + i) % _windows.Count];
            if (coords.IsValid(EntityManager))
                SpawnAttachedTo("NewYearBurst", coords);
        }
    }

    private void Decorate()
    {
        var stations = EntityQueryEnumerator<StationEventEligibleComponent, StationDataComponent>();
        while (stations.MoveNext(out var station, out _, out var data))
        {
            if (_stations.GetLargestGrid((station, data)) is not { } gridId ||
                !TryComp<MapGridComponent>(gridId, out var grid))
                continue;

            if (TryComp<NewYearBarComponent>(station, out var bar))
                DecorateBar(gridId, grid, bar.Tree, bar.Crate);

            DecorateGrid(gridId, grid);
        }
    }

    public void DecorateBar(EntityUid gridId, MapGridComponent grid, Vector2i tree, Vector2i crate)
    {
        var trees = EntityQueryEnumerator<NewYearTreeComponent, TransformComponent>();
        var hasTree = false;
        while (trees.MoveNext(out _, out _, out var transform))
        {
            if (transform.GridUid != gridId)
                continue;

            hasTree = true;
            break;
        }

        if (!hasTree && FindPlace(tree, crate) is { } treePosition)
            SpawnAttachedTo("NewYearTree", treePosition);

        if (FindPlace(crate, tree) is { } cratePosition)
            SpawnAttachedTo("NewYearFeastCrate", cratePosition);

        EntityCoordinates? FindPlace(Vector2i preferred, Vector2i reserved)
        {
            if (Free(preferred, out var coords))
                return coords;

            foreach (var direction in Directions)
            {
                var alternative = preferred + direction;
                if (alternative != reserved && Free(alternative, out coords))
                    return coords;
            }

            return null;
        }

        bool Free(Vector2i position, out EntityCoordinates coords)
        {
            coords = default;
            if (!_map.TryGetTileRef(gridId, grid, position, out var tile) ||
                tile.Tile.IsEmpty || _turf.IsSpace(tile) || _turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                return false;

            foreach (var uid in _map.GetAnchoredEntities(gridId, grid, position))
            {
                if (HasComp<DoorComponent>(uid) || HasComp<StrapComponent>(uid) || HasComp<NewYearTreeComponent>(uid))
                    return false;
            }

            coords = _map.ToCenterCoordinates(tile, grid);
            return true;
        }
    }

    public void DecorateGrid(EntityUid gridId, MapGridComponent grid)
    {
        var screens = EntityQueryEnumerator<ScreenComponent, TransformComponent>();
        while (screens.MoveNext(out var screen, out _, out var transform))
        {
            if (transform.GridUid != gridId || !HasComp<AppearanceComponent>(screen) ||
                _appearance.TryGetData(screen, TextScreenVisuals.TargetTime, out TimeSpan until) && until > _timing.CurTime)
                continue;

            var text = Loc.GetString("new-year-display");
            _appearance.SetData(screen, TextScreenVisuals.DefaultText, text);
            _appearance.SetData(screen, TextScreenVisuals.ScreenText, text);
            _appearance.SetData(screen, TextScreenVisuals.ScreenTextTime, _timing.CurTime);
        }

        var decorations = new List<(string Prototype, EntityCoordinates Coordinates)>();
        var dogs = new List<EntityUid>();
        var doors = 0;
        var entities = EntityQueryEnumerator<TransformComponent, MetaDataComponent>();
        while (entities.MoveNext(out var uid, out var xform, out var meta))
        {
            if (xform.ParentUid != gridId || meta.EntityPrototype?.ID is not { } id)
                continue;

            if (id is "MobCorgiIan" or "MobCorgiLisa" or "MobCorgiIanOld")
            {
                dogs.Add(uid);
                continue;
            }

            if (id is "MobCorgiIanPup" or "MobCatRuntime" or "MobCatException"
                or "MobCleanBot" or "MobMedibot" or "MobHugBot" or "MobFireBot")
            {
                var hat = id switch
                {
                    "MobCorgiIanPup" => "NewYearPuppyHat",
                    "MobCatRuntime" or "MobCatException" => "NewYearCatHat",
                    _ => "NewYearHat"
                };
                decorations.Add((hat, new EntityCoordinates(uid, Vector2.Zero)));
                continue;
            }

            if (id is "AirlockBarLocked" or "AirlockBarGlassLocked" or "AirlockBarKitchenLocked" or "AirlockBarKitchenGlassLocked")
            {
                decorations.Add(("NewYearMistletoe", new EntityCoordinates(uid, Vector2.Zero)));
                continue;
            }

            if (HasComp<AirlockComponent>(uid) && doors < 60 && _random.Prob(0.18f))
            {
                decorations.Add(("NewYearGarland", new EntityCoordinates(uid, Vector2.Zero)));
                doors++;
            }

            if (_windows.Count >= 96 || !_tags.HasTag(uid, WindowTag) ||
                !_map.TryGetTileRef(gridId, grid, xform.Coordinates, out var window))
                continue;

            foreach (var direction in Directions)
            {
                var outside = window.GridIndices + direction;
                if (_map.TryGetTileRef(gridId, grid, outside, out var tile) && !tile.Tile.IsEmpty)
                    continue;

                var position = xform.LocalPosition + (Vector2) direction;
                if (_windows.Any(other => other.EntityId == gridId && Vector2.DistanceSquared(other.Position, position) < 9))
                    break;

                var coords = new EntityCoordinates(gridId, position);
                _windows.Add(coords);
                decorations.Add(("NewYearFlakes", coords));
                break;
            }
        }

        foreach (var dog in dogs)
        {
            if (_inventory.TryGetSlotEntity(dog, "head", out _))
                continue;

            var hat = SpawnAttachedTo("ClothingHeadHatNewYearFrost", Transform(dog).Coordinates);
            if (!_inventory.TryEquip(dog, hat, "head", silent: true))
                QueueDel(hat);
        }

        foreach (var (prototype, coordinates) in decorations)
            SpawnAttachedTo(prototype, coordinates);
    }

    private static readonly Vector2i[] Directions = { new(0, 1), new(1, 0), new(0, -1), new(-1, 0) };
}
