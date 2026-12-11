// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Text.Json;
using Content.Server.Administration.Logs;
using Content.Server.CartridgeLoader;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DoAfter;
using Content.Shared.Emag.Systems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoTerminalSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly CartridgeLoaderSystem _loader = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly EmagSystem _emag = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedToolSystem _tool = default!;
    [Dependency] private readonly IResourceManager _resources = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    private static readonly ResPath FileRoot = new("/gizmo/files");

    private readonly Dictionary<EntityUid, List<string>> _errors = new();
    private readonly Dictionary<EntityUid, List<string>> _shell = new();
    private readonly Dictionary<NetUserId, List<GizmoOsFile>> _library = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoTerminalComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<GizmoTerminalComponent, EntInsertedIntoContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<GizmoTerminalComponent, EntRemovedFromContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<GizmoTerminalComponent, InteractUsingEvent>(OnInteractUsing, before: new[] { typeof(ItemSlotsSystem) });
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalPanelDoAfterEvent>(OnPanel);
        SubscribeLocalEvent<GizmoTerminalComponent, GotEmaggedEvent>(OnEmagged);
        SubscribeLocalEvent<GizmoTerminalComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalUploadMessage>(OnUpload);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalWriteDiskMessage>(OnWriteDisk);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalWriteGameMessage>(OnWriteGame);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoOsCommandMessage>(OnOsCommand);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoOsSaveMessage>(OnOsSave);
        SubscribeLocalEvent<GizmoTerminalComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalEjectMessage>(OnEject);
        SubscribeLocalEvent<GizmoTerminalComponent, ComponentShutdown>((uid, _, _) => _errors.Remove(uid));
    }

    public bool Hacked(EntityUid uid) => _emag.CheckFlag(uid, EmagType.Interaction);

    private void OnContainerChanged(EntityUid uid, GizmoTerminalComponent comp, ContainerModifiedMessage args)
    {
        _errors.Remove(uid);
        UpdateUi((uid, comp));
    }

    private void OnInteractUsing(Entity<GizmoTerminalComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_tool.HasQuality(args.Used, ent.Comp.PanelTool))
            return;

        args.Handled = _tool.UseTool(args.Used, args.User, ent, ent.Comp.PanelDelay, ent.Comp.PanelTool, new GizmoTerminalPanelDoAfterEvent());
    }

    private void OnPanel(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalPanelDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        ent.Comp.PanelOpen = !ent.Comp.PanelOpen;
        Dirty(ent);
        _popup.PopupEntity(Loc.GetString(ent.Comp.PanelOpen ? "gizmo-terminal-panel-open" : "gizmo-terminal-panel-closed"), ent, args.User);
        UpdateUi(ent);
    }

    private void OnEmagged(Entity<GizmoTerminalComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction) || Hacked(ent))
            return;

        args.Handled = true;
        _adminLog.Add(LogType.Emag, LogImpact.Extreme,
            $"{ToPrettyString(args.UserUid):user} hacked gizmo terminal {ToPrettyString(ent):terminal}: safety protocols off, dangerous gizmos and viruses unlocked");
    }

    private void OnExamined(Entity<GizmoTerminalComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.PanelOpen)
            args.PushMarkup(Loc.GetString("gizmo-terminal-examine-panel"));
    }

    private Entity<GizmoBoardComponent>? Board(Entity<GizmoTerminalComponent> ent)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is not { } board || !TryComp<GizmoBoardComponent>(board, out var comp))
            return null;
        return (board, comp);
    }

    private List<GizmoTerminalPartInfo> ShownParts(GizmoBoardComponent board, bool hacked)
    {
        var list = PartInfo(board);
        if (!hacked)
            list.RemoveAll(part => part.Harmful);
        return list;
    }

    public List<GizmoTerminalPartInfo> PartInfo(GizmoBoardComponent board)
    {
        var list = new List<GizmoTerminalPartInfo>();
        var copper = new GizmoNetlist(board.Layout, board.Width, board.Height, _proto);
        var live = new GizmoNetlist(board.Layout, board.Width, board.Height, _proto, board.Joints);
        for (var i = 0; i < board.Layout.Parts.Count; i++)
        {
            if (copper.Protos[i] is not { } proto)
                continue;
            list.Add(new GizmoTerminalPartInfo(board.Layout.Parts[i].Name, proto.ID, proto.Role, LinkOf(copper, live, i, proto), proto.Harmful));
        }

        return list;
    }

    public static bool Shorted(GizmoBoardComponent board, IPrototypeManager proto)
    {
        return new GizmoNetlist(board.Layout, board.Width, board.Height, proto, board.Joints).HasShort;
    }

    private static GizmoTerminalLink LinkOf(GizmoNetlist copper, GizmoNetlist live, int index, GizmoPartPrototype proto)
    {
        if (copper.HasShort || live.HasShort)
            return GizmoTerminalLink.Short;

        var signal = proto.Role is not (GizmoPartRole.Battery or GizmoPartRole.Processor) && proto.Pins.Any(p => p.Kind == GizmoPinKind.Signal);
        if (!signal)
        {
            if (!copper.Powered[index])
                return GizmoTerminalLink.Unpowered;
            return live.Powered[index] ? GizmoTerminalLink.Ok : GizmoTerminalLink.Cold;
        }

        if (!ProcessorUp(copper))
            return GizmoTerminalLink.Unpowered;
        if (!copper.LinkedToProcessor(index))
            return GizmoTerminalLink.Missing;
        return live.LinkedToProcessor(index) ? GizmoTerminalLink.Ok : GizmoTerminalLink.Cold;
    }

    private static bool ProcessorUp(GizmoNetlist net)
    {
        for (var i = 0; i < net.Protos.Count; i++)
        {
            if (net.Protos[i]?.Role == GizmoPartRole.Processor && net.Powered[i])
                return true;
        }

        return false;
    }

    public static GizmoProgram Compile(string source, List<GizmoTerminalPartInfo> parts, out List<GizmoScriptError> errors)
    {
        var roles = new Dictionary<string, GizmoPartRole>();
        var harmful = new Dictionary<string, bool>();
        foreach (var part in parts)
        {
            if (!part.Linked || part.Role == GizmoPartRole.Processor)
                continue;
            roles[part.Name] = part.Role;
            harmful[part.Name] = part.Harmful;
        }

        return GizmoParser.Parse(source, roles, harmful, out errors);
    }

    private void OnMapInit(Entity<GizmoTerminalComponent> ent, ref MapInitEvent args)
    {
        EnsureVariant(ent.Comp);
    }

    private void OnUiOpened(Entity<GizmoTerminalComponent> ent, ref BoundUIOpenedEvent args)
    {
        AttachLibrary(ent.Comp, args.Actor);
        UpdateUi(ent);
    }

    private void EnsureVariant(GizmoTerminalComponent comp)
    {
        if (!GizmoOs.LockEnabled)
            comp.OsUnlocked = true;
        if (comp.HackVariant >= 0 && comp.HackVariant < GizmoOs.Variants)
            return;
        comp.HackVariant = _random.Next(GizmoOs.Variants);
    }

    private void AttachLibrary(GizmoTerminalComponent comp, EntityUid actor)
    {
        if (!TryComp<ActorComponent>(actor, out var actorComp))
            return;
        var id = actorComp.PlayerSession.UserId;
        if (!_library.TryGetValue(id, out var files))
        {
            files = ReadFiles(id);
            if (files.Count == 0)
            {
                foreach (var file in comp.Files)
                    files.Add(new GizmoOsFile { Name = file.Name, Source = file.Source, Game = file.Game });
            }

            _library[id] = files;
        }

        comp.Files = files;
    }

    private static ResPath FilePath(NetUserId id)
    {
        return FileRoot / (id + ".json");
    }

    private List<GizmoOsFile> ReadFiles(NetUserId id)
    {
        var files = new List<GizmoOsFile>();
        var path = FilePath(id);
        if (!_resources.UserData.Exists(path))
            return files;

        try
        {
            using var reader = _resources.UserData.OpenText(path);
            var loaded = JsonSerializer.Deserialize<List<GizmoStoredFile>>(reader.ReadToEnd());
            if (loaded == null)
                return files;
            foreach (var file in loaded)
            {
                if (files.Count >= GizmoOs.MaxFiles || !GizmoOs.ValidName(file.Name) || file.Source.Length > GizmoGameCartridgeComponent.MaxSource || !Clean(file.Source))
                    continue;
                files.Add(new GizmoOsFile { Name = file.Name, Source = file.Source, Game = file.Game });
            }
        }
        catch (Exception)
        {
            files.Clear();
        }

        return files;
    }

    private void WriteFiles(NetUserId id)
    {
        if (!_library.TryGetValue(id, out var files))
            return;
        var stored = new List<GizmoStoredFile>();
        foreach (var file in files)
        {
            if (stored.Count >= GizmoOs.MaxFiles)
                break;
            stored.Add(new GizmoStoredFile { Name = file.Name, Source = file.Source, Game = file.Game });
        }

        try
        {
            _resources.UserData.CreateDir(FileRoot);
            using var writer = _resources.UserData.OpenWriteText(FilePath(id));
            writer.Write(JsonSerializer.Serialize(stored));
        }
        catch (Exception)
        {
        }
    }

    private void Persist(EntityUid actor)
    {
        if (!TryComp<ActorComponent>(actor, out var actorComp))
            return;
        WriteFiles(actorComp.PlayerSession.UserId);
    }

    private static bool Clean(string source)
    {
        foreach (var c in source)
        {
            if (c is '\n' or '\r' or '\t')
                continue;
            if (c < ' ')
                return false;
        }

        return true;
    }

    private sealed class GizmoStoredFile
    {
        public string Name { get; set; } = "";
        public string Source { get; set; } = "";
        public bool Game { get; set; }
    }

    private List<string> Shell(EntityUid uid)
    {
        if (!_shell.TryGetValue(uid, out var log))
        {
            log = new List<string>();
            _shell[uid] = log;
        }

        return log;
    }

    private static void Push(List<string> log, string line)
    {
        if (line.Length > GizmoOs.MaxLine)
            line = line[..GizmoOs.MaxLine];
        log.Add(line);
        while (log.Count > GizmoOs.MaxLog)
            log.RemoveAt(0);
    }

    private bool Machine(Entity<GizmoTerminalComponent> ent, string line, List<string> log, EntityUid actor)
    {
        var parts = line.Trim().ToLowerInvariant().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;
        var verb = parts[0];
        var arg = parts.Length > 1 ? parts[1].Trim() : "";
        switch (verb)
        {
            case "pins":
                Pins(ent, log);
                return true;
            case "trace":
                Trace(ent, log);
                return true;
            case "put":
                Put(ent, arg, log);
                return true;
            case "get":
                Get(ent, actor, log);
                return true;
            default:
                return false;
        }
    }

    private void Pins(Entity<GizmoTerminalComponent> ent, List<string> log)
    {
        if (Board(ent) is not { } board)
        {
            Push(log, "No board.");
            return;
        }

        var parts = ShownParts(board.Comp, Hacked(ent));
        if (parts.Count == 0)
        {
            Push(log, "No parts.");
            return;
        }

        foreach (var part in parts)
            Push(log, part.Name + "  " + part.Role.ToString().ToLowerInvariant() + "  " + LinkName(part.Link));
    }

    private void Trace(Entity<GizmoTerminalComponent> ent, List<string> log)
    {
        if (Board(ent) is not { } board)
        {
            Push(log, "No board.");
            return;
        }

        if (board.Comp.Trace.Count == 0)
        {
            Push(log, "No trace.");
            return;
        }

        foreach (var line in board.Comp.Trace)
            Push(log, line);
    }

    private void Put(Entity<GizmoTerminalComponent> ent, string name, List<string> log)
    {
        name = name.Trim().ToLowerInvariant();
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.DiskSlot) is not { } disk || !TryComp<GizmoDiskComponent>(disk, out var diskComp))
        {
            Push(log, "No disk.");
            return;
        }

        var source = GizmoOs.Find(ent.Comp, name);
        GizmoOsFile? file = null;
        foreach (var item in ent.Comp.Files)
        {
            if (item.Name != name)
                continue;
            file = item;
            break;
        }

        if (file == null || source.Length == 0)
        {
            Push(log, "No file " + name + ".");
            return;
        }

        diskComp.ProgramName = name;
        diskComp.ProgramSource = source;
        diskComp.ProgramGame = file.Game;
        Push(log, "Disk holds " + name + (file.Game ? " game." : " board."));
    }

    private void Get(Entity<GizmoTerminalComponent> ent, EntityUid actor, List<string> log)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.DiskSlot) is not { } disk || !TryComp<GizmoDiskComponent>(disk, out var diskComp))
        {
            Push(log, "No disk.");
            return;
        }

        if (diskComp.ProgramName.Length == 0 || diskComp.ProgramSource.Length == 0)
        {
            Push(log, "Disk is empty.");
            return;
        }

        var notes = new List<string>();
        if (GizmoOs.Save(ent.Comp, diskComp.ProgramName, diskComp.ProgramSource, notes, diskComp.ProgramGame))
            Persist(actor);
        foreach (var note in notes)
            Push(log, note);
    }

    private static string LinkName(GizmoTerminalLink link)
    {
        return link switch
        {
            GizmoTerminalLink.Ok => "ok",
            GizmoTerminalLink.Cold => "cold",
            GizmoTerminalLink.Short => "short",
            GizmoTerminalLink.Unpowered => "unpowered",
            _ => "missing",
        };
    }

    private void OnOsCommand(Entity<GizmoTerminalComponent> ent, ref GizmoOsCommandMessage args)
    {
        if (args.Line.Length > GizmoOs.MaxLine)
            return;
        EnsureVariant(ent.Comp);
        AttachLibrary(ent.Comp, args.Actor);
        var log = Shell(ent);
        if (!Machine(ent, args.Line, log, args.Actor))
        {
            foreach (var line in GizmoOs.Command(ent.Comp, log, args.Line))
                Push(log, line);
        }
        if (args.Line.TrimStart().StartsWith("rm"))
            Persist(args.Actor);
        UpdateUi(ent);
    }

    private void OnOsSave(Entity<GizmoTerminalComponent> ent, ref GizmoOsSaveMessage args)
    {
        if (args.Name.Length > GizmoOs.MaxName || args.Source.Length > ent.Comp.MaxSource)
            return;
        EnsureVariant(ent.Comp);
        AttachLibrary(ent.Comp, args.Actor);
        var log = Shell(ent);
        var notes = new List<string>();
        if (GizmoOs.Save(ent.Comp, args.Name, args.Source, notes, args.Game))
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(args.Actor):user} saved gizmo file {args.Name} ({args.Source.Length} chars) on {ToPrettyString(ent):terminal}");
            Persist(args.Actor);
        }

        foreach (var line in notes)
            Push(log, line);
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<GizmoTerminalComponent> ent)
    {
        EnsureVariant(ent.Comp);
        var board = Board(ent);
        var disk = _itemSlots.GetItemOrNull(ent, ent.Comp.DiskSlot);
        var diskKind = disk != null && TryComp<GizmoDiskComponent>(disk, out var diskComp) ? diskComp.Kind : GizmoDiskKind.Empty;
        var game = _itemSlots.GetItemOrNull(ent, ent.Comp.GameSlot);
        var gameSource = "";
        var hasGame = false;
        if (game != null && TryComp<GizmoGameCartridgeComponent>(game, out var gameComp))
        {
            hasGame = true;
            if (gameComp.Source.Length <= ent.Comp.MaxSource)
                gameSource = gameComp.Source;
        }
        var state = new GizmoTerminalBoundUserInterfaceState(
            board != null,
            board?.Comp.Stage ?? GizmoBoardStage.Blank,
            board != null ? ShownParts(board.Value.Comp, Hacked(ent)) : new List<GizmoTerminalPartInfo>(),
            board?.Comp.Source ?? "",
            board?.Comp.Blocks ?? "",
            _errors.GetValueOrDefault(ent) ?? new List<string>(),
            ent.Comp.PanelOpen,
            Hacked(ent),
            disk != null,
            diskKind,
            board != null && Shorted(board.Value.Comp, _proto),
            hasGame,
            gameSource,
            ent.Comp.Booted,
            ent.Comp.OsUnlocked,
            ent.Comp.HackStep,
            ent.Comp.Files.ConvertAll(file => file.Name),
            Shell(ent).ToList(),
            ent.Comp.LoadEpoch,
            ent.Comp.LoadedName,
            GizmoOs.Find(ent.Comp, ent.Comp.LoadedName),
            ent.Comp.LoadedGame);
        _ui.SetUiState(ent.Owner, GizmoTerminalUiKey.Key, state);
    }

    private void OnUpload(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalUploadMessage args)
    {
        if (Board(ent) is not { } board || board.Comp.Stage != GizmoBoardStage.Soldered)
            return;

        if (args.Blocks.Length > ent.Comp.MaxBlocks || args.Source.Length > ent.Comp.MaxSource)
            return;

        var fromBlocks = args.Blocks.Length > 0 && args.Source.Length == 0;
        if (!fromBlocks && !ent.Comp.OsUnlocked)
            return;

        var source = fromBlocks
            ? GizmoBlocks.Generate(GizmoBlocks.Deserialize(args.Blocks))
            : args.Source;

        var parts = PartInfo(board.Comp);
        if (!parts.Exists(p => p.Role == GizmoPartRole.Processor && p.Linked))
        {
            Fail(ent, args.Actor, new List<string> { Loc.GetString("gizmo-terminal-no-processor") });
            return;
        }

        var program = Compile(source, parts, out var errors);
        if (errors.Count > 0)
        {
            Fail(ent, args.Actor, errors.ConvertAll(e => e.ToString()));
            return;
        }

        var hacked = Hacked(ent);
        if (program.Harmful && !hacked)
        {
            Fail(ent, args.Actor, new List<string> { Loc.GetString("gizmo-terminal-safety") });
            return;
        }

        board.Comp.Trace.Clear();
        board.Comp.Source = source;
        board.Comp.Blocks = fromBlocks ? args.Blocks : board.Comp.Blocks;
        board.Comp.Harmful = hacked;
        Dirty(board);
        _errors.Remove(ent);
        _audio.PlayPvs(ent.Comp.UploadSound, ent);
        _popup.PopupEntity(Loc.GetString("gizmo-terminal-uploaded"), ent, args.Actor);
        if (program.Harmful)
        {
            var dangerous = string.Join(", ", parts.FindAll(p => p.Harmful && p.Linked).ConvertAll(p => p.Name));
            _adminLog.Add(LogType.Action, LogImpact.Extreme,
                $"{ToPrettyString(args.Actor):user} flashed a DANGEROUS gizmo program to {ToPrettyString(board):board} on hacked terminal {ToPrettyString(ent):terminal} (dangerous parts: {dangerous}):\n{source}");
        }
        else
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(args.Actor):user} uploaded gizmo program to {ToPrettyString(board):board} (hacked terminal: {hacked}):\n{source}");
        }
        UpdateUi(ent);
    }

    private void Fail(Entity<GizmoTerminalComponent> ent, EntityUid user, List<string> errors)
    {
        _errors[ent] = errors;
        _audio.PlayPvs(ent.Comp.ErrorSound, ent);
        _popup.PopupEntity(Loc.GetString("gizmo-terminal-failed"), ent, user, PopupType.SmallCaution);
        UpdateUi(ent);
    }

    private void OnWriteDisk(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalWriteDiskMessage args)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.DiskSlot) is not { } disk || !TryComp<GizmoDiskComponent>(disk, out var diskComp))
            return;

        if (args.Kind is (GizmoDiskKind.VirusSpider or GizmoDiskKind.VirusGlitch or GizmoDiskKind.VirusAdware) && !Hacked(ent))
            return;

        diskComp.Kind = args.Kind;
        Dirty(disk, diskComp);
        _audio.PlayPvs(ent.Comp.UploadSound, ent);
        var benign = args.Kind is GizmoDiskKind.Antivirus or GizmoDiskKind.AntivirusSpider or GizmoDiskKind.AntivirusGlitch or GizmoDiskKind.AntivirusAdware;
        _adminLog.Add(LogType.Action, benign ? LogImpact.Low : LogImpact.Medium,
            $"{ToPrettyString(args.Actor):user} wrote {args.Kind} to {ToPrettyString(disk):disk}");
        UpdateUi(ent);
    }

    private void OnWriteGame(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalWriteGameMessage args)
    {
        if (!ent.Comp.OsUnlocked)
            return;

        if (_itemSlots.GetItemOrNull(ent, ent.Comp.GameSlot) is not { } cart || !TryComp<GizmoGameCartridgeComponent>(cart, out var game))
            return;

        if (!Accept(args.Source, Math.Min(ent.Comp.MaxSource, GizmoGameCartridgeComponent.MaxSource)))
            return;

        var program = GizmoParser.Parse(args.Source, new Dictionary<string, GizmoPartRole>(), new Dictionary<string, bool>(), out var errors, true, GizmoGamePictures.Collect(_proto));
        if (errors.Count > 0)
        {
            Fail(ent, args.Actor, errors.ConvertAll(error => error.ToString()));
            return;
        }

        if (program.Harmful)
        {
            Fail(ent, args.Actor, new List<string> { Loc.GetString("gizmo-terminal-safety") });
            return;
        }

        game.Source = args.Source;
        if (TryComp<CartridgeComponent>(cart, out var installed) && installed.LoaderUid is { } loader)
            _loader.UpdateCartridgeUiState(loader, new GizmoGameUiState(game.Source));
        _errors.Remove(ent);
        _audio.PlayPvs(ent.Comp.UploadSound, ent);
        _popup.PopupEntity(Loc.GetString("gizmo-game-written"), ent, args.Actor);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} saved a gizmo game ({args.Source.Length} chars) on {ToPrettyString(cart):cartridge}");
        UpdateUi(ent);
    }

    private static bool Accept(string source, int max)
    {
        if (source.Length > max)
            return false;

        foreach (var c in source)
        {
            if (c is '\n' or '\r' or '\t')
                continue;
            if (c < ' ')
                return false;
        }

        return true;
    }

    private void OnEject(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalEjectMessage args)
    {
        var id = args.What switch
        {
            GizmoTerminalEject.Board => ent.Comp.BoardSlot,
            GizmoTerminalEject.Game => ent.Comp.GameSlot,
            _ => ent.Comp.DiskSlot,
        };
        if (_itemSlots.TryGetSlot(ent, id, out var slot))
            _itemSlots.TryEjectToHands(ent, slot, args.Actor);
    }
}