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
using Robust.Shared.Timing;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTerminalSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private CartridgeLoaderSystem _loader = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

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
        SubscribeLocalEvent<GizmoTerminalComponent, BoundUIClosedEvent>(OnUiClosed);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoExamineMemory>(OnExamineMemory);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoDisassemblyChoice>(OnChoice);
        SubscribeLocalEvent<GizmoTerminalComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalViewMessage>(OnView);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalUploadMessage>(OnUpload);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalWriteDiskMessage>(OnWriteDisk);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalWriteGameMessage>(OnWriteGame);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoOsCommandMessage>(OnOsCommand);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoOsSaveMessage>(OnOsSave);
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoTerminalEjectMessage>(OnEject);
        SubscribeLocalEvent<GizmoTerminalComponent, ComponentShutdown>((uid, comp, _) =>
        {
            StopFeed(uid, false);
            _errors.Remove(uid);
            _shell.Remove(uid);
            _traces.Remove(uid);
        });
    }

    public bool Hacked(EntityUid uid) => Comp<GizmoTerminalComponent>(uid).CombatUnlocked;

    private void OnUiClosed(Entity<GizmoTerminalComponent> ent, ref BoundUIClosedEvent args)
    {
        if (_traces.TryGetValue(ent, out var sessions) && sessions.Remove(args.Actor) && sessions.Count == 0)
            _traces.Remove(ent);

        if (TerminatingOrDeleted(ent.Owner))
            return;

        if (ent.Comp.Operator == args.Actor)
        {
            StopFeed(ent, false);
            ent.Comp.Operator = _ui.GetActors(ent.Owner, GizmoTerminalUiKey.Key).Cast<EntityUid?>().FirstOrDefault();
            ent.Comp.LoadedName = "";
            ent.Comp.View = null;
            ent.Comp.Files = new();
            if (ent.Comp.Operator is { } next)
                AttachLibrary(ent.Comp, next);
        }

        if (!Sharing(ent.Owner))
            ent.Comp.View = null;
        ent.Comp.NextView = TimeSpan.Zero;
        UpdateUi(ent);
    }

    private bool Sharing(EntityUid terminal) => _ui.GetActors(terminal, GizmoTerminalUiKey.Key).Skip(1).Any();

    private void OnView(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalViewMessage args)
    {
        if (ent.Comp.Operator != args.Actor || _timing.CurTime < ent.Comp.NextView || !Sharing(ent.Owner))
            return;

        var view = args.View;
        if (view == null || view.Page is < 0 or > 5 || view.Row is < 0 or >= 500 || view.Column is < 0 or > 200 ||
            view.Prompt is not { Length: <= 256 } || view.File is not { Length: <= 64 } ||
            view.Text == null || view.Text.Length > (view.Page is 0 or 2 ? ent.Comp.MaxBlocks : ent.Comp.MaxSource) ||
            !Clean(view.Text) || !Clean(view.Prompt) || !Clean(view.File) ||
            view.Page == 1 && !ent.Comp.CombatUnlocked && GizmoSafety.Restricted(view.Text))
            return;

        ent.Comp.NextView = _timing.CurTime + TimeSpan.FromMilliseconds(60);
        ent.Comp.View = view;
        foreach (var actor in _ui.GetActors(ent.Owner, GizmoTerminalUiKey.Key))
        {
            if (actor != args.Actor && HasComp<ActorComponent>(actor))
                _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, new GizmoTerminalViewMessage(view), actor);
        }
    }

    private readonly Dictionary<EntityUid, Dictionary<EntityUid, GizmoTraceSession>> _traces = new();
    private int _challengeId;

    private void Challenge(Entity<GizmoTerminalComponent> ent, EntityUid actor, int stage, bool retry)
    {
        var session = GizmoTraceSession.Create(++_challengeId, stage, retry, _timing.CurTime, _random);
        if (!_traces.TryGetValue(ent, out var sessions))
            _traces[ent] = sessions = new();

        sessions[actor] = session;
        _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, session.Puzzle, actor);
    }

    private GizmoTraceSession? GetTraceSession(EntityUid terminal, EntityUid actor) =>
        _traces.GetValueOrDefault(terminal)?.GetValueOrDefault(actor);

    private void OnExamineMemory(Entity<GizmoTerminalComponent> ent, ref GizmoExamineMemory args)
    {
        if (ent.Comp.Operator != args.Actor)
            return;

        if (!ent.Comp.CombatUnlocked && GetTraceSession(ent, args.Actor)?.Examine(args.Id) is { } dump)
            _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, dump, args.Actor);
    }

    private void OnChoice(Entity<GizmoTerminalComponent> ent, ref GizmoDisassemblyChoice args)
    {
        if (ent.Comp.Operator != args.Actor)
            return;

        var actor = args.Actor;
        if (ent.Comp.CombatUnlocked || GetTraceSession(ent, actor) is not { } session || !session.Accept(args))
            return;

        var register = args.Register;
        var delay = session.ReadyAt - _timing.CurTime;
        if (delay > TimeSpan.Zero)
            Timer.Spawn(delay, () => ResolveChoice(ent, actor, session, register));
        else
            ResolveChoice(ent, actor, session, register);
    }

    private void ResolveChoice(Entity<GizmoTerminalComponent> ent, EntityUid actor,
        GizmoTraceSession session, int register)
    {
        if (TerminatingOrDeleted(ent) || TerminatingOrDeleted(actor) || ent.Comp.CombatUnlocked ||
            GetTraceSession(ent, actor) != session)
            return;

        var puzzle = session.Puzzle;
        if (register != session.Result)
        {
            Challenge(ent, actor, 0, true);
            return;
        }

        if (puzzle.Stage + 1 < GizmoDisassembly.Total)
        {
            Challenge(ent, actor, puzzle.Stage + 1, false);
            return;
        }

        _traces.Remove(ent);
        ent.Comp.CombatUnlocked = true;
        ent.Comp.LastUnlockedBy = TryComp<ActorComponent>(actor, out var player) ? player.PlayerSession.UserId : null;
        Push(Shell(ent), "GZ-4 / trace complete. Safety interlock disabled.");
        _adminLog.Add(LogType.Action, LogImpact.Extreme,
            $"{ToPrettyString(actor):user} disabled safety protocols on {ToPrettyString(ent):terminal} via GZ-4");
        UpdateUi(ent);
    }

    private void OnContainerChanged(EntityUid uid, GizmoTerminalComponent comp, ContainerModifiedMessage args)
    {
        if (args.Container.ID == comp.BoardSlot && args is EntRemovedFromContainerMessage)
        {
            comp.BoardEpoch++;
            comp.View = null;
            comp.LoadedName = "";
        }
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

    private void OnExamined(Entity<GizmoTerminalComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.PanelOpen)
            args.PushMarkup(Loc.GetString("gizmo-terminal-examine-panel"));
        if (ent.Comp.PanelOpen && ent.Comp.CombatUnlocked)
            args.PushMarkup(Loc.GetString("gizmo-terminal-restore"));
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

        if (!copper.Powered[index] || !ProcessorUp(copper))
            return GizmoTerminalLink.Unpowered;
        if (!live.Powered[index])
            return GizmoTerminalLink.Cold;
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

    private void OnUiOpened(Entity<GizmoTerminalComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (ent.Comp.Operator == null)
        {
            ent.Comp.Operator = args.Actor;
            AttachLibrary(ent.Comp, args.Actor);
        }
        UpdateUi(ent);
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
            const int limit = GizmoOs.MaxFiles * (6 * GizmoLayout.Limit + 512);
            var loaded = GizmoJson.Read<List<GizmoStoredFile>>(reader, limit);
            if (loaded == null)
                return files;
            foreach (var file in loaded)
            {
                if (files.Count >= GizmoOs.MaxFiles || !GizmoOs.ValidName(file.Name) || file.Source.Length > GizmoOs.FileLimit(file.Source) || !Clean(file.Source))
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

    private bool WriteFiles(NetUserId id)
    {
        if (!_library.TryGetValue(id, out var files))
            return false;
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
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Failed to persist gizmo files: {e}");
            return false;
        }
    }

    private bool Persist(EntityUid actor)
    {
        return !TryComp<ActorComponent>(actor, out var actorComp) || WriteFiles(actorComp.PlayerSession.UserId);
    }

    private bool SaveFile(GizmoTerminalComponent terminal, EntityUid actor, string name, string source, bool game, List<string> notes)
    {
        if (!GizmoOs.Save(terminal, name, source, notes, game))
            return false;
        if (Persist(actor))
            return true;
        notes[^1] = Loc.GetString("gizmo-save-storage-failed");
        return false;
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
            case "cam":
                CameraCommand(ent, actor, arg, log);
                return true;
            case "backup":
            case "restore":
                CopyProgram(ent, actor, verb == "backup", log);
                return true;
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
        diskComp.ProgramBlocks = "";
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
        SaveFile(ent.Comp, actor, diskComp.ProgramName, diskComp.ProgramSource, diskComp.ProgramGame, notes);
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
        if (ent.Comp.Operator != args.Actor)
            return;

        if (args.Line.Length > GizmoOs.MaxLine)
            return;
        AttachLibrary(ent.Comp, args.Actor);
        var log = Shell(ent);
        if (ent.Comp.Booted && args.Line is "version 1" or "version 2" or "version 3")
        {
            var index = args.Line[^1] - '0';
            if (Board(ent) is not { } board || board.Comp.Versions.Count < index ||
                board.Comp.Versions[^index].Length > GizmoGameCartridgeComponent.MaxSource ||
                board.Comp.Source.Length > GizmoGameCartridgeComponent.MaxSource || board.Comp.Harmful || GizmoSafety.Restricted(board.Comp.Source) ||
                GizmoSafety.Restricted(board.Comp.Versions[^index]))
            {
                Fail(ent, args.Actor, [Loc.GetString("gizmo-version-not-found")]);
                return;
            }
            ent.Comp.LoadEpoch++;
            ent.Comp.LoadedGame = false;
            ent.Comp.LoadedName = "#" + index;
        }
        else if (ent.Comp.Booted && GizmoOs.IsMonitorCommand(args.Line))
        {
            if (ent.Comp.CombatUnlocked)
                Push(log, "Safety interlock already disabled.");
            else if (GetTraceSession(ent, args.Actor) is { } active)
                _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, active.Puzzle, args.Actor);
            else
                Challenge(ent, args.Actor, 0, false);
        }
        else if (ent.Comp.Booted && args.Line.Trim().Equals("safety reset", StringComparison.OrdinalIgnoreCase))
        {
            if (ent.Comp.RestoreSafety())
            {
                ent.Comp.View = null;
                _errors.Remove(ent);
                Push(log, "Safety interlock restored.");
                _adminLog.Add(LogType.Action, LogImpact.High,
                    $"{ToPrettyString(args.Actor):user} restored safety on {ToPrettyString(ent):terminal} (previous unlock: {ent.Comp.LastUnlockedBy})");
            }
            else
                Push(log, ent.Comp.CombatUnlocked ? "Maintenance panel closed." : "Safety interlock already active.");
        }
        else if (ent.Comp.Booted && args.Line.Trim().StartsWith("help ", StringComparison.OrdinalIgnoreCase))
        {
            var parts = Board(ent) is { } inserted ? ShownParts(inserted.Comp, Hacked(ent)) : new List<GizmoTerminalPartInfo>();
            foreach (var hint in GizmoPartHelp.Shell(args.Line.Trim()[5..], parts, _proto))
                Push(log, hint);
        }
        else if (!ent.Comp.Booted || !Machine(ent, args.Line, log, args.Actor))
        {
            foreach (var line in GizmoOs.Command(ent.Comp, log, args.Line))
                Push(log, line);
        }
        if (args.Line.TrimStart().StartsWith("rm ", StringComparison.OrdinalIgnoreCase) && !Persist(args.Actor))
            Push(log, Loc.GetString("gizmo-save-storage-failed"));
        UpdateUi(ent);
    }

    private void OnOsSave(Entity<GizmoTerminalComponent> ent, ref GizmoOsSaveMessage args)
    {
        if (ent.Comp.Operator != args.Actor)
            return;

        if (args.Name.Length > GizmoOs.MaxName || args.Source.Length > GizmoOs.FileLimit(args.Source))
        {
            _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key,
                new GizmoOsSaveResult(false, "Name or text too long."), args.Actor);
            return;
        }
        AttachLibrary(ent.Comp, args.Actor);
        var log = Shell(ent);
        var notes = new List<string>();
        var saved = SaveFile(ent.Comp, args.Actor, args.Name, args.Source, args.Game, notes);
        _ui.ServerSendUiMessage(ent.Owner, GizmoTerminalUiKey.Key, new GizmoOsSaveResult(saved, notes[^1]), args.Actor);
        if (saved)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(args.Actor):user} saved gizmo file {args.Name} ({args.Source.Length} chars) on {ToPrettyString(ent):terminal}");
        }

        foreach (var line in notes)
            Push(log, line);
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<GizmoTerminalComponent> ent)
    {
        if (TerminatingOrDeleted(ent))
            return;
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
        var hide = board is { } inserted &&
            (inserted.Comp.Source.Length > GizmoGameCartridgeComponent.MaxSource ||
             inserted.Comp.Blocks.Length > GizmoTerminalComponent.MaxBlockText ||
             !ent.Comp.CombatUnlocked && (inserted.Comp.Harmful || GizmoSafety.Restricted(inserted.Comp.Source)));
        var state = new GizmoTerminalBoundUserInterfaceState(
            board != null,
            board?.Comp.Stage ?? GizmoBoardStage.Blank,
            board != null ? ShownParts(board.Value.Comp, Hacked(ent)) : new List<GizmoTerminalPartInfo>(),
            hide ? "" : board?.Comp.Source ?? "",
            hide ? "" : board?.Comp.Blocks ?? "",
            _errors.GetValueOrDefault(ent) ?? new List<string>(),
            ent.Comp.PanelOpen,
            Hacked(ent),
            disk != null,
            diskKind,
            board != null && Shorted(board.Value.Comp, _proto),
            hasGame,
            gameSource,
            ent.Comp.Booted,
            ent.Comp.Files.ConvertAll(file => file.Name),
            Shell(ent).ToList(),
            ent.Comp.LoadEpoch,
            ent.Comp.LoadedName,
            ent.Comp.LoadedName is "#1" or "#2" or "#3"
                ? !hide && board is { } current && current.Comp.Versions.Count >= ent.Comp.LoadedName[1] - '0' &&
                  current.Comp.Versions[^(ent.Comp.LoadedName[1] - '0')].Length <= GizmoGameCartridgeComponent.MaxSource &&
                  !GizmoSafety.Restricted(current.Comp.Versions[^(ent.Comp.LoadedName[1] - '0')])
                    ? current.Comp.Versions[^(ent.Comp.LoadedName[1] - '0')] : ""
                : GizmoOs.Find(ent.Comp, ent.Comp.LoadedName),
            ent.Comp.LoadedGame)
        {
            Operator = ent.Comp.Operator is { } actor && !TerminatingOrDeleted(actor) ? GetNetEntity(actor) : null,
            BoardEpoch = ent.Comp.BoardEpoch,
            Interface = hide ? null : board?.Comp.Interface ?? "",
            Sharing = Sharing(ent.Owner),
            View = ent.Comp.View,
        };
        _ui.SetUiState(ent.Owner, GizmoTerminalUiKey.Key, state);
    }

    private void OnUpload(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalUploadMessage args)
    {
        if (ent.Comp.Operator != args.Actor)
            return;

        if (args.Source == null || args.Blocks == null || _timing.CurTime < ent.Comp.NextUpload)
            return;
        ent.Comp.NextUpload = _timing.CurTime + TimeSpan.FromSeconds(0.35);
        var layout = args.Layout == "" && !args.ClearLayout ? null : args.Layout;
        FlashBoard(ent, args.Actor, args.Source, args.Blocks, layout, args.CheckOnly);
    }

    private bool FlashBoard(Entity<GizmoTerminalComponent> ent, EntityUid actor, string text, string blocks, string? layout = null, bool checkOnly = false)
    {
        if (Board(ent) is not { } board || board.Comp.Stage != GizmoBoardStage.Soldered)
            return false;

        if (blocks.Length > ent.Comp.MaxBlocks || text.Length > ent.Comp.MaxSource)
            return false;

        var parts = PartInfo(board.Comp);
        if (!string.IsNullOrEmpty(layout) && !GizmoLayout.TryParse(layout, out _, out var line,
                parts.Exists(p => p.Linked && p.Part == "GraphicsCpu")))
        {
            Fail(ent, actor, [$"GizmoUI L{line}"]);
            return false;
        }
        var fromBlocks = blocks.Length > 0 && text.Length == 0;

        var source = fromBlocks
            ? GizmoBlocks.Generate(GizmoBlocks.Deserialize(blocks))
            : text;

        if (source.Length > ent.Comp.MaxSource)
            return false;
        if (!parts.Exists(p => p.Role == GizmoPartRole.Processor && p.Linked))
        {
            Fail(ent, actor, new List<string> { Loc.GetString("gizmo-terminal-no-processor") });
            return false;
        }

        if (!fromBlocks && source.Contains("import ", StringComparison.Ordinal))
        {
            AttachLibrary(ent.Comp, actor);
            if (!GizmoLibrary.Resolve(source, name => GizmoOs.Find(ent.Comp, name), out var linked, out var failed))
            {
                Fail(ent, actor, [Loc.GetString("gizmo-import-error", ("name", failed))]);
                return false;
            }
            source = linked;
        }
        var program = Compile(source, parts, out var errors);
        if (errors.Count > 0)
        {
            Fail(ent, actor, errors.ConvertAll(e => e.ToString()));
            return false;
        }

        var hacked = Hacked(ent);
        if (!hacked && (program.Harmful || GizmoSafety.Restricted(source) || parts.Exists(p => p.Harmful)))
        {
            Fail(ent, actor, new List<string> { Loc.GetString("gizmo-terminal-safety") });
            return false;
        }

        if (checkOnly)
        {
            _errors.Remove(ent);
            _popup.PopupEntity(Loc.GetString("gizmo-import-ok"), ent, actor);
            return true;
        }
        board.Comp.Trace.Clear();
        board.Comp.Route.Clear();
        if (board.Comp.Source.Length is > 0 and <= GizmoGameCartridgeComponent.MaxSource &&
            board.Comp.Source != source && !board.Comp.Harmful && !GizmoSafety.Restricted(board.Comp.Source))
        {
            if (board.Comp.Versions.Count >= 3)
                board.Comp.Versions.RemoveAt(0);
            board.Comp.Versions.Add(board.Comp.Source);
        }
        if (layout != null)
            board.Comp.Interface = layout;
        foreach (var (key, value) in board.Comp.Parameters)
        {
            if (!GizmoInterpreter.ValidConfig(program, key, value))
                board.Comp.Parameters.Remove(key);
        }
        board.Comp.Source = source;
        board.Comp.Blocks = fromBlocks ? blocks : "";
        board.Comp.Harmful = hacked && (program.Harmful || parts.Exists(p => p.Harmful));
        Dirty(board);
        _errors.Remove(ent);
        _audio.PlayPvs(ent.Comp.UploadSound, ent);
        _popup.PopupEntity(Loc.GetString("gizmo-terminal-uploaded"), ent, actor);
        if (board.Comp.Harmful)
        {
            var dangerous = string.Join(", ", parts.FindAll(p => p.Harmful && p.Linked).ConvertAll(p => p.Name));
            var impact = EnsureComp<GizmoAlertComponent>(board.Owner)
                .Impact(GizmoAlert.Firmware, actor, dangerous, _timing.CurTime);
            _adminLog.Add(LogType.Action, impact,
                $"{ToPrettyString(actor):user} flashed a DANGEROUS gizmo program to {ToPrettyString(board):board} on hacked terminal {ToPrettyString(ent):terminal} (unlocked by {ent.Comp.LastUnlockedBy}, dangerous parts: {dangerous})");
            _adminLog.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(actor):user} flashed source for {ToPrettyString(board):board} on {ToPrettyString(ent):terminal}:\n{source}");
        }
        else
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(actor):user} uploaded gizmo program to {ToPrettyString(board):board} (hacked terminal: {hacked}):\n{source}");
        }
        UpdateUi(ent);
        return true;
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
        if (ent.Comp.Operator != args.Actor)
            return;

        if (_itemSlots.GetItemOrNull(ent, ent.Comp.DiskSlot) is not { } disk || !TryComp<GizmoDiskComponent>(disk, out var diskComp))
            return;

        if (args.Kind is (GizmoDiskKind.VirusSpider or GizmoDiskKind.VirusGlitch or GizmoDiskKind.VirusAdware) && !Hacked(ent))
            return;

        diskComp.Kind = args.Kind;
        Dirty(disk, diskComp);
        _audio.PlayPvs(ent.Comp.UploadSound, ent);
        var benign = args.Kind is GizmoDiskKind.Antivirus or GizmoDiskKind.AntivirusSpider or GizmoDiskKind.AntivirusGlitch or GizmoDiskKind.AntivirusAdware;
        _adminLog.Add(LogType.Action, benign ? LogImpact.Low : LogImpact.High,
            $"{ToPrettyString(args.Actor):user} wrote {args.Kind} to {ToPrettyString(disk):disk}");
        UpdateUi(ent);
    }

    private void OnWriteGame(Entity<GizmoTerminalComponent> ent, ref GizmoTerminalWriteGameMessage args)
    {
        if (ent.Comp.Operator != args.Actor)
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
        if (ent.Comp.Operator != args.Actor)
            return;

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
