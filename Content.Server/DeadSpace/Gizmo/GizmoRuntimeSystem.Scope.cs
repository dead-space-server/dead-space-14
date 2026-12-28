// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Server.GameObjects;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Case = Robust.Shared.GameObjects.Entity<Content.Shared.DeadSpace.Gizmo.Components.GizmoCaseComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private UserInterfaceSystem _scopeUi = default!;
    private readonly Dictionary<EntityUid, (EntityUid User, Device Device)> _scopes = new();
    private TimeSpan _nextScope;

    private void InitializeScope()
    {
        SubscribeLocalEvent<GizmoScopeComponent, GizmoScopeCommand>(OnScopeCommand);
        SubscribeLocalEvent<GizmoScopeComponent, BoundUIClosedEvent>(OnScopeClosed);
        SubscribeLocalEvent<GizmoScopeComponent, ComponentShutdown>((uid, _, _) => DetachScope(uid));
    }

    private bool MayInspect(Case body, EntityUid scope, EntityUid user, GizmoRuntimeComponent runtime)
    {
        return !TerminatingOrDeleted(user) && !TerminatingOrDeleted(scope) &&
            _hands.IsHolding(user, scope) && InReach(user, body) &&
            (runtime.Operator == user || _caseAccess.IsOpenFor(body.Comp, user) || Researcher(body, user)) &&
            TryComp<GizmoBoardComponent>(runtime.Board, out var board) &&
            board.Source.Length <= GizmoGameCartridgeComponent.MaxSource &&
            (!board.Harmful && !GizmoSafety.Restricted(board.Source) || _caseAccess.IsOpenFor(body.Comp, user));
    }

    private void ConnectScope(Case body, EntityUid scope, EntityUid user)
    {
        if (!TryComp<GizmoRuntimeComponent>(body, out var runtime) || runtime.Vm == null)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-scope-empty"), body, user);
            return;
        }
        if (!MayInspect(body, scope, user, runtime) || runtime.DebugScope is { } other && other != scope)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-scope-locked"), body, user);
            return;
        }
        DetachScope(scope);
        runtime.DebugScope = scope;
        _scopes[scope] = (user, (body.Owner, runtime));
        _scopeUi.OpenUi(scope, GizmoScopeKey.Monitor, user);
        _nextScope = TimeSpan.Zero;
    }

    private void OnScopeCommand(Entity<GizmoScopeComponent> scope, ref GizmoScopeCommand msg)
    {
        if (!_scopes.TryGetValue(scope, out var link) || link.User != msg.Actor ||
            !TryComp<GizmoCaseComponent>(link.Device, out var body) ||
            !MayInspect((link.Device.Owner, body), scope, msg.Actor, link.Device.Comp))
            return;
        var r = link.Device.Comp;
        r.DebugPaused = msg.Step || !r.DebugPaused;
        r.DebugStep = msg.Step;
        if (r.DebugPaused)
            _steering.Unregister(link.Device.Owner);
        _nextScope = TimeSpan.Zero;
    }

    private void OnScopeClosed(Entity<GizmoScopeComponent> scope, ref BoundUIClosedEvent args)
    {
        if (args.UiKey is GizmoScopeKey.Monitor && _scopes.TryGetValue(scope, out var link) && link.User == args.Actor)
            DetachScope(scope);
    }

    private void DetachScope(EntityUid scope)
    {
        if (!_scopes.Remove(scope, out var link))
            return;
        var r = link.Device.Comp;
        r.DebugScope = null;
        r.DebugPaused = r.DebugStep = false;
    }

    private void UpdateScopes(TimeSpan now)
    {
        if (_scopes.Count == 0 || now < _nextScope)
            return;
        _nextScope = now + TimeSpan.FromSeconds(0.4);
        foreach (var (scope, (user, device)) in _scopes.ToArray())
        {
            if (!TryComp<GizmoRuntimeComponent>(device, out var r) || r != device.Comp || r.Vm is not { } vm ||
                !TryComp<GizmoCaseComponent>(device, out var body) ||
                !_scopeUi.IsUiOpen(scope, GizmoScopeKey.Monitor, user) || !MayInspect((device.Owner, body), scope, user, r))
            {
                DetachScope(scope);
                if (!TerminatingOrDeleted(scope))
                    _scopeUi.CloseUi(scope, GizmoScopeKey.Monitor, user);
                continue;
            }

            var source = Comp<GizmoBoardComponent>(r.Board).Source;
            var variables = vm.Variables.Select(p => $"{p.Key} = {p.Value}");
            if (vm.LastLocals is { } locals)
                variables = locals.Select(p => $"• {p.Key} = {p.Value}").Concat(variables);
            var pins = r.Parts.Select(p => $"{p.Key}  {(r.Net.Powered[p.Value] ? "ON" : "0V")}  {r.Inputs.GetValueOrDefault(p.Key):0.##}");
            var frame = new GizmoScopeFrame(source, vm.Trace.Select(p => p.Line).ToArray(),
                vm.Trace.Select(p => p.Function).ToArray(), r.LastEvent, variables.Take(32).Select(s => s.Length > 90 ? s[..90] : s).ToArray(),
                pins.ToArray(), r.LastError, r.DebugPaused, r.Budget)
            {
                Photograph = Restricted(device.Owner, "people") ? [] : ScopePhoto(r.Photograph),
                MapRows = r.KnownTiles.Count == 0 ? [] : Enumerable.Range(-4, 9).Select(y =>
                    string.Concat(Enumerable.Range(-8, 17).Select(x =>
                    {
                        var tile = r.LastTile + new Robust.Shared.Maths.Vector2i(x, -y);
                        return x == 0 && y == 0 ? "◆" : r.Rooms.ContainsKey(tile) ? "▣" :
                            r.TileHistory.Contains(tile) ? "●" : r.KnownTiles.Contains(tile) ? "■" : "·";
                    }))).ToArray(),
                Costs = new(vm.Costs),
                Profile = vm.FunctionCosts.OrderByDescending(p => p.Value).Take(16).Select(p => $"{p.Key}  {p.Value} ops")
                    .Concat(vm.Reads.OrderByDescending(p => p.Value).Take(32).Select(p => $"{p.Key}  {p.Value / vm.ProfileSeconds:F2} Hz")).ToArray(),
                Heat = new(vm.Heat), Capacity = vm.Capacity, Dropped = r.Dropped, Memory = vm.Variables.Count,
            };
            _scopeUi.ServerSendUiMessage(scope, GizmoScopeKey.Monitor, frame, user);
        }
    }
}
