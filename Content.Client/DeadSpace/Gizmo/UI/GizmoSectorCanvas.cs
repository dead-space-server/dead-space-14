// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Edge = Content.Shared.DeadSpace.Gizmo.Arcade.GizmoArcadeLevel.Edge;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoSectorCanvas : Control
{
    internal GizmoSectorDraft Draft = default!;
    internal Action<string>? Edit;
    internal Action<int>? Select;
    internal Action<Vector2>? Place;
    internal Action<Vector2>? Test;
    internal Action<Vector2>? Point;
    internal Action? CloseShape;
    internal Action<string>? Error;
    internal string Tool = "select";
    internal bool Labels = true;
    internal int Selected = -1;
    internal int Snap = 16;
    internal readonly List<Vector2> Shape = new();
    private readonly List<(int Id, Vector2[] Mesh, Vector2[] Draw, Vector2 Center)> _fills = new();
    private readonly HashSet<Vector2> _vertices = new();
    private readonly List<UIBox2> _captions = new();
    private Vector2 _center;
    private Vector2 _extent;
    private Vector2 _cursor;
    private Vector2 _press;
    private Vector2? _drag;
    private Vector2? _vertex;
    private GizmoSectorDraft.Thing? _item;
    private float _zoom = 1;
    private static readonly Color Ink = Color.FromHex("#09131d");
    private static readonly Color Mint = Color.FromHex("#86f2c5");
    private static readonly Color Orange = Color.FromHex("#ffba60");
    private static readonly Color Blue = Color.FromHex("#87b6d2");
    private static readonly Color Red = Color.FromHex("#ff756e");
    private static readonly Vector2 Flip = new(1, -1);
    private Vector2 Middle => new(PixelSize.X * 0.5f, PixelSize.Y * 0.5f);
    private float ScalePx => Math.Max(0.01f, MathF.Min(PixelSize.X / _extent.X, PixelSize.Y / _extent.Y) * _zoom);
    private Vector2 Project(Vector2 p) => (p - _center) * Flip * ScalePx + Middle;
    private Vector2 Unproject(Vector2 p) => (p - Middle) * Flip / ScalePx + _center;

    internal GizmoSectorCanvas()
    {
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        HorizontalExpand = VerticalExpand = true;
        Visible = false;
    }

    internal void Load(GizmoSectorDraft draft, bool fit)
    {
        Draft = draft;
        Cancel();
        _fills.Clear();
        _vertices.Clear();
        if (fit || _extent.X <= 0)
            Zoom(0);
        if (draft.Level is not { } level)
            return;
        foreach (var e in level.Edges)
        {
            _vertices.Add(e.Start);
            _vertices.Add(e.End);
        }

        static float X(Edge e, float y) => e.Start.X + (y - e.Start.Y) * e.Delta.X / e.Delta.Y;
        foreach (var sector in level.Sectors)
        {
            var edges = level.Edges.Where(e => e.A != e.B && (e.A == sector || e.B == sector)).ToArray();
            var ys = edges.SelectMany(e => new[] { e.Start.Y, e.End.Y }).Distinct().Order().ToArray();
            var mesh = new List<Vector2>();
            var center = Vector2.Zero;
            var widest = 0f;
            for (var i = 1; i < ys.Length; i++)
            {
                var low = ys[i - 1];
                var high = ys[i];
                var mid = (low + high) / 2;
                var active = edges.Where(e => e.Low.Y < mid && mid < e.High.Y).OrderBy(e => X(e, mid)).ToArray();
                for (var k = 1; k < active.Length; k += 2)
                {
                    var a = active[k - 1];
                    var b = active[k];
                    var p = new Vector2(X(a, low), low);
                    var q = new Vector2(X(a, high), high);
                    var r = new Vector2(X(b, high), high);
                    var s = new Vector2(X(b, low), low);
                    mesh.Add(p); mesh.Add(q); mesh.Add(r);
                    mesh.Add(r); mesh.Add(s); mesh.Add(p);
                    var area = (high - low) * (X(b, mid) - X(a, mid));
                    if (area > widest)
                    {
                        center = (p + q + r + s) / 4;
                        widest = area;
                    }
                }
            }
            if (mesh.Count != 0)
                _fills.Add((sector.Id, mesh.ToArray(), new Vector2[mesh.Count], center));
        }
    }

    internal void Cancel()
    {
        _drag = _vertex = null;
        _item = null;
        Shape.Clear();
    }

    internal void Zoom(int change)
    {
        if (change == 0)
        {
            _zoom = 1;
            var level = Draft.Level;
            _center = level == null ? new Vector2(320, -224) : (level.Low + level.High) / 2;
            _extent = level == null ? new Vector2(896, 640) :
                Vector2.Max(new Vector2(256), (level.High - level.Low) * 1.15f);
        }
        else
            _zoom = Math.Clamp(_zoom * (change > 0 ? 1.4f : 1 / 1.4f), 0.18f, 20f);
    }

    private Vector2? NearVertex(Vector2 at)
    {
        var best = 100f;
        Vector2? result = null;
        foreach (var p in _vertices)
        {
            var d = Vector2.DistanceSquared(at, Project(p));
            if (d >= best)
                continue;
            best = d;
            result = p;
        }
        return result;
    }

    private Vector2 Round(Vector2 at)
    {
        if (Tool == "room" && NearVertex(at) is { } hit)
            return hit;
        var p = Unproject(at);
        var limit = new Vector2(Draft.Hangar ? 8192 : 4096);
        return Vector2.Clamp(new Vector2(MathF.Round(p.X / Snap), MathF.Round(p.Y / Snap)) * Snap, -limit, limit);
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        Vector2 at = args.RelativePixelPosition;
        var old = Unproject(at);
        Zoom(Math.Sign(args.Delta.Y));
        _center += old - Unproject(at);
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        Vector2 mouse = args.RelativePixelPosition;
        if (_drag is { } previous)
        {
            _center += (previous - mouse) * Flip / ScalePx;
            _drag = mouse;
        }
        _cursor = Round(mouse);
        Point?.Invoke(_cursor);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;
        args.Handle();
        Vector2 mouse = args.RelativePixelPosition;
        _press = mouse;
        var right = args.Function == EngineKeyFunctions.UIRightClick;
        _cursor = Round(mouse);
        var p = Unproject(mouse);
        var level = Draft.Level;
        if (Tool == "pan" || right && Tool != "room" && Tool != "objects")
        {
            _drag = mouse;
            return;
        }
        switch (Tool)
        {
            case "room":
                if (right)
                {
                    if (Shape.Count > 0)
                        Shape.RemoveAt(Shape.Count - 1);
                }
                else if (Shape.Count >= 3 && (_cursor == Shape[0] || Vector2.DistanceSquared(mouse, Project(Shape[0])) <= 81))
                    CloseShape?.Invoke();
                else if (!Shape.Contains(_cursor) && Shape.Count < 16)
                    Shape.Add(_cursor);
                else
                    Error?.Invoke("vertices");
                break;
            case "select":
                Select?.Invoke(level?.Locate(p)?.Id ?? -1);
                break;
            case "vertex":
                _vertex = NearVertex(mouse);
                if (_vertex == null)
                    Error?.Invoke("near");
                break;
            case "exit":
                var edge = level?.OuterSides.Keys.Where(e => e.A.Door < 0)
                    .OrderBy(e => Vector2.DistanceSquared(e.Nearest(p), p)).FirstOrDefault();
                if (edge != null && Vector2.Distance(edge.Nearest(p), p) * ScalePx <= 14)
                    Edit?.Invoke(Draft.Exit(edge));
                else
                    Error?.Invoke("outer");
                break;
            case "objects":
                var thing = Draft.Things.OrderBy(t => Vector2.DistanceSquared(t.Point, p)).FirstOrDefault();
                if (thing != null && Vector2.DistanceSquared(Project(thing.Point), mouse) < 100)
                {
                    if (right)
                        Edit?.Invoke(Draft.Remove(thing));
                    else
                        _item = thing;
                }
                else if (!right)
                    Place?.Invoke(_cursor);
                break;
            case "test":
                Test?.Invoke(_cursor);
                break;
        }
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;
        args.Handle();
        _drag = null;
        var vertex = _vertex;
        var item = _item;
        _vertex = null;
        _item = null;
        if (Vector2.DistanceSquared(_press, args.RelativePixelPosition) < 9)
            return;
        _cursor = Round(args.RelativePixelPosition);
        if (vertex != null)
            Edit?.Invoke(Draft.Move(vertex.Value, _cursor));
        else if (item != null && Draft.Level?.Locate(_cursor) is { Door: < 0 })
            Edit?.Invoke(Draft.Shift(item, _cursor));
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        var w = PixelSize.X;
        var height = PixelSize.Y;
        var font = PdaArcadeArt.Font(10);
        var level = Draft.Level;
        var scale = ScalePx;
        h.DrawRect(new UIBox2(0, 0, w, height), Ink);
        _captions.Clear();
        var origin = Project(Vector2.Zero);
        var step = Snap * scale;
        while (step < 13)
            step *= 2;
        var grid = Color.FromHex("#142738");
        for (var x = origin.X % step; x < w; x += step)
            h.DrawLine(new Vector2(x, 0), new Vector2(x, height), grid);
        for (var y = origin.Y % step; y < height; y += step)
            h.DrawLine(new Vector2(0, y), new Vector2(w, y), grid);
        if (level != null)
        {
            foreach (var (id, mesh, screen, center) in _fills)
            {
                var sector = level.Sectors[id];
                var fill = id == Selected ? Color.FromHex("#57A8BB") :
                    sector.Door >= 0 ? Color.FromHex("#BB864A") : sector.Special == 5 ? Color.FromHex("#448F72") :
                    (sector.Floor < 0 ? Color.FromHex("#445B78") : sector.Floor > 0 ? Color.FromHex("#536F95") :
                        Color.FromHex("#435F7A")).WithAlpha(0.60f + sector.Light / 650f);
                for (var i = 0; i < mesh.Length; i++)
                    screen[i] = Project(mesh[i]);
                h.DrawPrimitives(DrawPrimitiveTopology.TriangleList, screen, fill);
                if (Labels && (!Draft.Hangar || _zoom >= 2.5f || id == Selected))
                {
                    var pos = Project(center);
                    _captions.Add(new UIBox2(pos - new Vector2(10, 9), pos + new Vector2(10, 9)));
                    h.DrawString(font, pos - new Vector2(5, 9), id.ToString(), id == Selected ? Color.White : Blue);
                }
            }
            foreach (var edge in level.Edges)
            {
                var a = Project(edge.Start);
                var b = Project(edge.End);
                var color = edge.Action == 11 ? Mint : edge.Action == 1 ? Orange :
                    edge.A.Id == Selected || edge.B?.Id == Selected ? Color.White :
                    edge.B == null ? Blue : Color.FromHex("#427284");
                h.DrawLine(a, b, color);
                if (edge.Action == 11)
                    h.DrawString(font, (a + b) / 2 + new Vector2(3, -12), "EXIT", Mint);
                if (_vertex is { } v && (v == edge.Start || v == edge.End))
                    h.DrawLine(v == edge.Start ? b : a, Project(_cursor), Orange);
            }
            if (Tool is "vertex" or "room" || !Draft.Hangar)
            {
                var d = new Vector2(Draft.Hangar && _zoom < 2 ? 1.4f : 2.6f);
                foreach (var v in _vertices)
                    h.DrawRect(new UIBox2(Project(v) - d, Project(v) + d), Blue);
            }
        }
        foreach (var obj in Draft.Things)
        {
            var at = Project(obj == _item ? _cursor : obj.Point);
            if (at.X < -12 || at.Y < -12 || at.X > w + 12 || at.Y > height + 12)
                continue;
            var start = obj.Kind == "start";
            var color = start ? Mint : obj.Kind is "guard" or "imp" or "barrel" ? Red :
                obj.Kind is "medkit" or "stim" or "healthbonus" ? Color.LightGreen : Orange;
            var radius = start ? 6 : Draft.Hangar && _zoom < 2 ? 2 : 4;
            h.DrawCircle(at, radius + 1, Ink);
            h.DrawCircle(at, radius, color);
            if (start && int.TryParse(obj.Extra, out var degrees))
            {
                var angle = degrees * MathF.PI / 180;
                h.DrawLine(at, at + new Vector2(MathF.Cos(angle), -MathF.Sin(angle)) * 18, Mint);
            }
            if (Labels && (start || !Draft.Hangar || _zoom > 4))
            {
                var len = 8 * Math.Min(obj.Kind.Length, 16);
                for (var k = 0; k < 4; k++)
                {
                    var pos = at + new Vector2(k is 1 or 3 ? -len - 6 : 8, k < 2 ? -17 : 1);
                    var box = new UIBox2(pos, pos + new Vector2(len, 15));
                    if (box.Left < 0 || box.Right > w || box.Top < 0 || box.Bottom > height)
                        continue;
                    var free = true;
                    foreach (var old in _captions)
                    {
                        if (!old.Intersects(box))
                            continue;
                        free = false;
                        break;
                    }
                    if (!free)
                        continue;
                    _captions.Add(box);
                    h.DrawString(font, pos, obj.Kind, color);
                    break;
                }
            }
        }
        if (Tool is "room" or "vertex" or "objects" or "test")
        {
            for (var i = 0; i < Shape.Count; i++)
            {
                var at = Project(Shape[i]);
                h.DrawCircle(at, i == 0 ? 5 : 3, Mint);
                h.DrawLine(at, Project(i + 1 < Shape.Count ? Shape[i + 1] : _cursor), Mint);
            }
            h.DrawCircle(Project(_cursor), 5, Orange, false);
        }
    }
}
