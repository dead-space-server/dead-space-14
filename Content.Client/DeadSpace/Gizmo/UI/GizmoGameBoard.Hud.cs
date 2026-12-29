// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoGameBoard
{
    public Action<string, string>? HudController;
    private GizmoWidgetPane? _pane;
    private GizmoGameHud? _hud;
    private string[]? _readings;
    private bool _locked;
    private byte _hudStage;
    private int _hudRevision = -1;
    private GizmoMatchView? _pendingHud;
    private bool _dirtyHud;

    private void UpdateHud()
    {
        if (_pendingHud is { } view)
        {
            var stage = view.Arcade?.Stage ?? 0;
            var hud = _hud;
            if (view.Arcade != null)
            {
                if (_arcadeScreen?.Level.Stage != stage || _arcadeScreen.Revision != view.Arcade.Revision ||
                    _arcadeScreen.Level.Map != view.Arcade.Map)
                    return;
                hud = _arcadeScreen.Level.Scenario?.Hud;
            }
            else if (view.Hud == null)
                hud = null;
            else if (_hudRevision != view.Revision || hud == null)
            {
                if (!IoCManager.Resolve<IEntityManager>().TryGetComponent<GizmoMapSourceComponent>(Panel, out var map) ||
                    map.Revision != view.Revision)
                    return;
                hud = new GizmoGameHud(map.Source, 0);
            }
            _pendingHud = null;
            _hudRevision = view.Revision;
            SetHud(hud, view.Hud ?? view.Arcade?.Scenario?.Readings, stage, view.Over || view.Seat != 1);
        }
        else if (_localGame != null && _arcadeState is { } local)
            SetHud(_localGame.Level.At(local.Stage)?.Scenario?.Hud, local.Scenario?.Readings, local.Stage, _localGame.Ended);
        else if (_dirtyHud && _vm != null && _hud != null)
        {
            _dirtyHud = false;
            SetHud(_hud, _hud.Values(_vm, _score), 0, _over);
        }
    }

    private void SetHud(GizmoGameHud? hud, string[]? values = null, byte stage = 0, bool locked = false)
    {
        if (_hud != hud || _hudStage != stage)
        {
            if (_pane != null)
                RemoveChild(_pane);
            _pane = null;
            _readings = null;
            _hudStage = stage;
            _hud = hud;
        }
        if (hud == null || values == null || hud.Fields.Length != values.Length ||
            _locked == locked && _readings != null && (_readings == values || _readings.SequenceEqual(values)))
            return;
        _locked = locked;
        _readings = values;
        var initial = _pane == null;
        if (_pane == null)
        {
            _pane = new GizmoWidgetPane { HScrollEnabled = false, ReturnMeasure = true };
            _pane.Send += OnHudInput;
            AddChild(_pane);
        }
        var bindings = new Dictionary<string, string>();
        for (var i = 0; i < values.Length; i++)
            bindings[hud.Fields[i]] = values[i];
        _pane.Display(new GizmoPanelView(initial ? hud.Text : "", "", bindings, locked, stage), hud.Layout);
    }

    private void OnHudInput(GizmoPanelInput msg)
    {
        if (_locked || _hud == null || _readings == null || _over || _paused)
            return;
        if (HudController != null)
            HudController("@" + _hudStage.ToString("x") + msg.Id, msg.Value);
        else if (_localGame != null)
            _localGame.Click(_hudStage, msg.Id, msg.Value);
        else if (_vm != null && _hud.Input(_vm, msg.Id, msg.Value, _readings))
        {
            _fault = _vm.Fire(GizmoEventKind.Click, msg.Id, 1200)?.ToString() ?? "";
            _dirtyHud = true;
        }
        GrabKeyboardFocus();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        _pane?.Measure(availableSize);
        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        if (_pane != null)
        {
            var dock = _hud?.Layout.Dock;
            var height = dock == "full" ? finalSize.Y : MathF.Min(finalSize.Y * 0.46f, _pane.DesiredSize.Y);
            if (dock == "full")
                _pane.FitBoard(height);
            var y = dock == "bottom" ? finalSize.Y - height : 0;
            _pane.Arrange(new UIBox2(0, y, finalSize.X, y + height));
        }
        return finalSize;
    }
}
