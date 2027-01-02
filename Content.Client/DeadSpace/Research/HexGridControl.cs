// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Research;

/// <summary>Шестиугольное поле матрицы. Используется в окне расчёта и на самом отчёте.</summary>
public sealed partial class HexGridControl : Control
{
    private const float HexRadius = 32f;
    private const float IconSize = 32f;
    private const float OutlineWidth = 2f;

    [Dependency] private IEntityManager _ent = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceCache _cache = default!;

    private readonly SharedResearchMosaicSystem _mosaic;
    private readonly SpriteSystem _sprites;

    private static readonly Color CellColor = Color.FromHex("#6a5f7a");
    private static readonly Color ValidColor = Color.FromHex("#4caf50");
    private static readonly Color InvalidColor = Color.FromHex("#e04040");
    private static readonly Color BgColor = Color.FromHex("#1c1528");
    private static readonly Color CellFill = Color.FromHex("#0b0810");
    private static readonly Color EndpointColor = Color.FromHex("#ffd27f");
    private static readonly Color HintColor = Color.FromHex("#79d1ff");
    private static readonly Color SolvedColor = Color.FromHex("#7cff9a");
    private static readonly Color PaperInk = Color.FromHex("#2b2521");

    private MosaicBoard? _board;
    private HashSet<Vector2i> _cells = new();
    private HashSet<Vector2i> _connected = new();
    private readonly Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>> _placed = new();
    private readonly HashSet<Vector2i> _endpoints = new();
    private readonly Dictionary<ProtoId<ResearchFieldPrototype>, int> _data = new();
    private readonly Dictionary<ProtoId<ResearchFieldPrototype>, (Texture? Texture, Color Color)> _visuals = new();
    private readonly Vector2[] _corners = new Vector2[6];
    private readonly Vector2[] _quad = new Vector2[4];
    private readonly Label _damagedLabel;
    private ProtoId<ResearchFieldPrototype>? _brush;
    private Vector2i? _hoverCell;
    private Font _font;
    private float _fontScale = 1f;

    /// <summary>Сколько данных стоит одна клетка.</summary>
    public int CellCost = 1;

    public bool ReadOnly;
    public bool PaperMode;
    public bool Solved { get; private set; }

    public event Action<Vector2i, ProtoId<ResearchFieldPrototype>>? OnPlaceRequest;
    public event Action<Vector2i>? OnRemoveRequest;
    public event Action? OnChanged;

    public HexGridControl()
    {
        IoCManager.InjectDependencies(this);
        _sprites = _ent.System<SpriteSystem>();
        _mosaic = _ent.System<SharedResearchMosaicSystem>();
        _font = MakeFont(_fontScale);
        MouseFilter = MouseFilterMode.Stop;

        _damagedLabel = new Label
        {
            Text = Loc.GetString("research-mosaic-damaged"),
            Align = Label.AlignMode.Center,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            FontColorOverride = InvalidColor,
            StyleClasses = { "LabelBig" },
            Visible = false,
        };
        AddChild(_damagedLabel);
        UpdateSize();
    }

    private float Radius => HexRadius * UIScale;

    public bool HasPlayerCells => _placed.Count > _endpoints.Count;

    private Font MakeFont(float scale)
    {
        return new VectorFont(_cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf"), (int) (10 * scale));
    }

    /// <param name="damaged">Отчёт есть, а поля на нём нет.</param>
    public void SetBoard(MosaicBoard? board, Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>>? placement, bool damaged = false)
    {
        _board = board;
        _cells = board?.GetCells() ?? new();
        _placed.Clear();
        _endpoints.Clear();
        _damagedLabel.Visible = damaged;

        if (placement != null)
        {
            foreach (var (cell, field) in placement)
            {
                if (_cells.Contains(cell))
                    _placed[cell] = field;
            }
        }

        foreach (var endpoint in board?.Endpoints ?? new())
        {
            _placed[endpoint.Pos] = endpoint.Field;
            _endpoints.Add(endpoint.Pos);
        }

        Recalculate();
        UpdateSize();
    }

    private void Recalculate()
    {
        _connected = _board == null ? new() : _mosaic.GetConnected(_board, _placed);
        Solved = _endpoints.Count > 0 && _endpoints.All(_connected.Contains);
    }

    private void UpdateSize()
    {
        var minimum = PaperMode ? new Vector2(240, 96) : new Vector2(380, 380);
        if (_board == null)
        {
            MinSize = minimum;
            return;
        }

        var extent = Vector2.Zero;
        foreach (var cell in _cells)
        {
            extent = Vector2.Max(extent, Vector2.Abs(ToOffset(cell, HexRadius)));
        }

        MinSize = Vector2.Max(minimum, (extent + new Vector2(HexRadius + 6f)) * 2f);
    }

    public void SetData(Dictionary<ProtoId<ResearchFieldPrototype>, int> data)
    {
        _data.Clear();
        foreach (var (field, amount) in data)
        {
            _data[field] = amount;
        }
    }

    public int GetRemaining(ProtoId<ResearchFieldPrototype> field)
    {
        return _data.GetValueOrDefault(field);
    }

    public bool CanAfford(ProtoId<ResearchFieldPrototype> field)
    {
        return GetRemaining(field) >= CellCost;
    }

    public void SetBrush(ProtoId<ResearchFieldPrototype>? field)
    {
        _brush = field;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        if (!PaperMode)
            handle.DrawRect(PixelSizeBox, BgColor);

        var center = PixelSize / 2f;
        // Сначала вся заливка, потом обводка: иначе соседняя клетка закрашивает половину общей грани.
        if (!PaperMode)
        {
            foreach (var cell in _cells)
            {
                DrawHex(handle, center + ToOffset(cell, Radius), null, CellFill);
            }
        }

        foreach (var cell in _cells)
        {
            DrawHex(handle, center + ToOffset(cell, Radius), PaperMode ? PaperInk.WithAlpha(0.55f) : CellColor, null);
        }

        foreach (var cell in _cells)
        {
            if (!PaperMode && IsValidTarget(cell))
                DrawHex(handle, center + ToOffset(cell, Radius), HintColor, null);
        }

        var pulse = 0.5f + 0.5f * MathF.Sin((float) _timing.RealTime.TotalSeconds * 3f);
        DrawLinks(handle, center, pulse);

        foreach (var (cell, field) in _placed)
        {
            var position = center + ToOffset(cell, Radius);
            if (_endpoints.Contains(cell) && !PaperMode)
                DrawRing(handle, position, Radius * 0.82f, EndpointColor.WithAlpha(Solved ? 0.5f + 0.5f * pulse : 0.9f), 2.5f);

            DrawField(handle, position, field, 1f);
        }

        if (ReadOnly || PaperMode)
        {
            DrawHoverName(handle, center);
            return;
        }

        if (_hoverCell is { } hover && !_placed.ContainsKey(hover) && _brush is { } brush && CanAfford(brush))
        {
            var position = center + ToOffset(hover, Radius);
            DrawHex(handle, position, IsRelatedToNeighbor(hover, brush) ? ValidColor : InvalidColor, null);
            DrawField(handle, position, brush, 0.4f);
        }

        DrawHoverName(handle, center);
    }

    private void DrawLinks(DrawingHandleScreen handle, Vector2 center, float pulse)
    {
        foreach (var (cell, field) in _placed)
        {
            // Направления идут парами туда и обратно, хватает половины, чтобы каждая связь рисовалась один раз.
            for (var i = 0; i < MosaicBoard.Directions.Length; i += 2)
            {
                var next = cell + MosaicBoard.Directions[i];
                if (!_placed.TryGetValue(next, out var nextField))
                    continue;

                var related = _mosaic.AreFieldsRelated(field, nextField);
                var from = center + ToOffset(cell, Radius);
                var to = center + ToOffset(next, Radius);
                if (PaperMode)
                    DrawThickLine(handle, from, to, PaperInk.WithAlpha(related ? 1f : 0.18f), related ? 2f : 1.5f);
                else if (related && Solved && _connected.Contains(cell))
                    DrawThickLine(handle, from, to, SolvedColor.WithAlpha(0.55f + 0.45f * pulse), 4f);
                else
                    DrawThickLine(handle, from, to, related ? ValidColor : InvalidColor, 2f);
            }
        }
    }

    private void DrawField(DrawingHandleScreen handle, Vector2 position, ProtoId<ResearchFieldPrototype> field, float alpha)
    {
        var (texture, color) = GetVisual(field);
        if (texture != null)
        {
            var size = new Vector2(IconSize * UIScale);
            handle.DrawTextureRect(texture, UIBox2.FromDimensions(position - size / 2f, size), Color.White.WithAlpha(alpha));
            return;
        }

        // Залитый круг движок переводит из sRGB дважды, без поправки он темнее, чем в списке данных.
        handle.DrawCircle(position, Radius * 0.6f, Color.ToSrgb(color).WithAlpha(alpha));
        if (PaperMode)
            DrawRing(handle, position, Radius * 0.6f, PaperInk, 2f);
    }

    private void DrawHoverName(DrawingHandleScreen handle, Vector2 center)
    {
        if (_hoverCell is not { } cell || !_placed.TryGetValue(cell, out var field))
            return;

        if (!MathHelper.CloseTo(_fontScale, UIScale))
        {
            _fontScale = UIScale;
            _font = MakeFont(_fontScale);
        }

        var position = center + ToOffset(cell, Radius) + new Vector2(-Radius * 0.8f, Radius + 2f);
        var color = PaperMode ? PaperInk : _endpoints.Contains(cell) ? EndpointColor : Color.White;
        handle.DrawString(_font, position, Loc.GetString(_proto.Index(field).Name), color);
    }

    private (Texture? Texture, Color Color) GetVisual(ProtoId<ResearchFieldPrototype> field)
    {
        if (_visuals.TryGetValue(field, out var visual))
            return visual;

        var proto = _proto.Index(field);
        visual = (proto.HexSprite is { } sprite ? _sprites.Frame0(sprite) : null, proto.Color);
        _visuals[field] = visual;
        return visual;
    }

    private bool IsValidTarget(Vector2i cell)
    {
        return !ReadOnly &&
               _brush is { } brush &&
               CanAfford(brush) &&
               !_placed.ContainsKey(cell) &&
               IsRelatedToNeighbor(cell, brush);
    }

    private bool IsRelatedToNeighbor(Vector2i cell, ProtoId<ResearchFieldPrototype> field)
    {
        foreach (var direction in MosaicBoard.Directions)
        {
            if (_placed.TryGetValue(cell + direction, out var other) && _mosaic.AreFieldsRelated(field, other))
                return true;
        }

        return false;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        var cell = ToCell(args.RelativePixelPosition);
        _hoverCell = _cells.Contains(cell) ? cell : null;
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hoverCell = null;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (ReadOnly || args.Function != EngineKeyFunctions.UIClick)
            return;

        var cell = ToCell(args.RelativePixelPosition);
        if (!_cells.Contains(cell) || _endpoints.Contains(cell))
            return;

        // Показываем результат сразу, сервер пришлёт настоящее состояние следом.
        if (_placed.Remove(cell))
        {
            OnRemoveRequest?.Invoke(cell);
        }
        else if (_brush is { } field && CanAfford(field))
        {
            _placed[cell] = field;
            _data[field] -= CellCost;
            OnPlaceRequest?.Invoke(cell, field);
        }
        else
        {
            return;
        }

        Recalculate();
        OnChanged?.Invoke();
        args.Handle();
    }

    private static Vector2 ToOffset(Vector2i cell, float radius)
    {
        return new Vector2(radius * MathF.Sqrt(3f) * (cell.X + cell.Y / 2f), radius * 1.5f * cell.Y);
    }

    private Vector2i ToCell(Vector2 position)
    {
        var offset = (position - PixelSize / 2f) / Radius;
        var q = MathF.Sqrt(3f) / 3f * offset.X - offset.Y / 3f;
        var r = 2f / 3f * offset.Y;
        var s = -q - r;

        var roundQ = MathF.Round(q);
        var roundR = MathF.Round(r);
        var roundS = MathF.Round(s);
        var errorQ = MathF.Abs(roundQ - q);
        var errorR = MathF.Abs(roundR - r);
        var errorS = MathF.Abs(roundS - s);

        if (errorQ > errorR && errorQ > errorS)
            roundQ = -roundR - roundS;
        else if (errorR > errorS)
            roundR = -roundQ - roundS;

        return new Vector2i((int) roundQ, (int) roundR);
    }

    private void DrawHex(DrawingHandleScreen handle, Vector2 center, Color? outline, Color? fill)
    {
        for (var i = 0; i < 6; i++)
        {
            var angle = MathF.PI / 180f * (60f * i - 30f);
            _corners[i] = center + new Vector2(Radius * MathF.Cos(angle), Radius * MathF.Sin(angle));
        }

        if (fill is { } color)
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _corners, color);

        if (outline is not { } line)
            return;

        for (var i = 0; i < 6; i++)
        {
            DrawThickLine(handle, _corners[i], _corners[(i + 1) % 6], line, OutlineWidth);
        }
    }

    private void DrawThickLine(DrawingHandleScreen handle, Vector2 from, Vector2 to, Color color, float width)
    {
        var direction = to - from;
        if (direction.LengthSquared() < 0.001f)
            return;

        direction = Vector2.Normalize(direction);
        var side = new Vector2(-direction.Y, direction.X) * (width * UIScale / 2f);
        _quad[0] = from + side;
        _quad[1] = from - side;
        _quad[2] = to - side;
        _quad[3] = to + side;
        // Как и залитый круг, примитивы переводятся из sRGB дважды.
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _quad, Color.ToSrgb(color));
    }

    private void DrawRing(DrawingHandleScreen handle, Vector2 center, float radius, Color color, float thickness)
    {
        var steps = Math.Max(1, (int) MathF.Round(thickness * UIScale));
        for (var i = 0; i < steps; i++)
        {
            handle.DrawCircle(center, radius - i, Color.ToSrgb(color), false);
        }
    }
}
