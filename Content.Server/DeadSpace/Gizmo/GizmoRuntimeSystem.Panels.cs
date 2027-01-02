// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Wall;
using Content.Shared.Hands;
using Robust.Shared.Player;
using Robust.Shared.Map.Components;
using System.Numerics;
using Content.Shared.Buckle.Components;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private sealed class Viewer(Device device, int revision)
    {
        public Device Device = device;
        public int Revision = revision;
        public string Page = device.Comp.PanelPage;
        public bool Locked;
        public TimeSpan NextInput;
        public TimeSpan NextPilot;
        public TimeSpan NextRefresh;
        public string LastPage = "";
        public Dictionary<string, string> Last = new();
        public Dictionary<string, string> Personal = new();
        public bool Ready;
        public int Probes;
        public bool Sent;
        public Pilot? Control;
    }

    [Dependency] private Robust.Shared.ContentPack.IResourceManager _arcadeResources = default!;
    private int _revision;
    private readonly Dictionary<(EntityUid Panel, EntityUid User), Viewer> _viewers = new();
    private TimeSpan _nextPanel;

    private void InitializePanels()
    {
        SubscribeLocalEvent<GizmoProgramComponent, Content.Shared.CartridgeLoader.CartridgeUiReadyEvent>(
            (_, _, ev) => RefreshPrograms(ev.Loader));
        SubscribeLocalEvent<GizmoProgramComponent, Content.Shared.CartridgeLoader.CartridgeMessageEvent>(OnProgram);
        SubscribeLocalEvent<GizmoRuntimeComponent, GizmoShortcutEvent>(OnShortcut);
        SubscribeLocalEvent<GizmoPanelComponent, GotUnequippedHandEvent>((Entity<GizmoPanelComponent> panel, ref GotUnequippedHandEvent ev) =>
        {
            if ((panel.Comp.Portable || panel.Comp.FromDisplay) && _scopeUi.IsUiOpen(panel.Owner, GizmoPanelKey.Screen, ev.User))
                _scopeUi.CloseUi(panel.Owner, GizmoPanelKey.Screen, ev.User);
        });
        SubscribeNetworkEvent<GizmoConfigSave>(OnConfigSave);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnPanelUserDetached);
        SubscribeLocalEvent<GizmoPanelComponent, GizmoPanelReady>(OnPanelReady);
        SubscribeLocalEvent<GizmoPanelComponent, GizmoPanelInput>(OnInput);
        SubscribeLocalEvent<GizmoPanelComponent, BoundUIClosedEvent>((uid, _, ev) =>
        {
            CloseViewer(uid, ev.Actor);
            if (_matches.TryGetValue(uid, out var game))
                game.Leave(ev.Actor);
        });
    }

    private void OnPanelUserDetached(PlayerDetachedEvent args)
    {
        RemoveCameraUser(args.Entity);
        _forms.Remove(args.Entity);
        _scopeUi.CloseUserUis<GizmoPanelKey>(args.Entity);
        _scopeUi.CloseUserUis<GizmoScopeKey>(args.Entity);
    }

    private bool Configure(Device device, EntityUid user, EntityUid tool)
    {
        if (!TryComp<ActorComponent>(user, out var actor) || !InReach(user, device) || !_hands.IsHolding(user, tool) ||
            device.Comp.Vm is not { } vm || !TryComp<GizmoCaseComponent>(device, out var body) ||
            device.Comp.Operator != user && !Researcher((device.Owner, body), user) ||
            !Ready(device, "configure", 0.6f))
            return false;
        var snapshot = vm.Settings();
        var ticket = ++_ticket;
        _forms[user] = new ConfigForm(ticket, device.Owner, tool, vm, snapshot, _timing.CurTime + TimeSpan.FromMinutes(5));
        RaiseNetworkEvent(new GizmoConfigSheet(ticket, snapshot, string.Join(", ", body.Denied)), actor.PlayerSession);
        return true;
    }

    private sealed record ConfigForm(int Ticket, EntityUid Device, EntityUid Tool, GizmoInterpreter Vm, GizmoSetting[] Snapshot,
        TimeSpan Until)
    {
        public TimeSpan Next;
    }

    private readonly Dictionary<EntityUid, ConfigForm> _forms = new();
    private int _ticket;
    private TimeSpan _nextFormPrune;

    private void OnConfigSave(GizmoConfigSave msg, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user || !_forms.TryGetValue(user, out var form) ||
            form.Ticket != msg.Ticket || msg.Values is not { Length: <= 24 } || msg.Command is not { Length: <= 120 })
            return;
        var now = _timing.CurTime;
        if (form.Next > now)
        {
            Answer("busy");
            return;
        }
        form.Next = now + TimeSpan.FromSeconds(0.25);
        void Answer(string error, bool close = false)
        {
            if (close)
                _forms.Remove(user);
            RaiseNetworkEvent(new GizmoConfigResult(form.Ticket, error), session.SenderSession);
        }
        if (form.Until < now || !TryComp<GizmoRuntimeComponent>(form.Device, out var live) || live.Vm != form.Vm ||
            !TryComp<GizmoBoardComponent>(live.Board, out var board) || !TryComp<GizmoCaseComponent>(form.Device, out var body) ||
            !InReach(user, form.Device) || !_hands.IsHolding(user, form.Tool) || !_tools.HasQuality(form.Tool, PulseTool) ||
            live.Operator != user && !Researcher((form.Device, body), user) ||
            !form.Snapshot.SequenceEqual(form.Vm.Settings()))
        {
            Answer("stale", true);
            return;
        }

        if (msg.Command != "")
        {
            var pair = msg.Command.Split('=', 2, StringSplitOptions.TrimEntries);
            if (msg.Values.Length != 0 || msg.Reset != 0 || pair.Length != 2 || msg.Command.Any(char.IsControl) ||
                !SetHardware((form.Device, live), user, body, pair[0], pair[1]))
            {
                Answer("command");
                return;
            }
        }
        else
        {
            var error = form.Vm.ApplySettings(form.Snapshot, msg.Values, msg.Reset, board.Parameters);
            if (error != "")
            {
                Answer("field " + error);
                return;
            }
            Dirty(live.Board, board);
        }
        Answer("", true);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} configured {ToPrettyString(form.Device):gizmo}");
        _popup.PopupEntity(Loc.GetString("gizmo-config-ok"), form.Device, user);
    }

    private void InstallDisplay(Device device)
    {
        var live = device.Comp;
        if (HasComp<GizmoPanelComponent>(device) || Comp<GizmoCaseComponent>(device).Deploys != null ||
            !live.Roles.TryGetValue(GizmoPartRole.Display, out var displays) ||
            !displays.Any(name => live.Net.LinkedToProcessor(live.Parts[name])))
            return;

        var panel = AddComp<GizmoPanelComponent>(device);
        panel.Wall = false;
        panel.FromDisplay = true;
        Dirty(device.Owner, panel);
        if (!_scopeUi.HasUi(device.Owner, GizmoPanelKey.Screen))
            _scopeUi.SetUi(device.Owner, GizmoPanelKey.Screen, new InterfaceData("GizmoPanelBoundUserInterface"));
    }

    private bool PanelActive(EntityUid uid) =>
        TryComp<GizmoPanelComponent>(uid, out var panel) &&
        (panel.Mobile || Transform(uid).Anchored && (!panel.Wall || HasComp<WallMountComponent>(uid)));

    private bool PanelAccess(EntityUid tile, EntityUid user)
    {
        if (TerminatingOrDeleted(user) || !TryComp<GizmoPanelComponent>(tile, out var panel))
            return false;
        if (HasComp<Content.Shared.PDA.PdaComponent>(tile))
            return CarriesPda(user, tile);
        if (panel.Portable)
            return _hands.IsHolding(user, tile);
        if (panel.Passenger)
            return TryComp<StrapComponent>(tile, out var strap) && Enumerable.Contains(strap.BuckledEntities, user);
        if (panel.FromDisplay && _container.IsEntityInContainer(tile))
            return Holder(tile) == user;
        return InReach(user, tile);
    }

    private bool HasPanelContent(EntityUid uid) =>
        TryComp<GizmoRuntimeComponent>(uid, out var runtime) && runtime.Layout != null ||
        _itemSlots.GetItemOrNull(uid, "gizmo_game") != null;

    private bool PanelPowered(Device device) =>
        PanelActive(device) && TryComp<GizmoCaseComponent>(device, out var body) && Operational(device, body) &&
        !device.Comp.Tripped && !device.Comp.OutOfPower && !device.Comp.Suspended;

    private bool TileOf(EntityUid tile, Device device)
    {
        if (HasComp<Content.Shared.PDA.PdaComponent>(tile))
            return PdaApplication(tile, device);
        if (!PanelActive(tile) || !PanelPowered(device) || device.Comp.Layout is not { } layout)
            return false;
        if (tile == device.Owner)
            return true;
        if (!Comp<GizmoPanelComponent>(tile).Wall || !Comp<GizmoPanelComponent>(device).Wall)
            return false;
        var part = Transform(tile);
        var origin = Transform(device);
        var delta = part.LocalPosition - origin.LocalPosition;
        return part.GridUid == origin.GridUid && !HasComp<GizmoRuntimeComponent>(tile) &&
            delta.X > -0.1f && delta.X < layout.Width - 0.1f && delta.Y < 0.1f && -delta.Y < layout.Height - 0.1f;
    }

    private Device? Controller(EntityUid tile)
    {
        if (TryComp<GizmoRuntimeComponent>(tile, out var own))
            return (tile, own);
        if (!Comp<GizmoPanelComponent>(tile).Wall)
            return null;
        var xform = Transform(tile);
        if (xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var map))
            return null;
        for (var y = 0; y < 2; y++)
        for (var x = 0; x < 4; x++)
        {
            var coords = xform.Coordinates.Offset(new Vector2(-x, y));
            foreach (var other in _map.GetAnchoredEntities(grid, map, coords))
                if (TryComp<GizmoRuntimeComponent>(other, out var live) && live.Layout != null && TileOf(tile, (other, live)))
                    return (other, live);
        }
        return null;
    }

    private readonly Dictionary<EntityUid, GizmoMatch> _matches = new();

    internal bool CanSeeGamePortrait(EntityUid viewer, string key)
    {
        foreach (var (tile, game) in _matches)
        {
            if (TerminatingOrDeleted(tile) || game.Seats.Count == 0 ||
                !TryComp<GizmoGameCartridgeComponent>(game.Cartridge, out var cart) || !cart.Portraits.Contains(key) ||
                _itemSlots.GetItemOrNull(tile, "gizmo_game") != game.Cartridge)
                continue;
            if (game.Seats.ContainsKey(viewer) && _scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, viewer) && PanelAccess(tile, viewer))
                return true;
            if (TryComp<GizmoPanelComponent>(tile, out var panel) && panel.Face is { } face &&
                (face.Figures?.Any(figure => figure.Image == key) == true || face.Arcade != null) &&
                _interact.InRangeUnobstructed(viewer, tile, 10f))
                return true;
        }
        return false;
    }

    private readonly Dictionary<EntityUid, TimeSpan> _matchCooldown = new();
    private TimeSpan _nextMatch;

    private void OpenPanel(EntityUid tile, EntityUid user, Device? application = null)
    {
        if (_itemSlots.GetItemOrNull(tile, "gizmo_game") is { } cart && TryComp<GizmoGameCartridgeComponent>(cart, out var cartridge))
        {
            if (!PanelActive(tile) || !PanelAccess(tile, user) || _viewers.Keys.Any(k => k.Panel == tile))
                return;
            if (!_matches.TryGetValue(tile, out var game))
            {
                if (_matches.Count >= 8 || _timing.CurTime < _matchCooldown.GetValueOrDefault(tile))
                    return;
                _matchCooldown[tile] = _timing.CurTime + TimeSpan.FromSeconds(2);
                game = new GizmoMatch(cart, cartridge.Source, _proto, ++_revision, _arcadeResources, cartridge.Checkpoint);
                if (game.Failed)
                    return;
                if (game.CustomMap)
                {
                    var blueprint = EnsureComp<GizmoMapSourceComponent>(tile);
                    blueprint.Source = game.PanelSource;
                    blueprint.Revision = game.Revision;
                    Dirty(tile, blueprint);
                }
                _matches[tile] = game;
            }
            if (game.Cartridge != cart || game.Seats.Count >= 8 || game.Seats.ContainsKey(user))
                return;
            _scopeUi.OpenUi(tile, GizmoPanelKey.Screen, user);
            if (_scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user))
                game.Seats[user] = !game.Seats.ContainsValue(1) ? 1 : !game.SinglePlayer && !game.Seats.ContainsValue(2) ? 2 : 0;
            return;
        }
        if (!PanelActive(tile) || !PanelAccess(tile, user) || _viewers.Count >= 128 ||
            _viewers.ContainsKey((tile, user)) || (application ?? Controller(tile)) is not { } device ||
            !TileOf(tile, device) || device.Comp.Layout is not { } layout ||
            _viewers.Any(pair => pair.Value.Device.Owner == device.Owner && pair.Key.User == user))
            return;
        var other = _viewers.Values.Count(v => v.Device.Owner == device.Owner);
        if (other >= 8 || other > 0 && layout.Mode == "exclusive")
            return;
        _scopeUi.OpenUi(tile, GizmoPanelKey.Screen, user);
        if (!_scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user))
            return;
        _viewers[(tile, user)] = new Viewer(device, ++_revision)
        {
            Locked = other > 0 && layout.Mode == "observe",
        };
    }

    private void OnPanelReady(Entity<GizmoPanelComponent> panel, ref GizmoPanelReady ev)
    {
        if (!_viewers.TryGetValue((panel.Owner, ev.Actor), out var viewer) || viewer.Ready)
            return;

        viewer.Ready = true;
        viewer.NextRefresh = TimeSpan.Zero;
        Interaction(viewer.Device, "use", ev.Actor);
        _nextPanel = TimeSpan.Zero;
    }

    private static string PanelValue(GizmoRuntimeComponent live, string name)
    {
        var value = live.Fields.GetValueOrDefault(name) ?? live.Vm?.Variables.GetValueOrDefault(name).ToString() ?? "";
        if (value.Length > 96)
            value = value[..96];
        return GizmoLayout.PlainText(value) ? value : "?";
    }

    private void OnInput(Entity<GizmoPanelComponent> panel, ref GizmoPanelInput ev)
    {
        var user = ev.Actor;
        if (_matches.TryGetValue(panel.Owner, out var match))
        {
            if (ev.Revision != match.Revision || ev.Value is not { Length: <= 80 } || ev.Id is not { Length: > 0 and <= 26 } ||
                !PanelActive(panel.Owner) || !PanelAccess(panel.Owner, user) ||
                !_scopeUi.IsUiOpen(panel.Owner, GizmoPanelKey.Screen, user))
                return;
            if (ev.Id[0] is '@' or '!')
                match.Input(user, ev.Id, ev.Value, _timing.CurTime);
            else if (ev.Value is "up" or "down" && ev.Id.Length <= 9)
                match.Key(user, ev.Id, ev.Value == "down", _timing.CurTime);
            return;
        }
        if (!_viewers.TryGetValue((panel.Owner, user), out var viewer) || !viewer.Ready || viewer.Locked || ev.Revision != viewer.Revision ||
            ev.Id is not { Length: > 0 and <= 24 } || ev.Value is not { Length: <= 80 } ||
            !PanelActive(panel) || !PanelAccess(panel, user) ||
            !_scopeUi.IsUiOpen(panel.Owner, GizmoPanelKey.Screen, user) ||
            !TryComp<GizmoRuntimeComponent>(viewer.Device.Owner, out var live) || !TileOf(panel, viewer.Device) || live != viewer.Device.Comp || live.Layout is not { } layout ||
            !layout.Inputs.TryGetValue(ev.Id, out var input) ||
            input.Page != "" && input.Page != (layout.Mode == "personal" ? viewer.Page : live.PanelPage))
            return;
        var text = ev.Value;
        var device = viewer.Device;
        if (!Permitted(device, user, input.Access) || !_panelBlocker.CanInteract(user, panel.Owner) ||
            !input.VisibleFor(name => ViewerValue(viewer, name)))
            return;
        if (input.Kind == "pilot")
        {
            if (!ev.Cancelled)
                PilotInput(panel.Owner, viewer, user, input, text);
            return;
        }
        if (viewer.NextInput > _timing.CurTime)
            return;
        viewer.NextInput = _timing.CurTime + TimeSpan.FromSeconds(0.15);
        if (input.Kind == "verb" || (ev.Cancelled
                ? input.Kind != "dialog" || text != "" || !input.VisibleFor(name => ViewerValue(viewer, name))
                : !input.Accepts(text, name => ViewerValue(viewer, name))))
            return;
        if (input.Kind == "drop" && !layout.Elements.Any(n => n.Kind == "drag" && n.Id == text &&
            (n.Page == "" || n.Page == (layout.Mode == "personal" ? viewer.Page : live.PanelPage)) &&
            Permitted(device, user, n.Access) && n.VisibleFor(key => ViewerValue(viewer, key))))
            return;
        if (input.Kind == "slot")
        {
            if (HasComp<Content.Shared.PDA.PdaComponent>(panel.Owner) || !TransferSlot(device, user, input, text))
                return;
            text = text == "" ? "insert" : "remove";
        }
        PanelClick(device, user, ev.Id, text, ev.Cancelled);
    }

    private void UpdateMatches(TimeSpan now)
    {
        if (now < _nextMatch || _matches.Count == 0 && _matchCooldown.Count == 0)
            return;
        _nextMatch = now + TimeSpan.FromSeconds(0.1);
        foreach (var (uid, time) in _matchCooldown.ToArray())
            if (now >= time)
                _matchCooldown.Remove(uid);
        foreach (var (tile, game) in _matches.ToArray())
        {
            var valid = !TerminatingOrDeleted(tile) && PanelActive(tile) && !game.Failed &&
                _itemSlots.GetItemOrNull(tile, "gizmo_game") == game.Cartridge;
            foreach (var user in game.Seats.Keys.ToArray())
            {
                if (valid && !TerminatingOrDeleted(user) && PanelAccess(tile, user) &&
                    _scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user))
                    continue;
                if (!TerminatingOrDeleted(tile) && !TerminatingOrDeleted(user))
                    _scopeUi.CloseUi(tile, GizmoPanelKey.Screen, user);
                game.Leave(user);
            }
            if (valid && game.Seats.Count == 0 && _matchCooldown.ContainsKey(tile) && Comp<GizmoPanelComponent>(tile).Portable)
                continue;
            if (game.Seats.Count == 0 || !TryComp<GizmoGameCartridgeComponent>(game.Cartridge, out var cart))
            {
                _matches.Remove(tile);
                if (game.CustomMap && !TerminatingOrDeleted(tile))
                    RemComp<GizmoMapSourceComponent>(tile);
                if (TryComp<GizmoPanelComponent>(tile, out var panel) && !TerminatingOrDeleted(tile))
                    PublishFace(tile, panel, null);
                continue;
            }
            if (game.SinglePlayer && !game.Seats.ContainsValue(1))
                game.Seats[game.Seats.Keys.First()] = 1;
            game.Advance();
            if (cart.Source == game.Source && game.Progress != null)
                cart.Checkpoint = game.Progress;
            var view = game.Snapshot(0, cart.BestScore);
            var display = Comp<GizmoPanelComponent>(tile);
            if (!display.Mobile)
            {
                var (width, height) = ScreenSize(tile);
                PublishFace(tile, display, game.HudFace(width, height) ?? GizmoWallFace.Game(view, width, height));
            }
            if (cart.BestSource != game.Source)
            {
                cart.BestSource = game.Source;
                cart.BestScore = 0;
            }
            if (game.Ended)
                cart.BestScore = Math.Max(cart.BestScore, game.Score);
            foreach (var (user, seat) in game.Seats)
                _scopeUi.ServerSendUiMessage(tile, GizmoPanelKey.Screen, game.Snapshot(seat, cart.BestScore), user);
        }
    }

    private void UpdatePanels(TimeSpan now)
    {
        if (_forms.Count > 0 && now >= _nextFormPrune)
        {
            _nextFormPrune = now + TimeSpan.FromSeconds(15);
            foreach (var (uid, form) in _forms)
                if (now > form.Until || TerminatingOrDeleted(uid) ||
                    !TryComp<GizmoRuntimeComponent>(form.Device, out var current) || current.Vm != form.Vm)
                    _forms.Remove(uid);
        }
        UpdateMatches(now);
        RefreshWallFaces(now);
        UpdateRemotes(now);
        if (_viewers.Count == 0 || now < _nextPanel)
            return;
        _nextPanel = now + TimeSpan.FromSeconds(0.15);
        foreach (var ((uid, user), view) in _viewers.ToArray())
        {
            if (TerminatingOrDeleted(uid) || !TryComp<GizmoRuntimeComponent>(view.Device.Owner, out var live) || !TileOf(uid, view.Device) || live != view.Device.Comp || live.Layout is not { } layout ||
                TerminatingOrDeleted(user) || !PanelActive(uid) || !PanelAccess(uid, user) ||
                !_scopeUi.IsUiOpen(uid, GizmoPanelKey.Screen, user))
            {
                CloseViewer(uid, user);
                if (!TerminatingOrDeleted(uid) && !TerminatingOrDeleted(user))
                    _scopeUi.CloseUi(uid, GizmoPanelKey.Screen, user);
                continue;
            }
            if (view.Locked && !_viewers.Values.Any(v => v.Device.Owner == view.Device.Owner && !v.Locked))
            {
                view.Locked = false;
                view.Sent = false;
                view.Revision = ++_revision;
            }
            if (now < view.NextRefresh)
                continue;
            if (!view.Ready)
            {
                view.NextRefresh = now + TimeSpan.FromSeconds(0.5);
                if (++view.Probes > 12)
                    _scopeUi.CloseUi(uid, GizmoPanelKey.Screen, user);
                else
                    _scopeUi.ServerSendUiMessage(uid, GizmoPanelKey.Screen, new GizmoPanelReady(), user);
                continue;
            }
            view.NextRefresh = now + TimeSpan.FromSeconds(live.Hardware.Contains("GraphicsCpu") ? 0.15 : 0.3);
            var page = layout.Mode == "personal" ? view.Page : live.PanelPage;
            var updated = page != view.LastPage || !view.Sent;
            updated |= UpdateViewer(view, user, layout, uid);
            if (!updated)
                continue;
            _scopeUi.ServerSendUiMessage(uid, GizmoPanelKey.Screen,
                new GizmoPanelView(view.Sent ? "" : Comp<GizmoBoardComponent>(live.Board).Interface, page,
                    new(view.Last), view.Locked, view.Revision), user);
            view.LastPage = page;
            view.Sent = true;
        }
    }
}
