// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Buffers;
using System.IO;
using System.Linq;
using System.Text.Json;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.ContentPack;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTemplateTerminalSystem : EntitySystem
{
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private IAdminLogManager _log = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public const int MaxDirectoryEntries = 128;
    private static readonly ResPath Root = new("/gizmo/board-templates");
    private readonly Dictionary<string, GizmoBoardTemplate> _templates = new(StringComparer.OrdinalIgnoreCase);
    private int _entryCount;
    private bool _loaded;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _templates.Clear();
            _loaded = false;
        });
        SubscribeLocalEvent<GizmoTemplateTerminalComponent, ActivatableUIOpenAttemptEvent>(OnAttempt);
        SubscribeLocalEvent<GizmoTemplateTerminalComponent, InteractUsingEvent>(OnInteract);
        SubscribeLocalEvent<GizmoTemplateTerminalComponent, BoundUIOpenedEvent>(OnOpened);
        SubscribeLocalEvent<GizmoTemplateTerminalComponent, GizmoTemplateSave>(OnSave);
        SubscribeLocalEvent<GizmoTemplateTerminalComponent, GizmoTemplatePrint>(OnPrint);
    }

    private bool Allowed(EntityUid user)
    {
        return TryComp<ActorComponent>(user, out var actor) &&
               _admins.HasAdminFlag(actor.PlayerSession, AdminFlags.Admin);
    }

    private bool CanUse(EntityUid terminal, EntityUid user)
    {
        return Allowed(user) && _ui.IsUiOpen(terminal, GizmoTemplateUiKey.Key, user) &&
               _interaction.InRangeUnobstructed(user, terminal);
    }

    private void OnAttempt(Entity<GizmoTemplateTerminalComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (Allowed(args.User))
            return;

        args.Cancel();
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("gizmo-template-denied"), ent, args.User);
    }

    private void OnInteract(Entity<GizmoTemplateTerminalComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<GizmoBoardComponent>(args.Used))
            return;

        args.Handled = true;
        if (Allowed(args.User))
            _ui.OpenUi(ent.Owner, GizmoTemplateUiKey.Key, args.User);
        else
            _popup.PopupEntity(Loc.GetString("gizmo-template-denied"), ent, args.User);
    }

    private void OnOpened(Entity<GizmoTemplateTerminalComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!Allowed(args.Actor))
        {
            _ui.CloseUi(ent.Owner, GizmoTemplateUiKey.Key, args.Actor);
            return;
        }

        if (!_loaded)
        {
            try
            {
                Load();
                _loaded = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Error($"Failed to load gizmo templates: {e}");
                _popup.PopupEntity(Loc.GetString("gizmo-template-io-error"), ent, args.Actor);
                return;
            }
        }

        Refresh(ent.Owner);
    }

    private void Load()
    {
        var data = _resources.UserData;
        data.CreateDir(Root);
        _templates.Clear();
        _entryCount = 0;
        foreach (var file in data.DirectoryEntries(Root))
        {
            if (_entryCount >= MaxDirectoryEntries)
            {
                Log.Warning($"Gizmo template directory exceeds {MaxDirectoryEntries} entries. Skipping the remaining files.");
                break;
            }

            _entryCount++;
            if (!file.EndsWith(".json", StringComparison.Ordinal))
                continue;
            try
            {
                using var reader = data.OpenText(Root / file);
                var template = GizmoBoardTemplate.Decode(reader);
                if (template != null && template.Valid(_prototypes, _factory))
                    _templates.TryAdd(template.Name, template);
                else
                    Log.Warning($"Ignored invalid gizmo template {file}");
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                Log.Error($"Failed to read gizmo template {file}: {e}");
            }
        }
    }

    private void Refresh(EntityUid uid)
    {
        _ui.SetUiState(uid, GizmoTemplateUiKey.Key, new GizmoTemplateList(
            _templates.ToDictionary(pair => pair.Key, pair => pair.Value.Layout.Parts.Count)));
    }

    private void OnSave(Entity<GizmoTemplateTerminalComponent> ent, ref GizmoTemplateSave args)
    {
        var user = args.Actor;
        if (!CanUse(ent.Owner, user) || !_loaded)
            return;

        if (_entryCount >= MaxDirectoryEntries)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-template-full", ("limit", MaxDirectoryEntries)), ent, user);
            return;
        }

        var name = args.Name?.Trim() ?? "";
        if (!GizmoBoardTemplate.ValidName(name) || _templates.ContainsKey(name))
        {
            _popup.PopupEntity(Loc.GetString("gizmo-template-name-error"), ent, user);
            return;
        }

        if (_hands.GetActiveItem(user) is not { } item || !TryComp<GizmoBoardComponent>(item, out var board) ||
            board.Stage != GizmoBoardStage.Soldered || Prototype(item) is not { } prototype)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-template-board-error"), ent, user);
            return;
        }

        var template = GizmoBoardTemplate.Capture(name, prototype.ID, board);
        if (!template.Valid(_prototypes, _factory))
        {
            _popup.PopupEntity(Loc.GetString("gizmo-template-board-error"), ent, user);
            return;
        }

        var path = Root / Guid.NewGuid().ToString("N");
        try
        {
            var encoded = template.Encode();
            if (encoded.Length > GizmoBoardTemplate.MaxEncodedLength)
            {
                _popup.PopupEntity(Loc.GetString("gizmo-template-too-large"), ent, user);
                return;
            }

            using (var writer = _resources.UserData.OpenWriteText(path))
            {
                _entryCount++;
                writer.Write(encoded);
            }
            _resources.UserData.Rename(path, new ResPath(path.ToString() + ".json"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Error($"Failed to save gizmo template: {e}");
            _popup.PopupEntity(Loc.GetString("gizmo-template-io-error"), ent, user);
            return;
        }

        _templates.Add(name, template);
        _log.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} saved gizmo template {name} from {ToPrettyString(item):board}");
        _popup.PopupEntity(Loc.GetString("gizmo-template-saved", ("name", name)), ent, user);
        var query = EntityQueryEnumerator<GizmoTemplateTerminalComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (_ui.IsUiOpen(uid, GizmoTemplateUiKey.Key))
                Refresh(uid);
        }
    }

    private void OnPrint(Entity<GizmoTemplateTerminalComponent> ent, ref GizmoTemplatePrint args)
    {
        var user = args.Actor;
        if (!CanUse(ent.Owner, user) || !GizmoBoardTemplate.ValidName(args.Name) || !_templates.TryGetValue(args.Name, out var template))
            return;

        var copy = SpawnAtPosition(template.Board, Transform(user).Coordinates);
        var board = Comp<GizmoBoardComponent>(copy);
        template.Apply(board);
        Dirty(copy, board);
        _hands.TryPickupAnyHand(user, copy);
        _popup.PopupEntity(Loc.GetString("gizmo-template-printed", ("name", template.Name)), ent, user);
        _log.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} printed {ToPrettyString(copy):board} from gizmo template {template.Name}");
    }
}

public sealed class GizmoBoardTemplate
{
    public const int MaxEncodedLength = 262144;
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };

    public string Name = "";
    public string Board = "";
    public GizmoBoardLayout Layout = new();
    public Dictionary<string, float> Joints = new();
    public string Source = "";
    public string Blocks = "";
    public bool Harmful;

    public static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 40 &&
        !name.Any(c => char.IsControl(c) || c is '[' or ']' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);

    public static GizmoBoardTemplate Capture(string name, string prototype, GizmoBoardComponent board) => new()
    {
        Name = name,
        Board = prototype,
        Layout = board.Layout.Clone(),
        Joints = new Dictionary<string, float>(board.Joints),
        Source = board.Source,
        Blocks = board.Blocks,
        Harmful = board.Harmful,
    };

    public string Encode() => JsonSerializer.Serialize(this, Options);

    public static GizmoBoardTemplate? Decode(TextReader reader) =>
        GizmoJson.Read<GizmoBoardTemplate>(reader, MaxEncodedLength, Options);

    public bool Valid(IPrototypeManager prototypes, IComponentFactory factory)
    {
        if (!ValidName(Name) || Board is not ("GizmoBoardSmall" or "GizmoBoardLarge" or "GizmoBoardThirtyTwo") ||
            !prototypes.TryIndex<EntityPrototype>(Board, out var entity) ||
            !entity.TryComp<GizmoBoardComponent>(out var board, factory) ||
            Source is not { Length: <= GizmoGameCartridgeComponent.MaxSource } || Blocks is not { Length: <= GizmoTerminalComponent.MaxBlockText } || Joints == null ||
            Layout?.Parts is not { Count: > 0 } || Layout.Traces == null || Layout.Vias == null ||
            Layout.Parts.Any(p => p == null || string.IsNullOrEmpty(p.Part) || string.IsNullOrEmpty(p.Name)) ||
            GizmoNetlist.Validate(Layout, board.Width, board.Height, board.Copper, board.MaxParts, prototypes) != GizmoLayoutError.None)
            return false;

        return new GizmoSolderPlan(Layout, prototypes).Sides.Keys.All(key =>
            Joints.TryGetValue(key, out var quality) && quality > 0 && quality <= 1);
    }

    public void Apply(GizmoBoardComponent board)
    {
        board.Layout = Layout.Clone();
        board.Joints = new Dictionary<string, float>(Joints);
        board.Source = Source;
        board.Blocks = Blocks;
        board.Harmful = Harmful;
        board.Stage = GizmoBoardStage.Soldered;
    }
}

internal static class GizmoJson
{
    internal static T? Read<T>(TextReader reader, int limit, JsonSerializerOptions? options = null) where T : class
    {
        var buffer = ArrayPool<char>.Shared.Rent(limit);
        try
        {
            var length = reader.ReadBlock(buffer, 0, limit);
            if (length == limit && reader.Read() != -1)
                return null;

            return JsonSerializer.Deserialize<T>(buffer.AsSpan(0, length), options);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer, clearArray: true);
        }
    }
}
