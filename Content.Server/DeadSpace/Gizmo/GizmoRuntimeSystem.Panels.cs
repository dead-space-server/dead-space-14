// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Wall;
using Robust.Shared.Player;
using Robust.Shared.Map.Components;
using System.Numerics;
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
        public TimeSpan NextRefresh;
        public string LastPage = "";
        public Dictionary<string, string> Last = new();
        public bool Sent;
    }

    private int _revision;
    private readonly Dictionary<(EntityUid Panel, EntityUid User), Viewer> _viewers = new();
    private TimeSpan _nextPanel;

    private void InitializePanels()
    {
        SubscribeLocalEvent<GizmoPanelComponent, GizmoPanelInput>(OnInput);
        SubscribeLocalEvent<GizmoPanelComponent, BoundUIClosedEvent>((uid, _, ev) =>
        {
            _viewers.Remove((uid, ev.Actor));
            if (_matches.TryGetValue(uid, out var game))
                game.Leave(ev.Actor);
        });
    }

    private bool Configure(Device device, EntityUid user, EntityUid tool)
    {
        if (!TryComp<ActorComponent>(user, out var actor) || !InReach(user, device) || !_hands.IsHolding(user, tool) ||
            device.Comp.Vm is not { } vm || !TryComp<GizmoCaseComponent>(device, out var body) ||
            device.Comp.Operator != user && !Researcher((device.Owner, body), user) ||
            !Ready(device, "configure", 0.6f))
            return false;
        var hint = string.Join("\n", vm.Config.Select(k => $"{k} = {vm.Variables.GetValueOrDefault(k)}"));
        hint += "\n" + Loc.GetString("gizmo-access-help") + "\n" + string.Join(", ", body.Denied);
        _dialog.OpenDialog<string>(actor.PlayerSession, Loc.GetString("gizmo-config"), hint, text =>
        {
            if (text.Length > 120 || !TryComp<GizmoRuntimeComponent>(device, out var live) || live != device.Comp ||
                live.Vm != vm || !InReach(user, device) || !_hands.IsHolding(user, tool) || !_tools.HasQuality(tool, PulseTool) ||
                live.Operator != user && !Researcher((device.Owner, body), user))
                return;
            var pair = text.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2)
                return;
            if (!SetHardware(device, user, body, pair[0], pair[1]))
            {
                if (!vm.SetConfig(pair[0], pair[1]))
                    return;
                Comp<GizmoBoardComponent>(live.Board).Parameters[pair[0]] = pair[1];
            }
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} configured {pair[0]} on {ToPrettyString(device):gizmo}");
            _popup.PopupEntity(Loc.GetString("gizmo-config-ok"), device, user);
        }, () => {});
        return true;
    }

    private bool PanelActive(EntityUid uid) => Transform(uid).Anchored &&
        TryComp<GizmoPanelComponent>(uid, out var panel) && (!panel.Wall || HasComp<WallMountComponent>(uid));

    private bool TileOf(EntityUid tile, Device device)
    {
        if (!PanelActive(tile) || !PanelActive(device) || device.Comp.Layout is not { } layout ||
            device.Comp.Tripped || device.Comp.OutOfPower || device.Comp.Suspended)
            return false;
        if (tile == device.Owner)
            return true;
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
    private readonly Dictionary<EntityUid, TimeSpan> _matchCooldown = new();
    private TimeSpan _nextMatch;

    private void OpenPanel(EntityUid tile, EntityUid user)
    {
        if (_itemSlots.GetItemOrNull(tile, "gizmo_game") is { } cart && TryComp<GizmoGameCartridgeComponent>(cart, out var cartridge))
        {
            if (!PanelActive(tile) || !InReach(user, tile) || _viewers.Keys.Any(k => k.Panel == tile))
                return;
            if (!_matches.TryGetValue(tile, out var game))
            {
                if (_matches.Count >= 8 || _timing.CurTime < _matchCooldown.GetValueOrDefault(tile))
                    return;
                _matchCooldown[tile] = _timing.CurTime + TimeSpan.FromSeconds(2);
                game = new GizmoMatch(cart, cartridge.Source, _proto, ++_revision);
                if (game.Failed)
                    return;
                _matches[tile] = game;
            }
            if (game.Seats.Count >= 8 || game.Seats.ContainsKey(user))
                return;
            _scopeUi.OpenUi(tile, GizmoPanelKey.Screen, user);
            if (_scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user))
                game.Seats[user] = !game.Seats.ContainsValue(1) ? 1 : !game.Seats.ContainsValue(2) ? 2 : 0;
            return;
        }
        if (!PanelActive(tile) || !InReach(user, tile) || _viewers.Count >= 128 ||
            _viewers.ContainsKey((tile, user)) || Controller(tile) is not { } device ||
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
            if (ev.Revision == match.Revision && ev.Value is "up" or "down" && ev.Id is { Length: <= 5 } &&
                PanelActive(panel.Owner) && InReach(user, panel.Owner) &&
                _scopeUi.IsUiOpen(panel.Owner, GizmoPanelKey.Screen, user))
                match.Key(user, ev.Id, ev.Value == "down", _timing.CurTime);
            return;
        }
        if (!_viewers.TryGetValue((panel.Owner, user), out var viewer) || viewer.Locked || ev.Revision != viewer.Revision ||
            ev.Id is not { Length: > 0 and <= 24 } || ev.Value is not { Length: <= 80 } ||
            viewer.NextInput > _timing.CurTime || !PanelActive(panel) || !InReach(user, panel) ||
            !_scopeUi.IsUiOpen(panel.Owner, GizmoPanelKey.Screen, user) ||
            !TryComp<GizmoRuntimeComponent>(viewer.Device.Owner, out var live) || !TileOf(panel, viewer.Device) || live != viewer.Device.Comp || live.Layout is not { } layout ||
            !layout.Inputs.TryGetValue(ev.Id, out var input) ||
            input.Page != "" && input.Page != (layout.Mode == "personal" ? viewer.Page : live.PanelPage))
            return;
        viewer.NextInput = _timing.CurTime + TimeSpan.FromSeconds(0.15);
        var text = ev.Value;
        if (!input.Accepts(text, name => PanelValue(live, name)))
            return;
        live.PanelInput = text;
        live.PanelUser = user;
        try
        {
            Fire(viewer.Device, GizmoEventKind.Click, ev.Id);
        }
        finally
        {
            live.PanelUser = null;
            live.PanelInput = "";
        }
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
                if (valid && !TerminatingOrDeleted(user) && InReach(user, tile) &&
                    _scopeUi.IsUiOpen(tile, GizmoPanelKey.Screen, user))
                    continue;
                if (!TerminatingOrDeleted(tile) && !TerminatingOrDeleted(user))
                    _scopeUi.CloseUi(tile, GizmoPanelKey.Screen, user);
                game.Leave(user);
            }
            if (game.Seats.Count == 0 || !TryComp<GizmoGameCartridgeComponent>(game.Cartridge, out var cart))
            {
                _matches.Remove(tile);
                if (TryComp<GizmoPanelComponent>(tile, out var panel) && !TerminatingOrDeleted(tile))
                    PublishFace(tile, panel, null);
                continue;
            }
            game.Advance();
            var view = game.Snapshot(0, cart.BestScore);
            var (width, height) = ScreenSize(tile);
            PublishFace(tile, Comp<GizmoPanelComponent>(tile), GizmoWallFace.Game(view, width, height));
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
        UpdateMatches(now);
        RefreshWallFaces(now);
        if (_viewers.Count == 0 || now < _nextPanel)
            return;
        _nextPanel = now + TimeSpan.FromSeconds(0.15);
        foreach (var ((uid, user), view) in _viewers.ToArray())
        {
            if (TerminatingOrDeleted(uid) || !TryComp<GizmoRuntimeComponent>(view.Device.Owner, out var live) || !TileOf(uid, view.Device) || live != view.Device.Comp || live.Layout is not { } layout ||
                TerminatingOrDeleted(user) || !PanelActive(uid) || !InReach(user, uid) ||
                !_scopeUi.IsUiOpen(uid, GizmoPanelKey.Screen, user))
            {
                _viewers.Remove((uid, user));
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
            view.NextRefresh = now + TimeSpan.FromSeconds(live.Hardware.Contains("GraphicsCpu") ? 0.15 : 0.3);
            var page = layout.Mode == "personal" ? view.Page : live.PanelPage;
            var updated = page != view.LastPage || !view.Sent;
            foreach (var name in layout.Bindings)
            {
                var value = PanelValue(live, name);
                if (view.Last.GetValueOrDefault(name) == value)
                    continue;
                view.Last[name] = value;
                updated = true;
            }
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
