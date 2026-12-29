// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Key = Robust.Client.Input.Keyboard.Key;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoGameBoard
{
    private UIBox2 _topRect;
    private (int X, int Y, bool Remove)? _painted;
    private int _paintTick = -1;
    private (int X, int Y, bool Add)? _anchor;
    private bool _painting;
    private bool _removing;

    private Vector2 MousePx => (UserInterfaceManager.MousePositionScaled.Position - GlobalPosition) * UIScale;

    private bool PickBoard(Vector2 point, out int x, out int y)
    {
        x = y = 0;
        if (_arcadeState?.Top is not { } view || _topRect.Width <= 0 || !_topRect.Contains(point))
            return false;
        return view.Pick((point.X - _topRect.Left) / _topRect.Width, (point.Y - _topRect.Top) / _topRect.Height,
            out x, out y) && _arcadeScreen?.Level.Top?.At(x, y) >= 0;
    }

    private void BoardCommand(string command, string value)
    {
        if (_arcadeState is not { Status: 0, Top: not null } frame || _paused || _over)
            return;
        if (_localGame != null)
            _localGame.BoardInput(frame.Stage, command, value);
        else
            HudController?.Invoke("@" + frame.Stage.ToString("x") + "#" + command, value);
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        if (_arcadeState?.Top == null || !_topRect.Contains(args.RelativePixelPosition))
            return;
        args.Handle();
        GrabKeyboardFocus();
        BoardCommand(args.Delta.Y > 0 ? "in" : "out", "");
    }

    private void BeginStroke(GUIBoundKeyEventArgs args)
    {
        if (_arcadeState?.Top == null || args.Function != EngineKeyFunctions.UIClick &&
            args.Function != EngineKeyFunctions.UIRightClick || !PickBoard(args.RelativePixelPosition, out var x, out var y))
            return;
        var input = IoCManager.Resolve<IInputManager>();
        if (_arcadeScreen?.Level.Top is { Squad: true } plan && !(plan.Construction && input.IsKeyDown(Key.B)))
        {
            _painting = false;
            _anchor = null;
            if (args.Function == EngineKeyFunctions.UIRightClick)
                BoardCommand("go", $"{x},{y}");
            else
                _anchor = (x, y, input.IsKeyDown(Key.Shift));
            return;
        }
        _painting = true;
        _removing = args.Function == EngineKeyFunctions.UIRightClick;
        _painted = (x, y, _removing);
        _paintTick = _arcadeState.Tick;
        BoardCommand(_removing ? "del" : "add", $"{x},{y}");
    }

    private void EndSelection(Vector2 point)
    {
        if (_anchor is not { } start)
            return;
        _anchor = null;
        if (PickBoard(point, out var x, out var y))
            BoardCommand(start.Add ? "plus" : "box", $"{start.X},{start.Y},{x},{y}");
    }

    private void TopPointer(IInputManager input)
    {
        if (_anchor.HasValue && !input.IsKeyDown(Key.MouseLeft))
            EndSelection(MousePx);
        if (!_painting)
            return;
        if (!input.IsKeyDown(_removing ? Key.MouseRight : Key.MouseLeft))
        {
            _painting = false;
            return;
        }
        if (_paintTick == _arcadeState!.Tick || !PickBoard(MousePx, out var x, out var y) || _painted == (x, y, _removing))
            return;
        var last = _painted;
        if (last.HasValue)
        {
            var dx = x - last.Value.X;
            var dy = y - last.Value.Y;
            if (Math.Abs(dx) >= Math.Abs(dy))
            {
                x = last.Value.X + Math.Sign(dx);
                y = last.Value.Y;
            }
            else
            {
                x = last.Value.X;
                y = last.Value.Y + Math.Sign(dy);
            }
        }
        _painted = (x, y, _removing);
        _paintTick = _arcadeState.Tick;
        BoardCommand(_removing ? "del" : "add", $"{x},{y}");
    }

    private static string BoardStatus(GizmoTopView view, GizmoTopPlan plan)
    {
        if (plan.Squad && (!plan.Construction || !IoCManager.Resolve<IInputManager>().IsKeyDown(Key.B)))
            return Loc.GetString("gizmo-top-selected", ("count", view.Selected));
        var part = plan.Parts[view.Tool - 1];
        var direction = view.Direction switch { 0 => ">", 1 => "v", 2 => "<", _ => "^" };
        return $"{part.Name} {direction}  [{part.Cost}]    $ {view.Funds}    {view.Count}/{GizmoTopPlan.Limit}";
    }

    private void DrawBoardCursor(DrawingHandleScreen h, GizmoTopView view, GizmoTopPlan plan)
    {
        var scale = _topRect.Width / 320;
        if (_hud != null && scale >= 1.2f)
        {
            var font = PdaArcadeArt.Font(10);
            var label = _arcadeState?.Scenario?.Message is { Length: > 0 } note
                ? note : BoardStatus(view, plan);
            var pos = new Vector2(_topRect.Left + 4, _topRect.Top + 2);
            h.DrawRect(new UIBox2(pos.X - 4, pos.Y - 2, pos.X + h.GetDimensions(font, label, 1).X + 6,
                pos.Y + font.GetLineHeight(1) + 2), new Color(0.03f, 0.06f, 0.09f, 0.88f));
            h.DrawString(font, pos, label, Color.FromHex("#85f3cb"));
        }
        if (!PickBoard(MousePx, out var x, out var y))
            return;
        var col = x - view.Left;
        var row = y - view.Top;
        var tile = view.Tiles[row * view.Columns + col];
        var kind = (tile >> 3) & 31;
        var part = plan.Parts[view.Tool - 1];
        var squad = plan.Squad && (!plan.Construction || !IoCManager.Resolve<IInputManager>().IsKeyDown(Key.B));
        var ok = squad || tile < GizmoTopView.Memory && (kind == view.Tool || kind == 0 && plan.Allowed(tile & 7, view.Tool) &&
            view.Funds >= part.Cost && view.Count < GizmoTopPlan.Limit);
        var color = Color.FromHex(ok ? "#90ffcd" : "#ff8760");
        var left = _topRect.Left + (col * view.Size + view.OffsetX) * scale;
        var top = _topRect.Top + (row * view.Size + view.OffsetY) * scale;
        var size = view.Size * scale;
        var box = new UIBox2(left, top, left + size, top + size);
        if (_anchor is { } start && view.Contains(start.X, start.Y))
        {
            var ax = left + (start.X - x) * size;
            var ay = top + (start.Y - y) * size;
            box = new UIBox2(Math.Min(left, ax), Math.Min(top, ay), Math.Max(left, ax) + size, Math.Max(top, ay) + size);
        }
        h.DrawRect(box, color.WithAlpha(0.17f));
        h.DrawRect(box, color, false);
        if (squad || _anchor.HasValue)
            return;
        var dir = view.Direction switch { 0 => Vector2.UnitX, 1 => Vector2.UnitY, 2 => -Vector2.UnitX, _ => -Vector2.UnitY };
        var side = new Vector2(-dir.Y, dir.X);
        var center = new Vector2(left, top) + new Vector2(size / 2);
        var tip = center + dir * (size * 0.38f);
        h.DrawLine(center - side * size * 0.22f, tip, color);
        h.DrawLine(center + side * size * 0.22f, tip, color);
    }
}
