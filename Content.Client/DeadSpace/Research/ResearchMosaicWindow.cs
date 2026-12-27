// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Research;

/// <summary>Окно решения матрицы: данные, черновой расчёт и поле.</summary>
public sealed partial class ResearchMosaicWindow : FancyWindow
{
    public event Action? OnSubmit;
    public event Action? OnClear;
    public event Action<Vector2i, ProtoId<ResearchFieldPrototype>>? OnPlaceRequest;
    public event Action<Vector2i>? OnRemoveRequest;
    public event Action<ProtoId<ResearchFieldPrototype>, ProtoId<ResearchFieldPrototype>, int>? OnCombine;

    private static readonly Color Accent = Color.FromHex("#c68cfa");
    private static readonly Color StatusOk = Color.FromHex("#7cc47f");
    private static readonly Color StatusErr = Color.FromHex("#e0a34f");

    private const int BulkCombine = 10;

    [Dependency] private IEntityManager _ent = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly SharedResearchMosaicSystem _mosaic;

    private readonly Label _techLabel;
    private readonly Label _targetLabel;
    private readonly HexGridControl _hex;
    private readonly RichTextLabel _statusLabel;
    private readonly Button _submitButton;
    private readonly Button _clearButton;
    private readonly BoxContainer _brushStrip;
    private readonly List<Button> _brushButtons = new();
    private readonly Dictionary<ProtoId<ResearchFieldPrototype>, (Button Button, Label Count)> _brushInfo = new();
    private readonly CombinerHexControl _combiner;
    private readonly Button _combineButton;
    private readonly Button _combineBulkButton;
    private Dictionary<ProtoId<ResearchFieldPrototype>, int> _lastData = new();
    private ResearchFieldTableWindow? _table;

    private ProtoId<ResearchFieldPrototype>? _selectedBrush;
    private bool _editable;

    public ResearchMosaicWindow()
    {
        IoCManager.InjectDependencies(this);
        _mosaic = _ent.System<SharedResearchMosaicSystem>();

        Title = Loc.GetString("research-mosaic-window-title");
        MinSize = new Vector2(940, 540);
        SetSize = new Vector2(1080, 680);

        _hex = new HexGridControl { HorizontalExpand = true, VerticalExpand = true };
        _hex.OnPlaceRequest += (cell, field) => OnPlaceRequest?.Invoke(cell, field);
        _hex.OnRemoveRequest += cell => OnRemoveRequest?.Invoke(cell);
        _hex.OnChanged += () =>
        {
            UpdateButtons();
            UpdateBrushAvailability();
        };

        var left = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            MinWidth = 300,
        };

        var techBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2 };
        _techLabel = new Label { Text = Loc.GetString("research-mosaic-no-printout"), StyleClasses = { "LabelBig" } };
        _targetLabel = new Label { StyleClasses = { "LabelSubText" }, Visible = false };
        techBox.AddChild(_techLabel);
        techBox.AddChild(_targetLabel);
        left.AddChild(MakeSection(Loc.GetString("research-mosaic-tech-header"), techBox));

        _brushStrip = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        left.AddChild(MakeSection(Loc.GetString("research-mosaic-field-header"), _brushStrip));

        var tableButton = new Button { Text = Loc.GetString("research-field-table-open"), HorizontalExpand = true };
        tableButton.OnPressed += _ =>
        {
            _table ??= new ResearchFieldTableWindow();
            _table.OpenCentered();
        };
        left.AddChild(tableButton);

        _combiner = new CombinerHexControl(_proto) { GetBrush = () => _selectedBrush };
        _combiner.OnChanged += RefreshCombine;

        _combineButton = MakeCombineButton(1);
        _combineBulkButton = MakeCombineButton(BulkCombine);

        var combineBox = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        combineBox.AddChild(_combiner);
        var combineButtons = new BoxContainer { SeparationOverride = 6 };
        combineButtons.AddChild(_combineButton);
        combineButtons.AddChild(_combineBulkButton);
        combineBox.AddChild(combineButtons);
        left.AddChild(MakeSection(Loc.GetString("research-mosaic-draft-header"), combineBox));

        _clearButton = new Button
        {
            Text = Loc.GetString("research-mosaic-clear"),
            HorizontalExpand = true,
            Margin = new Thickness(0, 4, 0, 0),
            Disabled = true,
        };
        _clearButton.OnPressed += _ => OnClear?.Invoke();
        left.AddChild(_clearButton);

        _submitButton = new Button
        {
            Text = Loc.GetString("research-mosaic-submit"),
            HorizontalExpand = true,
            Margin = new Thickness(0, 4, 0, 0),
            Disabled = true,
        };
        _submitButton.OnPressed += _ => OnSubmit?.Invoke();
        left.AddChild(_submitButton);
        var leftScroll = new ScrollContainer { HScrollEnabled = false, MinWidth = 470, HorizontalExpand = false };
        leftScroll.AddChild(left);
        _statusLabel = new RichTextLabel { HorizontalExpand = true, MinSize = new Vector2(0, 22) };
        var boardBox = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 4,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        boardBox.AddChild(_hex);
        boardBox.AddChild(_statusLabel);
        var hexSection = MakeSection(Loc.GetString("research-mosaic-board-header"), boardBox, expand: true);

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 10,
            Margin = new Thickness(8),
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        root.AddChild(leftScroll);
        root.AddChild(hexSection);

        ContentsContainer.AddChild(root);
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();
        _table?.Close();
    }

    private Button MakeCombineButton(int amount)
    {
        var button = new Button
        {
            Text = Loc.GetString("research-mosaic-draft-button", ("amount", amount)),
            HorizontalExpand = true,
            Disabled = true,
        };
        button.OnPressed += _ =>
        {
            if (_combiner.A is { } a && _combiner.B is { } b)
                OnCombine?.Invoke(a, b, amount);
        };
        return button;
    }

    private void RebuildPalette(Dictionary<ProtoId<ResearchFieldPrototype>, int> data)
    {
        _brushStrip.RemoveAllChildren();
        _brushButtons.Clear();
        _brushInfo.Clear();

        void AddGroup(string headerLoc, int complexity)
        {
            var fields = data.Keys
                .Select(k => _proto.Index(k))
                .Where(f => _mosaic.GetComplexity(f) == complexity)
                .OrderBy(f => Loc.GetString(f.Name))
                .ToList();
            if (fields.Count == 0)
                return;

            _brushStrip.AddChild(new Label
            {
                Text = Loc.GetString(headerLoc),
                StyleClasses = { "LabelSubText" },
                FontColorOverride = Accent,
            });
            var cols = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 4 };
            var colL = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4, HorizontalExpand = true };
            var colR = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4, HorizontalExpand = true };
            cols.AddChild(colL);
            cols.AddChild(colR);
            for (var i = 0; i < fields.Count; i++)
                (i % 2 == 0 ? colL : colR).AddChild(MakeBrushButton(fields[i]));
            _brushStrip.AddChild(cols);
        }

        AddGroup("research-mosaic-group-fundamental", 0);
        AddGroup("research-mosaic-group-compound", 1);
        AddGroup("research-mosaic-group-complex", 2);
        if (_selectedBrush is { } sel && _brushInfo.TryGetValue(sel, out var info))
        {
            info.Button.Pressed = true;
            _hex.SetBrush(sel);
        }
        else
        {
            _selectedBrush = null;
            _hex.SetBrush(null);
        }
    }

    private Button MakeBrushButton(ResearchFieldPrototype field)
    {
        var id = new ProtoId<ResearchFieldPrototype>(field.ID);

        var swatch = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = field.Color },
            MinSize = new Vector2(14, 14),
            VerticalAlignment = Control.VAlignment.Center,
        };
        var name = new RichTextLabel { MaxWidth = 150, VerticalAlignment = Control.VAlignment.Center };
        name.SetMessage(FieldName(id));
        var count = new Label
        {
            Text = "0",
            StyleClasses = { "Monospace" },
            HorizontalExpand = true,
            HorizontalAlignment = Control.HAlignment.Right,
            VerticalAlignment = Control.VAlignment.Center,
        };

        var content = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        content.AddChild(swatch);
        content.AddChild(name);
        content.AddChild(count);

        var btn = new Button { ToolTip = FieldDescription(id), ToggleMode = true, HorizontalExpand = true, MinWidth = 120 };
        btn.AddChild(content);
        btn.OnToggled += _ =>
        {
            foreach (var b in _brushButtons)
                b.Pressed = false;
            btn.Pressed = true;
            _hex.SetBrush(id);
            _selectedBrush = id;
        };
        _brushButtons.Add(btn);
        _brushInfo[id] = (btn, count);
        return btn;
    }

    private void UpdateBrushAvailability()
    {
        foreach (var (field, (button, count)) in _brushInfo)
        {
            // Цена клетки не мешает выбрать область для чернового расчёта.
            count.Text = _hex.GetRemaining(field).ToString();
            button.Modulate = _hex.CanAfford(field) ? Color.White : Color.White.WithAlpha(0.6f);
        }
    }

    private void RefreshCombine()
    {
        if (_combiner.A is not { } a || _combiner.B is not { } b || a == b)
        {
            SetCombine(_combineButton, false, "research-mosaic-draft-hint");
            SetCombine(_combineBulkButton, false, "research-mosaic-draft-hint");
            return;
        }

        var pairs = Math.Min(_lastData.GetValueOrDefault(a), _lastData.GetValueOrDefault(b));
        SetCombine(_combineButton, pairs >= 1, "research-mosaic-draft-nodata");
        SetCombine(_combineBulkButton, pairs >= BulkCombine, "research-mosaic-draft-nodata");
    }

    private static void SetCombine(Button button, bool enabled, string reason)
    {
        button.Disabled = !enabled;
        button.ToolTip = enabled ? null : Loc.GetString(reason);
    }

    private Control MakeSection(string header, Control content, bool expand = false)
    {
        var inner = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            Margin = new Thickness(10),
            VerticalExpand = expand,
        };
        inner.AddChild(new Label { Text = header, StyleClasses = { "LabelHeading" }, FontColorOverride = Accent });
        inner.AddChild(new PanelContainer { StyleClasses = { "LowDivider" } });
        inner.AddChild(content);

        var panel = new PanelContainer
        {
            StyleClasses = { "PanelDark" },
            HorizontalExpand = expand,
            VerticalExpand = expand,
        };
        panel.AddChild(inner);
        return panel;
    }

    public void Update(ResearchMosaicBuiState state)
    {
        _lastData = state.Data;
        _proto.TryIndex(state.CurrentTech, out var tech);

        _hex.CellCost = tech == null ? 1 : _mosaic.GetCellCost(tech);
        _hex.SetData(state.Data);
        _hex.SetBoard(state.Board, state.Placement, tech != null && state.Board == null);
        _editable = tech != null && state.Board != null && !state.Fixed;
        _hex.ReadOnly = !_editable;

        _techLabel.Text = Loc.GetString(tech?.Name ?? "research-mosaic-no-printout");
        _targetLabel.Visible = tech != null && state.Board != null;
        if (tech != null && state.Board is { } board)
        {
            var ends = string.Join(" - ", board.Endpoints.Select(e => FieldName(e.Field)));
            _targetLabel.Text = Loc.GetString("research-mosaic-target", ("ends", ends), ("cost", _hex.CellCost));
        }

        _statusLabel.SetMessage(state.Status ?? string.Empty, state.StatusIsError ? StatusErr : StatusOk);
        RebuildPalette(state.Data);
        RefreshCombine();
        UpdateBrushAvailability();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _clearButton.Disabled = !_editable || !_hex.HasPlayerCells;
        _submitButton.Disabled = !_editable || !_hex.Solved;
        _submitButton.ToolTip = _editable && !_hex.Solved ? Loc.GetString("research-mosaic-hint-connect") : null;
    }

    private string FieldName(ProtoId<ResearchFieldPrototype> field)
    {
        return Loc.GetString(_proto.Index(field).Name);
    }

    private string? FieldDescription(ProtoId<ResearchFieldPrototype> field)
    {
        var desc = _proto.Index(field).Description;
        return string.IsNullOrEmpty(desc.Id) ? null : Loc.GetString(desc);
    }

    /// <summary>Два гнезда, в которые кладут области для чернового расчёта.</summary>
    private sealed class CombinerHexControl : Control
    {
        private const float HexRadius = 30f;
        private static readonly Color OutlineColor = Color.FromHex("#6a5f7a");
        private static readonly Color FillColor = Color.FromHex("#0b0810");
        private static readonly Color PlusColor = Color.FromHex("#c68cfa");

        private readonly IPrototypeManager _proto;
        private readonly Font _font;
        private readonly Font _nameFont;
        private readonly Vector2[] _corners = new Vector2[6];

        public ProtoId<ResearchFieldPrototype>? A;
        public ProtoId<ResearchFieldPrototype>? B;
        public Func<ProtoId<ResearchFieldPrototype>?>? GetBrush;
        public event Action? OnChanged;

        public CombinerHexControl(IPrototypeManager proto)
        {
            _proto = proto;
            var font = IoCManager.Resolve<IResourceCache>().GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf");
            _font = new VectorFont(font, 18);
            _nameFont = new VectorFont(font, 10);
            MinSize = new Vector2(0, 104);
            MouseFilter = MouseFilterMode.Stop;
        }

        private float R => HexRadius * UIScale;
        private Vector2 LeftCenter => new(PixelSize.X * 0.27f, R + 6 * UIScale);
        private Vector2 RightCenter => new(PixelSize.X * 0.73f, R + 6 * UIScale);

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);
            DrawSlot(handle, LeftCenter, A);
            DrawSlot(handle, RightCenter, B);
            handle.DrawString(_font, new Vector2(PixelSize.X / 2f - 5 * UIScale, LeftCenter.Y - 11 * UIScale), "+", UIScale, PlusColor);
        }

        private void DrawSlot(DrawingHandleScreen handle, Vector2 center, ProtoId<ResearchFieldPrototype>? field)
        {
            for (var i = 0; i < 6; i++)
            {
                var angle = MathF.PI / 180f * (60f * i - 30f);
                _corners[i] = center + new Vector2(R * MathF.Cos(angle), R * MathF.Sin(angle));
            }
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _corners, FillColor);
            for (var i = 0; i < 6; i++)
                handle.DrawLine(_corners[i], _corners[(i + 1) % 6], OutlineColor);

            if (field is not { } id)
                return;

            var proto = _proto.Index(id);
            // Залитый круг движок переводит из sRGB дважды, без поправки он темнее, чем в списке данных.
            handle.DrawCircle(center, R * 0.55f, Color.ToSrgb(proto.Color));

            var name = Loc.GetString(proto.Name);
            var size = handle.GetDimensions(_nameFont, name, UIScale);
            handle.DrawString(_nameFont, new Vector2(center.X - size.X / 2f, center.Y + R + 4 * UIScale), name, UIScale, Color.White);
        }

        protected override void KeyBindDown(GUIBoundKeyEventArgs args)
        {
            base.KeyBindDown(args);
            if (args.Function != EngineKeyFunctions.UIClick)
                return;
            if (GetBrush?.Invoke() is not { } brush)
                return;

            var p = args.RelativePixelPosition;
            if ((p - LeftCenter).Length() <= R)
            {
                A = brush;
                OnChanged?.Invoke();
                args.Handle();
            }
            else if ((p - RightCenter).Length() <= R)
            {
                B = brush;
                OnChanged?.Invoke();
                args.Handle();
            }
        }
    }
}
