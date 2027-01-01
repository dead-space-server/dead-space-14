// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoTopCanvas : Control
{
    private sealed record Draft(GizmoTopPlan.Cell[] Cells, int W, int H, int X, int Y, int Zoom);
    private readonly List<Draft> _undo = new();
    private readonly List<Draft> _redo = new();
    private readonly GizmoArcadeLevel _level;
    private readonly string _suffix;
    private readonly GizmoArcadeFrame _initial;
    private GizmoArcadeFrame? _frame;
    private GizmoArcadeTexture? _texture;
    private int _revision;
    private Draft _draft;
    private int _x;
    private int _y;
    private int _zoom;
    private UIBox2 _bounds;
    private bool _painting;
    private bool _remove;
    private bool _saveUndo;
    private Vector2? _drag;
    private int _hoverX;
    private int _hoverY;
    private string? _source;
    private int _last = -1;
    public GizmoTopPlan Plan => _level.Top!;
    public int Layer;
    public int Brush;
    public int Direction;
    public bool Pan;
    public bool OnlyLayer;
    public int Columns => _draft.W;
    public int Rows => _draft.H;
    public Action? Changed;
    public Action<string>? Hover;
    public Action? Invalid;
    public string Source => _source ??= Plan.Write(_draft.Cells, Columns, _draft.X, _draft.Y, _draft.Zoom) + _suffix;

    public GizmoTopCanvas(string source)
    {
        var lines = source.Split('\n');
        var end = Array.FindIndex(lines, line => line.Trim() is ":rules" or ":script" or ":hud");
        _suffix = end < 0 ? "" : "\n" + string.Join("\n", lines.Skip(end));
        _level = GizmoArcadeLevel.Compile(end < 0 ? source : string.Join("\n", lines.Take(end)));
        if (_level.Top == null)
            throw new Content.Shared.DeadSpace.Gizmo.Script.GizmoScriptException(1, Loc.GetString("gizmo-map-error-format"));
        _source = source;
        _initial = new GizmoArcadeGame(_level).Snapshot();
        _draft = new((GizmoTopPlan.Cell[]) Plan.Cells.Clone(), Plan.Width, Plan.Height, Plan.StartX, Plan.StartY, Plan.Zoom);
        _x = Plan.StartX;
        _y = Plan.StartY;
        _zoom = Plan.Zoom;
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = HorizontalExpand = VerticalExpand = true;
        MinSize = new Vector2(320, 180);
    }

    private void Save()
    {
        _redo.Clear();
        if (_undo.Count >= 24)
            _undo.RemoveAt(0);
        _undo.Add(_draft with { Cells = (GizmoTopPlan.Cell[]) _draft.Cells.Clone() });
    }

    public void Undo(bool redo)
    {
        var from = redo ? _redo : _undo;
        if (from.Count == 0)
            return;
        (redo ? _undo : _redo).Add(_draft);
        _draft = from[^1];
        from.RemoveAt(from.Count - 1);
        Refresh(true);
    }

    public void ResizeGrid(int w, int h)
    {
        if (w == Columns && h == Rows)
            return;
        if (w is < 3 or > 64 || h is < 3 or > 64)
        {
            Invalid?.Invoke();
            return;
        }
        var cells = new GizmoTopPlan.Cell[w * h];
        for (var y = 0; y < Rows; y++)
        for (var x = 0; x < Columns; x++)
        {
            var c = _draft.Cells[y * Columns + x];
            if (x < w && y < h)
                cells[y * w + x] = c;
            else if (c.Kind != 0 || c.Cargo != 0 || c.Floor != 0)
            {
                Invalid?.Invoke();
                return;
            }
        }
        Save();
        _draft = new(cells, w, h, Math.Min(w, _draft.X), Math.Min(h, _draft.Y), _draft.Zoom);
        Refresh(true);
    }

    public void StartHere()
    {
        Save();
        _draft = _draft with { X = _x, Y = _y, Zoom = _zoom };
        Refresh(true);
    }

    public void Zoom(int delta)
    {
        _zoom = Math.Clamp(_zoom + delta, 0, 2);
        Refresh(false);
    }

    public void Refresh(bool edit)
    {
        _frame = null;
        _x = Math.Clamp(_x, 1, Columns);
        _y = Math.Clamp(_y, 1, Rows);
        if (!edit)
            return;
        _source = null;
        Changed?.Invoke();
    }

    private GizmoArcadeFrame Frame()
    {
        if (_frame != null)
            return _frame;
        var cells = _draft.Cells;
        if (OnlyLayer)
        {
            cells = (GizmoTopPlan.Cell[]) cells.Clone();
            for (var i = 0; i < cells.Length; i++)
            {
                if (Layer != 1)
                    cells[i].Kind = 0;
                if (Layer != 2)
                    cells[i].Cargo = 0;
            }
        }
        return _frame = _initial with
        {
            Tick = ++_revision,
            Top = GizmoTopPlan.View(cells, Columns, Rows, _x, _y, _zoom),
        };
    }

    private bool Pick(Vector2 position)
    {
        if (_bounds.Width <= 0 || !Frame().Top!.Pick((position.X - _bounds.Left) / _bounds.Width,
                (position.Y - _bounds.Top) / _bounds.Height, out _hoverX, out _hoverY) ||
            _hoverX < 1 || _hoverX > Columns || _hoverY < 1 || _hoverY > Rows)
        {
            _hoverX = _hoverY = 0;
            return false;
        }
        var c = _draft.Cells[(_hoverY - 1) * Columns + _hoverX - 1];
        var name = c.Kind == 0 ? "" : Plan.Parts[c.Kind - 1].Name;
        var cargo = c.Cargo == 0 ? "" : Plan.Goods[c.Cargo - 1];
        Hover?.Invoke($"X {_hoverX}   Y {_hoverY}     {name}   {cargo}");
        return true;
    }

    private void Stroke()
    {
        var index = (_hoverY - 1) * Columns + _hoverX - 1;
        if (_last == index)
            return;
        var x = _last < 0 ? _hoverX : _last % Columns + 1;
        var y = _last < 0 ? _hoverY : _last / Columns + 1;
        while (true)
        {
            if (_last < 0 || x == _hoverX && y == _hoverY)
            {
                Paint(index);
                break;
            }
            if (Math.Abs(x - _hoverX) >= Math.Abs(y - _hoverY))
                x += Math.Sign(_hoverX - x);
            else
                y += Math.Sign(_hoverY - y);
            if (x != _hoverX || y != _hoverY)
                Paint((y - 1) * Columns + x - 1);
        }
        _last = index;
        Refresh(true);
    }

    internal bool Paint(int at)
    {
        if ((uint) at >= _draft.Cells.Length || Brush < 0)
            return false;
        ref var c = ref _draft.Cells[at];
        var kind = _remove ? 0 : Brush + 1;
        var floor = _remove ? 0 : Brush;
        if (Layer == 0 && (floor >= GizmoTopPlan.Terrain.Length || c.Kind != 0 && !Plan.Allowed(floor, c.Kind)) ||
            Layer == 1 && kind != 0 && (kind > Plan.Parts.Count || !Plan.Allowed(c.Floor, kind) ||
                c.Kind == 0 && _draft.Cells.Count(p => p.Kind > 0) >= GizmoTopPlan.Limit) ||
            Layer == 2 && (kind > Plan.Goods.Count || kind != 0 && c.Cargo == 0 && _draft.Cells.Count(p => p.Cargo > 0) >= GizmoTopPlan.Limit))
        {
            Invalid?.Invoke();
            return false;
        }
        if (_saveUndo)
        {
            Save();
            _saveUndo = false;
        }
        if (Layer == 0)
            c.Floor = (byte) floor;
        if (Layer == 1)
        {
            c.Kind = (byte) kind;
            c.Turn = kind == 0 ? (byte) 0 : (byte) Direction;
        }
        if (Layer == 2)
            c.Cargo = (byte) kind;
        _source = null;
        _frame = null;
        return true;
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        Zoom(Math.Sign(args.Delta.Y));
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        Vector2 mouse = args.RelativePixelPosition;
        if (_drag is { } last && _bounds.Width > 0)
        {
            var size = Frame().Top!.Size * _bounds.Width / 320;
            var move = (last - mouse) / size;
            _x += (int) move.X;
            _y += (int) move.Y;
            _drag = last - new Vector2((int) move.X, (int) move.Y) * size;
            Refresh(false);
        }
        if (Pick(mouse) && _painting)
            Stroke();
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;
        args.Handle();
        if (Pan)
        {
            _drag = args.RelativePixelPosition;
            return;
        }
        if (!Pick(args.RelativePixelPosition))
            return;
        _painting = _saveUndo = true;
        _last = -1;
        _remove = args.Function == EngineKeyFunctions.UIRightClick;
        Stroke();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;
        _painting = false;
        _drag = null;
        args.Handle();
    }

    protected override void ExitedTree()
    {
        _texture?.Dispose();
        _texture = null;
        base.ExitedTree();
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        var frame = Frame();
        _texture ??= IoCManager.Resolve<GizmoArcadeGraphics>().Create(default, frame, false, _level);
        if (_texture == null)
            return;
        var span = Math.Min(PixelSize.X, PixelSize.Y * 16f / 9);
        var left = (PixelSize.X - span) / 2;
        var top = (PixelSize.Y - span * 9 / 16) / 2;
        _bounds = new UIBox2(left, top, left + span, PixelSize.Y - top);
        h.DrawTextureRect(_texture.Update(frame, false), _bounds);
        var view = frame.Top!;
        var scale = span / 320;
        if (_hoverX > 0 && view.Contains(_hoverX, _hoverY))
        {
            var x = left + (view.OffsetX + (_hoverX - view.Left) * view.Size) * scale;
            var y = top + (view.OffsetY + (_hoverY - view.Top) * view.Size) * scale;
            h.DrawRect(new UIBox2(x, y, x + view.Size * scale, y + view.Size * scale), Color.FromHex("#9effcd"), false);
        }
    }
}
