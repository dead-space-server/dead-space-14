// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;

namespace Content.Client.DeadSpace.Gizmo.UI;

public enum PcbTool : byte
{
    Trace,
    Via,
    Erase,
    Place,
    Move,
    Rotate,
}

public sealed partial class PcbBoardControl : Control
{
    [Dependency] private IPrototypeManager _proto = default!;

    private static readonly Color Substrate = Color.FromHex("#0f3a26");
    private static readonly Color SubstrateEdge = Color.FromHex("#0a2a1b");
    private static readonly Color Silk = Color.FromHex("#d9e8d0");
    private static readonly Color TopCopper = Color.FromHex("#d48a3c");
    private static readonly Color BottomCopper = Color.FromHex("#5f86c9");
    private static readonly Color PlusColor = Color.FromHex("#d87358");
    private static readonly Color MinusColor = Color.FromHex("#649fd1");
    private static readonly Color SignalColor = Color.FromHex("#d7b659");
    private static readonly Color ShortColor = Color.FromHex("#ff3cf0");

    private readonly Font _font;
    private readonly RSI _pads;
    private readonly Texture _iron;
    private readonly Font _small;
    private readonly List<GizmoBoardLayout> _undo = new();
    private readonly Stack<GizmoBoardLayout> _redo = new();
    public bool LockParts;
    public HashSet<string> Installed = new();
    private readonly Random _sparkRandom = new();

    public int BoardWidth = 14;
    public int BoardHeight = 10;
    public int Copper = 90;
    public int MaxParts = 8;
    public bool Editable = true;
    public bool ZoomEnabled { get; init; }
    public PcbTool Tool = PcbTool.Trace;
    public byte ActiveLayer;
    public string? PlacePart;
    public bool Soldering;
    public GizmoSolderPlan? Plan;
    public byte SolderSide { get; private set; }
    private bool Flipped => Soldering && SolderSide == 1;

    public void SetSolderSide(byte side)
    {
        if (SolderSide == side)
            return;
        Lift?.Invoke();
        SolderSide = side;
        _pan.X = -_pan.X;
        _hover = null;
    }

    public bool Feeding;
    public event Action? Feed;
    public event Action? Lift;
    public Dictionary<string, int> Stock = new();
    public event Action<string>? JointPicked;
    public Dictionary<string, float>? Joints;
    public string? HighlightJoint;

    public GizmoBoardLayout Layout { get; private set; } = new();
    public GizmoNetlist? Net { get; private set; }
    public string? RotatedWiredPart { get; private set; }

    public int FocusNet = -1;
    public event Action? LayoutChanged;

    public void LabelContact(string pin, string text)
    {
        if (!Editable || text.Length > 20 || Layout.Contacts.Count >= 64 && !Layout.Contacts.ContainsKey(pin))
            return;
        Snapshot();
        if (text == "")
            Layout.Contacts.Remove(pin);
        else
            Layout.Contacts[pin] = text;
        Changed();
    }

    private Vector2i? _hover;
    private Vector2i? _last;
    private bool _drawing;
    private bool _erasing;
    private int _moving = -1;
    private Vector2i _moveOffset;
    private float _time;
    private float _zoom = 1f;
    private Vector2 _pan;
    private Vector2? _panPointer;
    private byte _placeQuarterTurns;

    public PcbBoardControl()
    {
        IoCManager.InjectDependencies(this);
        var cache = IoCManager.Resolve<IResourceCache>();
        _pads = cache.GetResource<RSIResource>(new ResPath("/Textures/_DeadSpace/Objects/Gizmo/packages.rsi")).RSI;
        _iron = cache.GetResource<RSIResource>(new ResPath("/Textures/_DeadSpace/Objects/Gizmo/soldering_iron.rsi")).RSI["icon"].Frame0;
        _font = new VectorFont(cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 10);
        _small = new VectorFont(cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 8);
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        HorizontalExpand = true;
        VerticalExpand = true;
        MinSize = new Vector2(420, 300);
    }

    public void SetLayout(GizmoBoardLayout layout, int width, int height, int copper, int maxParts, bool resetUndo = true)
    {
        Layout = layout.Clone();
        RotatedWiredPart = null;
        if (BoardWidth != width || BoardHeight != height)
        {
            _zoom = 1f;
            _pan = Vector2.Zero;
        }

        BoardWidth = Math.Max(2, width);
        BoardHeight = Math.Max(2, height);
        Copper = copper;
        MaxParts = maxParts;
        if (resetUndo)
        {
            _moving = -1;
            _drawing = false;
            _erasing = false;
            _undo.Clear();
            _redo.Clear();
        }
        Rebuild();
    }


    public void Rebuild()
    {
        FocusNet = -1;
        Net = new GizmoNetlist(Layout, BoardWidth, BoardHeight, _proto, Joints);
    }

    public int CopperUsed => GizmoNetlist.CopperCost(Layout);

    public bool CanUndo => _undo.Count > 0;

    public void Undo()
    {
        if (_undo.Count == 0)
            return;
        _redo.Push(Layout.Clone());
        Layout = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        Changed();
    }

    public void Redo()
    {
        if (!_redo.TryPop(out var previous))
            return;
        _undo.Add(Layout.Clone());
        Layout = previous;
        Changed();
    }

    public void Clear()
    {
        if (LockParts)
            return;
        Snapshot();
        var cleared = new GizmoBoardLayout();
        cleared.Parts.AddRange(Layout.Parts.Where(p => Installed.Contains(p.Name)));
        Layout = cleared;
        Changed();
    }

    private void Snapshot() => RememberLayout(Layout.Clone());

    private void RememberLayout(GizmoBoardLayout layout)
    {
        _redo.Clear();
        _undo.Add(layout);
        if (_undo.Count > 60)
            _undo.RemoveAt(0);
    }

    private void Changed(string? rotatedWiredPart = null)
    {
        RotatedWiredPart = rotatedWiredPart;
        Rebuild();
        LayoutChanged?.Invoke();
    }

    #region Geometry

    private float Cell => MathF.Min((PixelSize.X - 24f) / BoardWidth, (PixelSize.Y - 24f) / BoardHeight) * _zoom;

    private Vector2 BoardSize => new Vector2(BoardWidth, BoardHeight) * Cell;

    private Vector2 CenteredOrigin => ((Vector2) PixelSize - BoardSize) / 2f;

    private Vector2 Origin => CenteredOrigin + ClampPan(_pan);

    private Vector2 ClampPan(Vector2 pan)
    {
        var limit = Vector2.Max((BoardSize - (Vector2) PixelSize + new Vector2(24f)) / 2f, Vector2.Zero);
        return Vector2.Clamp(pan, -limit, limit);
    }

    private Vector2 NodePos(int x, int y)
    {
        var point = Origin + new Vector2((Flipped ? BoardWidth - x - 0.5f : x + 0.5f) * Cell, (y + 0.5f) * Cell);
        return new Vector2(MathF.Round(point.X), MathF.Round(point.Y));
    }

    private Vector2 NodePos(Vector2i node) => NodePos(node.X, node.Y);

    private string? JointAt(Vector2 pixel)
    {
        if (Plan == null || NodeAt(pixel) is not { } node ||
            (NodePos(node) - pixel).Length() > Cell * 0.42f)
            return null;
        return Plan.Pads.GetValueOrDefault((node.X, node.Y, SolderSide));
    }

    private Vector2i? NodeAt(Vector2 pixel)
    {
        var local = (pixel - Origin) / Cell;
        var x = (int) MathF.Floor(local.X);
        var y = (int) MathF.Floor(local.Y);
        if (x < 0 || y < 0 || x >= BoardWidth || y >= BoardHeight)
            return null;
        return new Vector2i(Flipped ? BoardWidth - 1 - x : x, y);
    }

    private UIBox2 PartBox(GizmoPlacedPart part, GizmoPartPrototype proto)
    {
        var a = NodePos(part.X, part.Y);
        var size = part.Size(proto);
        var b = NodePos(part.X + size.X - 1, part.Y + size.Y - 1);
        var pad = Cell * 0.42f;
        return new UIBox2(MathF.Min(a.X, b.X) - pad, a.Y - pad, MathF.Max(a.X, b.X) + pad, b.Y + pad);
    }

    #endregion

    #region Editing

    private bool TryAddTrace(Vector2i a, Vector2i b)
    {
        if (a == b || Math.Abs(a.X - b.X) > 1 || Math.Abs(a.Y - b.Y) > 1)
            return false;

        var trace = new GizmoTrace(ActiveLayer, a.X, a.Y, b.X, b.Y);
        if (Layout.Traces.Contains(trace))
            return true;

        Layout.Traces.Add(trace);
        if (GizmoNetlist.Validate(Layout, BoardWidth, BoardHeight, Copper, MaxParts, _proto) != GizmoLayoutError.None)
        {
            Layout.Traces.RemoveAt(Layout.Traces.Count - 1);
            return false;
        }

        return true;
    }

    private void Extend(Vector2i to)
    {
        if (_last is not { } from)
            return;

        var guard = 0;
        while (from != to && guard++ < 64)
        {
            var step = new Vector2i(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
            var next = from + step;
            if (!TryAddTrace(from, next))
            {
                _drawing = false;
                break;
            }

            from = next;
        }

        _last = from;
        Changed();
    }

    private void EraseAt(Vector2i node)
    {
        var before = Layout.Traces.Count + Layout.Vias.Count;
        Layout.Traces.RemoveAll(t => t.Layer == ActiveLayer && (t.AX == node.X && t.AY == node.Y || t.BX == node.X && t.BY == node.Y));
        Layout.Vias.RemoveAll(v => v == node);
        if (before != Layout.Traces.Count + Layout.Vias.Count)
            Changed();
    }

    private int PartAt(Vector2i node)
    {
        for (var i = 0; i < Layout.Parts.Count; i++)
        {
            var part = Layout.Parts[i];
            if (!_proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                continue;
            var size = part.Size(proto);
            if (node.X >= part.X && node.Y >= part.Y && node.X < part.X + size.X && node.Y < part.Y + size.Y)
                return i;
        }

        return -1;
    }

    private string NextName(GizmoPartPrototype proto)
    {
        for (var i = 1; i < 100; i++)
        {
            var name = proto.Prefix + i;
            if (Layout.Parts.All(p => p.Name != name))
                return name;
        }

        return proto.Prefix + _sparkRandom.Next(100, 999);
    }

    private void Place(Vector2i node)
    {
        if (PlacePart == null || !_proto.TryIndex<GizmoPartPrototype>(PlacePart, out var proto))
            return;

        if (Layout.Parts.Count(part => part.Part == proto.ID) >= Stock.GetValueOrDefault(proto.ID))
            return;

        var layout = Layout.Clone();
        layout.Parts.Add(new GizmoPlacedPart(proto.ID, NextName(proto), node.X, node.Y, _placeQuarterTurns));
        CommitIfValid(layout);
    }

    private void RotatePart(int index)
    {
        if (LockParts || index < 0 || Installed.Contains(Layout.Parts[index].Name) || Net is not { } net || net.Protos[index] is not { } proto)
            return;

        var original = Layout.Parts[index];
        var rotated = Layout.Clone();
        var part = rotated.Parts[index];
        part.RotateClockwise(proto, new Vector2i(BoardWidth, BoardHeight));
        var wiredPinMoved = proto.Pins.Any(pin =>
        {
            var oldPosition = original.PinPosition(proto, pin);
            return oldPosition != part.PinPosition(proto, pin) &&
                   (net.UsedNodes.Contains(net.Node(0, oldPosition.X, oldPosition.Y)) ||
                    net.UsedNodes.Contains(net.Node(1, oldPosition.X, oldPosition.Y)));
        });
        CommitIfValid(rotated, wiredPinMoved ? part.Name : null);
    }

    private void CommitIfValid(GizmoBoardLayout layout, string? rotatedWiredPart = null)
    {
        if (GizmoNetlist.Validate(layout, BoardWidth, BoardHeight, Copper, MaxParts, _proto) != GizmoLayoutError.None)
            return;

        RememberLayout(Layout);
        Layout = layout;
        Changed(rotatedWiredPart);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (ZoomEnabled && args.Function == ContentKeyFunctions.MouseMiddle)
        {
            args.Handle();
            if (!_drawing && !_erasing && _moving < 0 && _zoom > 1f)
            {
                _panPointer = args.RelativePixelPosition;
                _hover = null;
            }

            return;
        }

        if (_panPointer != null)
            return;

        if (Soldering && args.Function == EngineKeyFunctions.UIRightClick)
        {
            args.Handle();
            Feed?.Invoke();
            return;
        }
        if (Soldering && args.Function == EngineKeyFunctions.UIClick)
        {
            args.Handle();
            if (JointAt(args.RelativePixelPosition) is { } joint)
                JointPicked?.Invoke(joint);
            return;
        }

        if (!Editable || NodeAt(args.RelativePixelPosition) is not { } node)
            return;

        if (args.Function == ContentKeyFunctions.RotateObjectClockwise)
        {
            args.Handle();
            if (_drawing || _erasing || _moving >= 0)
                return;

            var part = PartAt(node);
            if (part >= 0)
                RotatePart(part);
            else if (Tool == PcbTool.Place && PlacePart != null)
                _placeQuarterTurns = (byte) ((_placeQuarterTurns + 1) % 4);
            return;
        }

        if (args.Function == EngineKeyFunctions.UIRightClick)
        {
            args.Handle();
            var part = PartAt(node);
            if (part >= 0 && (LockParts || Installed.Contains(Layout.Parts[part].Name)))
                return;
            Snapshot();
            if (part >= 0)
            {
                Layout.Parts.RemoveAt(part);
                Changed();
            }
            else
            {
                _erasing = true;
                EraseAt(node);
            }

            return;
        }

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        args.Handle();
        switch (Tool)
        {
            case PcbTool.Trace:
                Snapshot();
                _drawing = true;
                _last = node;
                break;
            case PcbTool.Via:
                if (Layout.Vias.Contains(node))
                    break;
                Snapshot();
                Layout.Vias.Add(node);
                if (GizmoNetlist.Validate(Layout, BoardWidth, BoardHeight, Copper, MaxParts, _proto) != GizmoLayoutError.None)
                {
                    Layout = _undo[^1];
                    _undo.RemoveAt(_undo.Count - 1);
                    break;
                }

                Changed();
                break;
            case PcbTool.Erase:
                Snapshot();
                _erasing = true;
                EraseAt(node);
                break;
            case PcbTool.Place:
                Place(node);
                break;
            case PcbTool.Rotate:
                RotatePart(PartAt(node));
                break;
            case PcbTool.Move:
                if (LockParts)
                    break;
                _moving = PartAt(node);
                if (_moving >= 0 && Installed.Contains(Layout.Parts[_moving].Name))
                    _moving = -1;
                if (_moving >= 0)
                {
                    Snapshot();
                    _moveOffset = node - new Vector2i(Layout.Parts[_moving].X, Layout.Parts[_moving].Y);
                }

                break;
        }
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (Soldering && args.Function == EngineKeyFunctions.UIClick)
            Lift?.Invoke();
        if (ZoomEnabled && args.Function == ContentKeyFunctions.MouseMiddle)
        {
            _panPointer = null;
            _hover = NodeAt(args.RelativePixelPosition);
            return;
        }

        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;

        _drawing = false;
        _erasing = false;
        _last = null;
        _moving = -1;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        if (HighlightJoint != null && JointAt(args.RelativePixelPosition) != HighlightJoint)
            Lift?.Invoke();
        if (_panPointer is { } pointer)
        {
            _pan = ClampPan(ClampPan(_pan) + args.RelativePixelPosition - pointer);
            _panPointer = args.RelativePixelPosition;
            return;
        }

        _hover = NodeAt(args.RelativePixelPosition);
        if (!Editable || _hover is not { } node)
            return;

        if (_drawing && Tool == PcbTool.Trace && _last != node)
            Extend(node);
        else if (_erasing)
            EraseAt(node);
        else if (_moving >= 0)
        {
            var part = Layout.Parts[_moving];
            var target = node - _moveOffset;
            if (target.X == part.X && target.Y == part.Y)
                return;

            var oldX = part.X;
            var oldY = part.Y;
            part.X = target.X;
            part.Y = target.Y;
            if (GizmoNetlist.Validate(Layout, BoardWidth, BoardHeight, int.MaxValue, MaxParts, _proto) != GizmoLayoutError.None)
            {
                part.X = oldX;
                part.Y = oldY;
                return;
            }

            Changed();
        }
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        Lift?.Invoke();
        _hover = null;
        _panPointer = null;
        _drawing = false;
        _erasing = false;
        _moving = -1;
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        if (!ZoomEnabled || args.Delta.Y == 0f || Cell <= 0f)
            return;

        args.Handle();
        if (_drawing || _erasing || _moving >= 0 || _panPointer != null)
            return;

        var pixel = args.RelativePixelPosition;
        var boardPoint = (pixel - Origin) / Cell;
        _zoom = Math.Clamp(_zoom * MathF.Pow(1.25f, args.Delta.Y), 1f, 4f);
        _pan = ClampPan(pixel - boardPoint * Cell - CenteredOrigin);
        _hover = NodeAt(pixel);
    }

    #endregion

    #region Drawing

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _time += args.DeltaSeconds;
    }

    // The tool, pads and copper all use the same pixel scale.
    private float PixelStep => MathF.Max(1f, MathF.Floor((Cell + 6f) / 18f));

    private void Thick(DrawingHandleScreen handle, Vector2 a, Vector2 b, float width, Color color)
    {
        var half = new Vector2(width / 2f);
        if (a.X == b.X || a.Y == b.Y)
        {
            handle.DrawRect(new UIBox2(Vector2.Min(a, b) - half, Vector2.Max(a, b) + half), color);
            return;
        }

        // Use stepped pixels for the solder wire.
        var delta = b - a;
        var step = PixelStep;
        var count = Math.Max(1, (int) MathF.Ceiling(MathF.Max(MathF.Abs(delta.X), MathF.Abs(delta.Y)) / step));
        for (var i = 0; i <= count; i++)
        {
            var offset = delta * (i / (float) count) / step;
            var center = a + new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y)) * step;
            handle.DrawRect(new UIBox2(center - half, center + half), color);
        }
    }

    private Color NetColor(int net, byte layer)
    {
        if (Net == null)
            return layer == 0 ? TopCopper : BottomCopper;

        var kind = Net.NetKind(net);
        if (kind == null)
            return MathF.Sin(_time * 14f) > 0 ? ShortColor : BottomCopper;

        var hasPins = Net.PinsInNet(net).Any();
        if (!hasPins)
            return layer == 0 ? TopCopper : BottomCopper;

        return kind switch
        {
            GizmoPinKind.Positive => PlusColor,
            GizmoPinKind.Negative => MinusColor,
            _ => SignalColor,
        };
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var cell = Cell;
        if (cell < 4f)
            return;

        var origin = Origin;
        var board = new UIBox2(origin, origin + new Vector2(cell * BoardWidth, cell * BoardHeight));
        handle.DrawRect(new UIBox2(board.TopLeft - new Vector2(6), board.BottomRight + new Vector2(6)), SubstrateEdge);
        handle.DrawRect(board, Substrate);

        for (var x = 0; x < BoardWidth; x++)
        {
            for (var y = 0; y < BoardHeight; y++)
            {
                var point = NodePos(x, y);
                handle.DrawRect(UIBox2.FromDimensions(point, new Vector2(PixelStep)), Silk.WithAlpha(0.25f));
            }
        }

        handle.DrawRect(new UIBox2(board.Left + 3, board.Top + 3, board.Left + 8, board.Top + 8), Silk.WithAlpha(0.6f), false);

        if (!Soldering)
            DrawLayer(handle, ActiveLayer == 0 ? (byte) 1 : (byte) 0, 0.35f);
        DrawParts(handle);
        DrawLayer(handle, Soldering ? SolderSide : ActiveLayer, 1f);
        DrawVias(handle);
        DrawPins(handle);
        DrawShorts(handle);

        if (_hover is { } hover && Editable)
        {
            var pos = NodePos(hover.X, hover.Y);
            var half = new Vector2(PixelStep * 7);
            handle.DrawRect(new UIBox2(pos - half, pos + half), Color.White.WithAlpha(0.35f), false);
            if (Tool == PcbTool.Place && PlacePart != null && _proto.TryIndex<GizmoPartPrototype>(PlacePart, out var ghost))
            {
                var preview = new GizmoPlacedPart(ghost.ID, "", hover.X, hover.Y, _placeQuarterTurns);
                var box = PartBox(preview, ghost);
                handle.DrawRect(box, ghost.Color.WithAlpha(0.5f));
                handle.DrawRect(box, Silk.WithAlpha(0.7f), false);
                foreach (var pin in ghost.Pins)
                    DrawStamp(handle, Pad(pin.Kind), NodePos(preview.PinPosition(ghost, pin)), PixelStep * 16);
            }
        }
    }

    private void DrawLayer(DrawingHandleScreen handle, byte layer, float alpha)
    {
        var width = PixelStep * 2f;
        var highlight = FocusNet >= 0 && !Soldering ? FocusNet : !Soldering && Net != null && _hover is { } hover && hover.X < BoardWidth && hover.Y < BoardHeight
            ? Net.NetOfNode(ActiveLayer, hover.X, hover.Y) : -1;
        foreach (var trace in Layout.Traces)
        {
            if (trace.Layer != layer)
                continue;

            var a = NodePos(trace.AX, trace.AY);
            var b = NodePos(trace.BX, trace.BY);
            var color = Net == null
                ? (layer == 0 ? TopCopper : BottomCopper)
                : NetColor(Net.NetOfNode(layer, trace.AX, trace.AY), layer);
            if (highlight >= 0 && Net?.NetOfNode(layer, trace.AX, trace.AY) == highlight)
                Thick(handle, a, b, width + 2, Color.White.WithAlpha(0.9f));
            Thick(handle, a, b, width, color.WithAlpha(alpha));
        }
    }

    private void DrawVias(DrawingHandleScreen handle)
    {
        foreach (var via in Layout.Vias)
        {
            var pos = NodePos(via.X, via.Y);
            DrawStamp(handle, "via", pos, PixelStep * 12);
        }
    }

    private void DrawParts(DrawingHandleScreen handle)
    {
        for (var i = 0; i < Layout.Parts.Count; i++)
        {
            var part = Layout.Parts[i];
            if (!_proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                continue;

            var box = PartBox(part, proto);
            var face = !Flipped && (Soldering || ActiveLayer == 0);
            if (face)
            {
                handle.DrawRect(new UIBox2(box.TopLeft + new Vector2(2, 3), box.BottomRight + new Vector2(2, 3)), Color.Black.WithAlpha(0.4f));
                handle.DrawRect(box, proto.Color);
                handle.DrawLine(box.TopLeft + Vector2.One, box.TopRight + new Vector2(-1, 1), Silk.WithAlpha(0.25f));
            }
            handle.DrawRect(box, Silk.WithAlpha(face ? 0.8f : 0.4f), false);
            if (Editable && Installed.Contains(part.Name))
                handle.DrawRect(new UIBox2(box.TopLeft, box.TopRight + new Vector2(0, 3)), Color.FromHex("#64cfb9"));
            if (proto.Harmful)
            {
                for (var x = box.Left; x < box.Right - 4; x += 8)
                    handle.DrawLine(new Vector2(x, box.Bottom - 2), new Vector2(x + 4, box.Bottom - 6), Color.FromHex("#ffcc00"));
            }

            var font = Cell > 28 ? _font : _small;
            var dims = handle.GetDimensions(font, part.Name, 1f);
            var inside = proto.Role == Role.Processor && dims.X < Cell * 1.4f;
            var at = inside ? box.Center - dims / 2f : new Vector2(box.Center.X - dims.X * 0.5f, box.Top - dims.Y - 1);
            if (at.Y < 0)
                at.Y = box.Bottom + 1;
            if (Cell >= 17 || _hover is { } hover && box.Contains(NodePos(hover)))
            {
                if (!inside)
                    handle.DrawRect(new UIBox2(at - Vector2.UnitX * 2, at + dims + Vector2.UnitX * 2), SubstrateEdge);
                handle.DrawString(font, at, part.Name, Silk);
            }

            if (Net != null)
            {
                var led = part.QuarterTurns switch
                {
                    1 => box.BottomRight + new Vector2(-5, -5),
                    2 => box.BottomLeft + new Vector2(5, -5),
                    3 => box.TopLeft + new Vector2(5, 5),
                    _ => box.TopRight + new Vector2(-5, 5),
                };
                var lamp = new Vector2(PixelStep);
                handle.DrawRect(new UIBox2(led - lamp, led + lamp), Net.Powered[i] ? Color.FromHex("#55ff66") : Color.FromHex("#552222"));
            }
        }
    }

    private static string Pad(GizmoPinKind kind) => kind switch
    {
        GizmoPinKind.Positive => "plus",
        GizmoPinKind.Negative => "minus",
        _ => "pad",
    };

    private void DrawStamp(DrawingHandleScreen handle, string stateName, Vector2 center, float size)
    {
        if (!_pads.TryGetState(stateName, out var state))
            return;
        var half = new Vector2(MathF.Max(2, MathF.Round(size / 2)));
        handle.DrawTextureRect(state.Frame0, new UIBox2(center - half, center + half));
    }

    private void DrawPins(DrawingHandleScreen handle)
    {
        var cell = Cell;
        Vector2? iron = null;
        foreach (var part in Layout.Parts)
        {
            if (!_proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                continue;
            foreach (var pin in proto.Pins)
            {
                var node = part.PinPosition(proto, pin);
                var pos = NodePos(node);
                var key = Soldering ? Plan?.Pads.GetValueOrDefault((node.X, node.Y, SolderSide)) :
                    Joints != null ? GizmoNetlist.JointKey(part, pin) : null;
                if (Soldering && key == null)
                {
                    var size = new Vector2(cell * 0.1f);
                    handle.DrawRect(new UIBox2(pos - size, pos + size), Silk.WithAlpha(0.4f), false);
                    continue;
                }
                var stamp = Pad(pin.Kind);
                if (key != null && Joints != null &&
                    (Joints.TryGetValue(key, out var quality) ||
                     !Soldering && Joints.TryGetValue(GizmoSolderPlan.Back(key), out quality)))
                    stamp = quality >= GizmoNetlist.FlakyJoint ? "joint" : "bad";
                DrawStamp(handle, stamp, pos, PixelStep * 16);
                if (key != null && HighlightJoint == key)
                    iron = pos;
            }
        }

        if (iron is not { } tip)
            return;
        var half = new Vector2(PixelStep * 7);
        handle.DrawRect(new UIBox2(tip - half, tip + half), Silk, false);
        // Flip the handle towards the board interior at the edges.
        var step = PixelStep;
        var scale = new Vector2(tip.X + 21 * step > PixelSize.X ? step : -step, tip.Y < 21 * step ? step : -step);
        if (Feeding)
        {
            Thick(handle, tip, tip + new Vector2(scale.X * 10, scale.Y * 5), step, Silk);
            DrawStamp(handle, "joint", tip, PixelStep * 16);
        }
        DrawIron(handle, _iron, tip, scale);
    }

    internal static void DrawIron(DrawingHandleScreen handle, Texture iron, Vector2 tip, Vector2 scale)
    {
        // The hot pixel in the 32x32 inventory sprite is (24, 10).
        var origin = tip - new Vector2(24.5f, 10.5f) * scale;
        var previous = handle.GetTransform();
        try
        {
            handle.SetTransform(Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(origin) * previous);
            handle.DrawTextureRect(iron, new UIBox2(0, 0, 32, 32));
        }
        finally
        {
            handle.SetTransform(previous);
        }
    }

    private void DrawShorts(DrawingHandleScreen handle)
    {
        if (Net == null || !Net.HasShort)
            return;

        var cell = Cell;
        foreach (var trace in Layout.Traces)
        {
            if (!Net.ShortNets.Contains(Net.NetOfNode(trace.Layer, trace.AX, trace.AY)) || _sparkRandom.NextDouble() > 0.18)
                continue;

            var at = NodePos(trace.AX, trace.AY);
            for (var i = 0; i < 3; i++)
            {
                var angle = (float) (_sparkRandom.NextDouble() * Math.PI * 2);
                var length = cell * (0.2f + (float) _sparkRandom.NextDouble() * 0.4f);
                var end = at + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * length;
                handle.DrawLine(at, end, i == 0 ? Color.White : ShortColor);
            }
        }
    }


    #endregion
}
