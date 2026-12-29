// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Server.Corvax.DiscordAuth;
using Content.Server.Database;
using Content.Server.Players.PlayTimeTracking;
using Content.Shared.Database;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.GameTicking;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Interaction;
using Content.Shared.Roles;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoHubSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PlayTimeTrackingManager _time = default!;
    [Dependency] private DiscordAuthManager _discord = default!;
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private IAdminLogManager _admin = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private IGameTiming _clock = default!;

    private static readonly ProtoId<DepartmentPrototype> ScienceDepartment = "Science";
    private readonly Dictionary<NetUserId, TimeSpan> _next = new();
    private readonly HashSet<NetUserId> _pending = new();
    private readonly Dictionary<NetUserId, TimeSpan> _archiveNext = new();
    private readonly CancellationTokenSource _stop = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoTerminalComponent, GizmoHubRequest>(OnTerminal);
        SubscribeLocalEvent<GizmoWorkbenchComponent, GizmoHubRequest>(OnBench);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _next.Clear();
            _archiveNext.Clear();
        });
    }

    public override void Shutdown()
    {
        _stop.Cancel();
        _stop.Dispose();
        base.Shutdown();
    }

    private void OnTerminal(Entity<GizmoTerminalComponent> ent, ref GizmoHubRequest request) =>
        Handle(ent.Owner, request, GizmoTerminalUiKey.Key);

    private void OnBench(Entity<GizmoWorkbenchComponent> ent, ref GizmoHubRequest request) =>
        Handle(ent.Owner, request, GizmoWorkbenchUiKey.Key);

    private bool Present(EntityUid uid, EntityUid player, Enum key, ICommonSession session) =>
        !TerminatingOrDeleted(uid) && !TerminatingOrDeleted(player) && session.AttachedEntity == player &&
        session.Channel.IsConnected && _ui.IsUiOpen(uid, key, player) &&
        (key is GizmoWorkbenchUiKey ? HasComp<GizmoWorkbenchComponent>(uid) :
            TryComp<GizmoTerminalComponent>(uid, out var terminal) && terminal.Operator == player) &&
        _interaction.InRangeUnobstructed(player, uid);

    internal AccessRules Rules => new(
        _cfg.GetCVar(CCCCVars.GizmoHubEnabled),
        _cfg.GetCVar(CCCCVars.GizmoHubRequireDiscord),
        _cfg.GetCVar(CCCCVars.GizmoHubRequiredScienceHours));

    internal readonly record struct AccessRules(bool Enabled, bool RequireDiscord, int ScienceHours)
    {
        public string? SessionError(LoginType login, bool discordEnabled)
        {
            if (!Enabled)
                return "disabled";
            if (login != LoginType.LoggedIn)
                return "login";
            if (ScienceHours is < 0 or > CCCCVars.GizmoHubMaxScienceHours)
                return "invalid-hours";

            return RequireDiscord && !discordEnabled ? "discord-disabled" : null;
        }

        public bool HasScienceTime(IPrototypeManager proto, IReadOnlyDictionary<string, TimeSpan>? times)
        {
            if (ScienceHours == 0)
                return true;
            if (times == null || ScienceHours is < 0 or > CCCCVars.GizmoHubMaxScienceHours)
                return false;

            var required = TimeSpan.FromHours(ScienceHours);
            var counted = new HashSet<string>();
            foreach (var job in proto.Index(ScienceDepartment).Roles)
            {
                var tracker = proto.Index(job).PlayTimeTracker;
                if (!counted.Add(tracker) || !times.TryGetValue(tracker, out var worked) || worked <= TimeSpan.Zero)
                    continue;
                if (worked >= required)
                    return true;
                required -= worked;
            }
            return false;
        }
    }

    internal static bool Valid(GizmoHubRequest q)
    {
        if (q.Remote is not { Length: <= 40 } || q.Author is not { Length: <= 64 } ||
            q.Changes is not { Length: <= GizmoHubRequest.PushBatch } || (q.Changes.Length > 0) != (q.Action == "push") ||
            q.Remote != "" && (!GizmoBoardTemplate.ValidName(q.Remote) || !GizmoLayout.PlainText(q.Remote)) ||
            !GizmoLayout.PlainText(q.Author) || q.Sync && q.Action is not ("mine" or "feed" or "new") ||
            q.Page < 0 || q.HistoryPage < 0 || q.Version < 0 || q.Revision < 0 ||
            q.Name is not { Length: <= 40 } || q.Description is not { Length: <= GizmoHubRequest.MaxDescription } ||
            q.State is not ("" or "open" or "closed" or "rejected") || q.Number < 0 ||
            q.Repo is not { Length: <= 32 } || q.Kind is not ("" or "game" or "code" or "ui" or "scheme" or "board" or "lib" or "map") ||
            q.Text is not { Length: <= GizmoProject.MaxSource } ||
            q.Name.Length > 0 && (!GizmoBoardTemplate.ValidName(q.Name) || !GizmoLayout.PlainText(q.Name)) ||
            q.Description.Count(c => c == '\n') > 11 || q.Description.Split('\n').Any(line => !GizmoLayout.PlainText(line)) ||
            q.Description.Any(c => c is '[' or ']') ||
            q.Action != "commit" && (q.Text != "" || q.Layout != null))
            return false;
        if (q.Action is "mine" or "liked" or "feed" or "top" or "featured")
            return true;
        if (q.Action == "new")
            return q.Name.Length > 0;
        if (q.Action == "stations")
            return q.Page < 128;
        if (q.Action == "libs")
            return q.Remote == "";
        if (q.Action == "drop")
            return GizmoOs.ValidName(q.Name);
        if (q.Action == "use")
            return q.Remote != "" && q.Author == "";
        if (q.Action == "fetch")
            return q.Name != "" && q.Kind != "" && (q.Remote.Length > 0 || Guid.TryParseExact(q.Repo, "N", out _));
        if (!Guid.TryParseExact(q.Repo, "N", out _))
            return false;
        return q.Action switch
        {
            "open" or "like" or "unlike" or "publish" or "private" or "delete" => true,
            "feature" => q.Name != "" && q.Kind != "" && q.Version > 0 && q.Revision > 0,
            "unfeature" => q.Version > 0,
            "describe" => q.Version > 0,
            "issues" => true,
            "report" => !string.IsNullOrWhiteSpace(q.Name) && !string.IsNullOrWhiteSpace(q.Description),
            "resolve" => q.Number > 0 && q.Version > 0 && q.State != "",
            "fork" => q.Name.Length > 0,
            "pull" => q.Kind == "lib" && GizmoOs.ValidName(q.Name) && q.Revision > 0,
            "push" => q.Changes.All(c => c is { Name.Length: > 0 and <= 40, Text.Length: > 0 and <= GizmoProject.MaxSource } &&
                c.Kind is "game" or "ui" or "code" or "lib" && GizmoBoardTemplate.ValidName(c.Name) &&
                GizmoLayout.PlainText(c.Name)) && q.Changes.Sum(c => c.Text.Length) <= GizmoProject.MaxSource,
            "take" or "preview" or "commit" or "remove" => q.Name.Length > 0 && q.Kind != "",
            _ => false,
        };
    }

    internal static bool Design(GizmoBoardLayout? shape, IPrototypeManager proto) =>
        shape?.Parts is { Count: > 0 and <= 32 } && shape.Traces is { Count: <= 560 } &&
        shape.Vias is { Count: <= 186 } && shape.Contacts is { Count: <= 256 } &&
        shape.Contacts.All(c => c.Key.Length <= 80 && c.Value is { Length: <= 80 }) &&
        shape.Parts.All(p => p != null && p.Part is { Length: > 0 and <= 80 } && p.Name is { Length: > 0 and <= 40 } && p.X is >= 0 and < 32 && p.Y is >= 0 and < 24 && p.QuarterTurns < 4 &&
            proto.HasIndex<GizmoPartPrototype>(p.Part)) &&
        GizmoNetlist.Validate(shape, 32, 24, 560, 32, proto) == GizmoLayoutError.None;

    private GizmoHubContent? Capture(EntityUid uid, GizmoHubRequest q)
    {
        if (HasComp<GizmoWorkbenchComponent>(uid))
            return q.Kind == "scheme" && Design(q.Layout, _proto)
                ? new GizmoHubContent { Layout = q.Layout!.Clone() } : null;
        if (!TryComp<GizmoTerminalComponent>(uid, out var terminal) || q.Layout != null ||
            terminal.ArcadeOnly && q.Kind is not ("game" or "map" or "lib"))
            return null;
        if (q.Kind == "board")
            return EntityManager.System<GizmoTerminalSystem>().Snapshot((uid, terminal));
        if (string.IsNullOrWhiteSpace(q.Text) || q.Text.Any(c => char.IsControl(c) && c is not ('\t' or '\r' or '\n')))
            return null;
        var valid = q.Kind switch
        {
            "game" or "map" => GizmoTerminalSystem.ValidProject(q.Kind, q.Text),
            "lib" => GizmoLibrary.Nugget(q.Name, q.Text),
            "ui" => q.Text.Length <= GizmoLayout.Limit,
            "code" => q.Text.Length <= GizmoTerminalComponent.BoardLimit,
            _ => false,
        };
        return valid ? new GizmoHubContent { Text = q.Text } : null;
    }

    private async void Handle(EntityUid uid, GizmoHubRequest q, Enum key)
    {
        var user = q.Actor;
        if (!TryComp<ActorComponent>(user, out var actor))
            return;
        var session = actor.PlayerSession;
        var id = session.UserId;
        if (!Present(uid, user, key, session))
            return;
        void Reply(GizmoHubResult result)
        {
            if (_stop.IsCancellationRequested || !Present(uid, user, key, session))
                return;
            result.Token = q.Token;
            result.Curator = result.Error == "" && _admins.HasAdminFlag(session, AdminFlags.Admin);
            _ui.ServerSendUiMessage(uid, key, result, user);
        }
        if (q.Action is not { Length: > 0 and <= 12 })
            return;
        if (_pending.Count >= 32 || _clock.RealTime < _next.GetValueOrDefault(id) || !_pending.Add(id))
        {
            Reply(new(q.Action, "busy"));
            return;
        }
        _next[id] = _clock.RealTime + TimeSpan.FromMilliseconds(300);
        try
        {
            if (!Valid(q))
            {
                Reply(new(q.Action, "invalid"));
                return;
            }
            var rules = Rules;
            if (rules.SessionError(session.Channel.AuthType, _discord.IsEnabled) is { } error)
            {
                Reply(new(q.Action, error));
                return;
            }
            if (rules.ScienceHours > 0 &&
                (!_time.TryGetTrackerTimes(session, out var times) || !rules.HasScienceTime(_proto, times)))
            {
                Reply(new(q.Action, "hours") { RequiredScienceHours = rules.ScienceHours });
                return;
            }

            bool StillAllowed()
            {
                if (_stop.IsCancellationRequested || !Present(uid, user, key, session))
                    return false;
                var current = Rules;
                if (current == rules && (!rules.RequireDiscord || _discord.IsEnabled))
                    return true;

                Reply(new(q.Action, current.SessionError(session.Channel.AuthType, _discord.IsEnabled) ?? "rules-changed"));
                return false;
            }

            if (rules.RequireDiscord)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                bool linked;
                try
                {
                    linked = await _discord.IsVerified(id, timeout.Token);
                }
                catch (Exception)
                {
                    Reply(new(q.Action, "offline"));
                    return;
                }
                if (!StillAllowed())
                    return;
                if (!linked)
                {
                    Reply(new(q.Action, "discord"));
                    return;
                }
            }
            if (q.Action == "stations")
            {
                Reply(Stations(q));
                return;
            }
            var curate = q.Action is "feature" or "unfeature";
            if (curate && !_admins.HasAdminFlag(session, AdminFlags.Admin))
            {
                Reply(new(q.Action, "denied"));
                return;
            }
            var draft = q.Action switch
            {
                "feature" or "unfeature" => new GizmoHubContent { CanCurate = true },
                "commit" => Capture(uid, q),
                "take" or "fetch" or "push" => new GizmoHubContent(),
                _ => null,
            };
            GizmoLegacyArchive? archive = null;
            if (q.Action == "mine" && q.Page == 0 && _clock.RealTime >= _archiveNext.GetValueOrDefault(id))
            {
                var data = _resources.UserData;
                archive = await Task.Run(() => GizmoLegacyArchive.Read(data, id), _stop.Token);
                if (!StillAllowed())
                    return;
                draft = archive.Prepare(_proto);
            }
            if (draft != null && q.Action == "push")
            {
                foreach (var change in q.Changes)
                {
                    var copy = Capture(uid, new GizmoHubRequest("commit") { Kind = change.Kind, Name = change.Name, Text = change.Text });
                    if (copy == null)
                    {
                        Reply(new(q.Action, "invalid"));
                        return;
                    }
                    copy.Kind = change.Kind;
                    copy.Name = change.Name;
                    if (change.Kind == "game")
                        copy.Costumes = EntityManager.System<GizmoTerminalSystem>().Costumes(id, copy.Text);
                    draft.Changes.Add(copy);
                }
            }
            if (draft != null && q.Action == "commit" && q.Kind is "game" or "map")
                draft.Costumes = EntityManager.System<GizmoTerminalSystem>().Costumes(id, draft.Text);
            if (q.Action == "commit" && draft == null)
            {
                Reply(new(q.Action, "invalid"));
                return;
            }
            var result = await _db.GizmoHubAsync(id.UserId, session.Name, q, draft);
            if (_stop.IsCancellationRequested || !Present(uid, user, key, session))
                return;
            if (archive != null)
            {
                _archiveNext[id] = result.ImportNotice == "import-retry"
                    ? _clock.RealTime + TimeSpan.FromMinutes(1)
                    : TimeSpan.MaxValue;
                if (archive.Skipped && result.ImportNotice is "" or "imported")
                    result.ImportNotice = "import-skipped";
            }
            if (result.Layout != null && !Design(result.Layout, _proto))
            {
                Reply(new(q.Action, "invalid"));
                return;
            }
            if (q.Action is "take" or "fetch" && result.Item != null && draft != null && TryComp<GizmoTerminalComponent>(uid, out var terminal))
            {
                if (q.Kind is "code" or "board")
                {
                    terminal.Files = draft.Libraries.Select(i => new GizmoOsFile { Name = i.Name, Source = i.Text }).ToList();
                    result.Imports = new Dictionary<string, string>();
                    if (GizmoLibrary.HasImports(result.Text))
                    {
                        var budget = GizmoTerminalComponent.BoardLimit;
                        GizmoLibrary.Resolve(result.Text, name =>
                        {
                            var text = GizmoOs.Find(terminal, name);
                            if (text.Length == 0 || text.Length > budget)
                                return "";
                            budget -= text.Length;
                            result.Imports[name] = text;
                            return text;
                        }, out _, out _);
                    }
                }
                if (q.Kind is "game" or "map")
                    EntityManager.System<GizmoTerminalSystem>().RestoreCostumes(id, result.Text, draft.Costumes);
            }
            if (result.Error == "" && q.Action is "push" or "pull" or "fetch" or "commit" or "publish" or "private" or "remove" or "delete" or "new" or "fork" or "describe" or "report" or "resolve" or "feature" or "unfeature")
                _admin.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} GizmoHUB {q.Action} {result.Cards.FirstOrDefault()?.Id ?? q.Repo} {q.Kind} {q.Name}");
            while (result.MorePackages && result.Packages is { Length: > 0 } batch)
            {
                Reply(new(q.Action)
                {
                    Packages = batch,
                    AppendPackages = result.AppendPackages,
                    MorePackages = true,
                });
                await Task.Delay(150, _stop.Token);
                if (!StillAllowed())
                    return;
                var next = await _db.GizmoHubAsync(id.UserId, session.Name, new("libs") { Remote = batch[^1].Name });
                if (!StillAllowed())
                    return;
                result.Packages = next.Packages;
                result.MorePackages = next.MorePackages;
                result.AppendPackages = true;
            }
            Reply(result);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            Log.Error($"GizmoHUB {q.Action} failed: {e.GetType().Name}");
            Reply(new(q.Action, "storage"));
        }
        finally
        {
            _pending.Remove(id);
        }
    }
}
