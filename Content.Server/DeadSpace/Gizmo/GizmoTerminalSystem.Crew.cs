// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Text.Json;
using Content.Server.CrewManifest;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared.CartridgeLoader;
using Content.Shared.Clothing.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.RoundEnd;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Inventory;
using Content.Shared.StationRecords;
using Robust.Shared.Enums;
using Robust.Shared.ContentPack;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTerminalSystem
{
    [Dependency] private CrewManifestSystem _crewManifest = default!;
    [Dependency] private StationSystem _crewStations = default!;
    [Dependency] private StationRecordsSystem _crewRecords = default!;
    [Dependency] private InventorySystem _crewInventory = default!;

    private readonly Dictionary<NetUserId, List<string>> _wardrobes = new();
    private readonly Dictionary<string, string> _outfits = new();
    private readonly Dictionary<NetUserId, (EntityUid Station, int Ticket, TimeSpan Until, HashSet<uint> Allowed)> _castMenus = new();
    private readonly Dictionary<NetUserId, TimeSpan> _castRate = new();
    private readonly Dictionary<NetUserId, TimeSpan> _portraitRate = new();
    private readonly Dictionary<NetUserId, List<string>> _projectPortraits = new();
    private readonly Dictionary<string, RoundEndDollData> _castCache = new();
    private int _castTicket;

    private void InitializeCrew()
    {
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoCrewRequest>(OnCast);
        SubscribeNetworkEvent<GizmoPortraitRequest>(OnPortrait);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _castMenus.Clear();
            _castRate.Clear();
            _portraitRate.Clear();
            _projectPortraits.Clear();
            _castCache.Clear();
            _wardrobes.Clear();
            _outfits.Clear();
        });
    }

    internal sealed class Costume
    {
        public string Species { get; set; } = "";
        public Sex Sex { get; set; }
        public string Skin { get; set; } = "";
        public string Eyes { get; set; } = "";
        public string Gradient { get; set; } = "";
        public Dictionary<MarkingCategories, string[]> Marks { get; set; } = new();
        public Dictionary<string, string> Clothes { get; set; } = new();

        public RoundEndDollData ToDoll()
        {
            var appearance = new RoundEndHumanoidAppearance
            {
                Species = Species,
                Sex = Sex,
                Gender = Sex == Sex.Female ? Gender.Female : Gender.Male,
                SkinColor = Color.FromHex(Skin),
                EyeColor = Color.FromHex(Eyes),
                HairGradientEnabled = Gradient != "",
                HairGradientColor = Gradient == "" ? Color.White : Color.FromHex(Gradient),
            };
            foreach (var (category, markings) in Marks)
            {
                var list = new List<Marking>();
                foreach (var value in markings)
                {
                    if (value.EndsWith('@'))
                        list.Add(new Marking(value[..^1], 0));
                    else if (Marking.ParseFromDbString(value) is { } mark)
                        list.Add(mark);
                }
                appearance.Markings.Markings[category] = list;
            }
            return new RoundEndDollData
            {
                Humanoid = appearance,
                Equipment = Clothes.Select(p => new RoundEndDollEquipment { Slot = p.Key, Prototype = p.Value }).ToArray(),
            };
        }
    }

    internal Costume? TakeCostume(EntityUid character)
    {
        if (!TryComp<HumanoidAppearanceComponent>(character, out var human) ||
            !TryComp<InventoryComponent>(character, out var inventory))
            return null;
        var result = new Costume
        {
            Species = human.Species.Id,
            Sex = human.Sex,
            Skin = human.SkinColor.ToHex(),
            Eyes = human.EyeColor.ToHex(),
            Gradient = human.HairGradientEnabled ? human.HairGradientColor.ToHex() : "",
        };
        var remaining = 32;
        foreach (var (category, set) in human.MarkingSet.Markings)
        {
            var marks = set.Where(mark => mark.Visible && mark.MarkingColors.Count <= 12)
                .Take(remaining).Select(mark => mark.ToString()).ToArray();
            remaining -= marks.Length;
            if (marks.Length > 0)
                result.Marks.Add(category, marks);
        }
        var slots = _crewInventory.GetSlotEnumerator((character, inventory));
        while (slots.NextItem(out var item, out var slot))
        {
            if (slot.Name is not ("jumpsuit" or "outerClothing" or "shoes" or "head" or "mask" or "eyes" or "gloves" or "neck" or "back" or "belt"))
                continue;
            var id = TryComp<ChameleonClothingComponent>(item, out var mimic)
                ? mimic.Default?.Id : MetaData(item).EntityPrototype?.ID;
            if (id != null && HasComp<ClothingComponent>(item))
                result.Clothes[slot.Name] = id;
        }
        return result;
    }

    private void OnCast(Entity<GizmoTerminalComponent> ent, ref GizmoCrewRequest args)
    {
        var user = args.Actor;
        if (ent.Comp.Operator != user || !_ui.IsUiOpen(ent.Owner, GizmoTerminalUiKey.Key, user) ||
            !TryComp<ActorComponent>(user, out var actor))
            return;
        var id = actor.PlayerSession.UserId;
        var now = _timing.CurTime;
        void Reply(GizmoCrewMenu message) => _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, message, user);
        void Fail(string key) => Reply(new GizmoCrewMenu(0, [], [], error: key));
        if (now < _castRate.GetValueOrDefault(id))
        {
            Fail("busy");
            return;
        }
        _castRate[id] = now + TimeSpan.FromSeconds(0.5);
        var station = _crewStations.GetOwningStation(ent.Owner);
        try
        {
            if (!_wardrobes.TryGetValue(id, out var saved))
                _wardrobes[id] = saved = [];
            if (args.Record is not { } record)
            {
                var entries = station == null ? [] : _crewRecords.GetRecordsOfType<GeneralStationRecord>(station.Value)
                    .Take(512).Select(p => new GizmoCrewChoice(p.Item1, ShortTitle(p.Item2.Name), ShortTitle(p.Item2.JobTitle)))
                    .OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
                _castMenus[id] = (station ?? EntityUid.Invalid, ++_castTicket, now + TimeSpan.FromMinutes(3),
                    entries.Select(p => p.Record).ToHashSet());
                Reply(new GizmoCrewMenu(_castTicket, entries, saved.ToArray()));
                return;
            }
            if (!_castMenus.TryGetValue(id, out var menu) || menu.Ticket != args.Ticket || menu.Until < now ||
                !menu.Allowed.Contains(record) || station == null || station != menu.Station || !_crewRecords.TryGetRecord<GeneralStationRecord>(
                    new StationRecordKey(record, menu.Station), out var entry) ||
                !_crewManifest.TryGetRecordCharacter(new StationRecordKey(record, menu.Station), out var character) ||
                !string.Equals(MetaData(character).EntityName, entry.Name, StringComparison.Ordinal) || TakeCostume(character) is not { } outfit)
            {
                Fail("absent");
                return;
            }
            if (saved.Count >= 32)
            {
                Fail("full");
                return;
            }
            var json = JsonSerializer.Serialize(outfit);
            if (json.Length > 16384)
            {
                Fail("storage");
                return;
            }
            var key = "cast_" + Guid.NewGuid().ToString("N")[..24];
            Remember(key, json, outfit);
            saved.Add(key + " " + ShortTitle(entry.Name) + " / " + ShortTitle(entry.JobTitle));
            Reply(new GizmoCrewMenu(menu.Ticket, [], [saved[^1]], key));
        }
        catch (Exception e)
        {
            Log.Warning($"Cannot store gizmo costume: {e.Message}");
            Fail("storage");
        }
    }

    private static string ShortTitle(string value) => value.Length > 48 ? value[..48] : value;

    private void OnPortrait(GizmoPortraitRequest msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        var now = _timing.CurTime;
        if (msg.Key == null || !GizmoSpriteCatalog.Portrait(msg.Key) || now < _portraitRate.GetValueOrDefault(session.UserId))
            return;
        _portraitRate[session.UserId] = now + TimeSpan.FromSeconds(0.18);
        var doll = session.AttachedEntity is { } viewer && CanViewPortrait(viewer, session.UserId, msg.Key)
            ? _castCache.GetValueOrDefault(msg.Key) : null;
        RaiseNetworkEvent(new GizmoPortraitReply(msg.Key, doll), session);
    }

    private bool OwnsPortrait(NetUserId user, string key) =>
        _wardrobes.TryGetValue(user, out var own) && own.Any(entry => entry.StartsWith(key + " ", StringComparison.Ordinal)) ||
        _projectPortraits.TryGetValue(user, out var loaded) && loaded.Contains(key);

    internal bool CanViewPortrait(EntityUid viewer, NetUserId user, string key)
    {
        if (TerminatingOrDeleted(viewer) || !GizmoSpriteCatalog.Portrait(key) || !_castCache.ContainsKey(key))
            return false;
        if (OwnsPortrait(user, key))
            return true;
        foreach (var (uid, ui) in _ui.GetActorUis(viewer))
        {
            if (TerminatingOrDeleted(uid))
                continue;
            EntityUid? cartridge = null;
            if (ui is GizmoTerminalUiKey.Key && TryComp<GizmoTerminalComponent>(uid, out var terminal) && terminal.Operator == viewer)
                cartridge = _itemSlots.GetItemOrNull(uid, terminal.GameSlot);
            else if (TryComp<CartridgeLoaderComponent>(uid, out var loader) && ui.Equals(loader.UiKey))
                cartridge = loader.ActiveProgram;
            if (TryComp<GizmoGameCartridgeComponent>(cartridge, out var game) && game.Portraits.Contains(key))
                return true;
        }
        return EntityManager.System<GizmoRuntimeSystem>().CanSeeGamePortrait(viewer, key);
    }

    private void Remember(string key, string json, Costume outfit)
    {
        if (_outfits.Count >= 2048 && !_outfits.ContainsKey(key))
        {
            var oldest = _outfits.Keys.First();
            _outfits.Remove(oldest);
            _castCache.Remove(oldest);
        }
        _outfits[key] = json;
        _castCache[key] = outfit.ToDoll();
    }

    internal Dictionary<string, string> Costumes(NetUserId user, string text, GizmoGameCartridgeComponent? cartridge = null)
    {
        var result = new Dictionary<string, string>();
        for (var start = 0; start + 29 <= text.Length && result.Count < 32;)
        {
            var i = text.IndexOf("cast_", start, StringComparison.Ordinal);
            if (i < 0 || i + 29 > text.Length)
                break;
            var key = text.Substring(i, 29);
            if (_outfits.TryGetValue(key, out var json) &&
                (OwnsPortrait(user, key) || cartridge?.Portraits.Contains(key) == true))
                result[key] = json;
            start = i + 5;
        }
        return result;
    }

    internal void RestoreCostumes(NetUserId user, string source, Dictionary<string, string> outfits)
    {
        foreach (var (key, json) in outfits.Take(32))
        {
            if (!GizmoSpriteCatalog.Portrait(key) || !source.Contains(key, StringComparison.Ordinal) ||
                json.Length > 16384 || JsonSerializer.Deserialize<Costume>(json) is not { } outfit)
                continue;
            Remember(key, json, outfit);
            if (!_projectPortraits.TryGetValue(user, out var loaded))
                _projectPortraits[user] = loaded = [];
            loaded.Remove(key);
            if (loaded.Count >= 128)
                loaded.RemoveAt(0);
            loaded.Add(key);
        }
    }
}
