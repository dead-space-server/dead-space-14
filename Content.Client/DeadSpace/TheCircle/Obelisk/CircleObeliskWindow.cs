// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.DeadSpace.TheCircle.Obelisk;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.TheCircle.Obelisk;

/// <summary>The open tab and the chosen item belong to this client only, the stock and the made items are shared.</summary>
public sealed partial class CircleObeliskWindow : BaseWindow
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IResourceCache _resources = default!;

    private static readonly Color Pit = Color.FromHex("#0b0607");
    private static readonly Color Stone = Color.FromHex("#150b0d");
    private static readonly Color Clot = Color.FromHex("#2c0a0f");
    private static readonly Color Dry = Color.FromHex("#5a1219");
    private static readonly Color Blood = Color.FromHex("#b0121e");
    private static readonly Color Fresh = Color.FromHex("#e0202c");
    private static readonly Color Bone = Color.FromHex("#e2d3bd");
    private static readonly Color Ash = Color.FromHex("#a89083");
    private static readonly Color Lacking = Color.FromHex("#ff6a6f");

    private static readonly Vector2 WindowSize = new(1064, 730);
    private const float HeaderHeight = 62;

    private readonly VectorFont _tabFont;
    private readonly VectorFont _sectionFont;
    private readonly VectorFont _nameFont;
    private readonly Dictionary<CircleObeliskPath, ObeliskButton> _tabs = new();
    private readonly Dictionary<string, StockSlot> _slots = new();
    private readonly Dictionary<string, RecipeNode> _nodes = new();
    private readonly CircleObeliskTree _tree;
    private readonly PanelContainer _picture;
    private readonly Label _name;
    private readonly RichTextLabel _description;
    private readonly BoxContainer _cost;
    private readonly RichTextLabel _status;
    private readonly BoxContainer _progress;
    private readonly Label _progressText;
    private readonly ProgressBar _progressBar;
    private readonly ObeliskButton _make;

    private CircleObeliskState _state = new(new(), new(), new(), new());
    private CircleObeliskPath _path = CircleObeliskPath.Blood;
    private CircleObeliskRecipePrototype? _selected;

    public event Action<ProtoId<CircleObeliskRecipePrototype>>? Craft;
    public event Action<ProtoId<CircleObeliskResourcePrototype>>? Smelt;

    public CircleObeliskWindow()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        Resizable = false;
        SetSize = WindowSize;

        var still = _config.GetCVar(CCVars.ReducedMotion);
        var font = _resources.GetResource<FontResource>("/Fonts/CormorantSC/CormorantSC-Bold.ttf");
        _tabFont = new VectorFont(font, 16);
        _sectionFont = new VectorFont(font, 16);
        _nameFont = new VectorFont(font, 18);

        var root = Panel(Pit, Dry, 2);
        AddChild(root);
        root.AddChild(new BloodDrips());

        var content = Column(8);
        content.Margin = new Thickness(14, 0, 14, 14);
        root.AddChild(content);

        var header = new Control { MinHeight = HeaderHeight, MaxHeight = HeaderHeight };
        header.AddChild(new Label
        {
            Text = Loc.GetString("circle-obelisk-title"),
            FontOverride = new VectorFont(font, 25),
            FontColorOverride = Bone,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        });
        var close = new ObeliskButton("×", null)
        {
            SetSize = new Vector2(32, 32),
            HorizontalAlignment = HAlignment.Right,
            VerticalAlignment = VAlignment.Center,
        };
        close.OnPressed += _ => Close();
        header.AddChild(close);
        content.AddChild(header);

        var tabs = Row(8);
        foreach (var path in Enum.GetValues<CircleObeliskPath>())
        {
            var tab = new ObeliskButton(Loc.GetString($"circle-obelisk-path-{path.ToString().ToLowerInvariant()}"), _tabFont)
            {
                MinHeight = 44,
                HorizontalExpand = true,
            };
            tab.OnPressed += _ => OpenPath(path);
            _tabs.Add(path, tab);
            tabs.AddChild(tab);
        }
        content.AddChild(tabs);

        var body = Row(10);
        body.VerticalExpand = true;
        content.AddChild(body);

        body.AddChild(BuildStock());

        var treePanel = Panel(Pit, Clot, 1);
        treePanel.HorizontalExpand = true;
        var treeScroll = new ScrollContainer { HScrollEnabled = false };
        _tree = new CircleObeliskTree(still) { HorizontalAlignment = HAlignment.Center };
        treeScroll.AddChild(_tree);
        treePanel.AddChild(treeScroll);
        body.AddChild(treePanel);

        var info = Panel(Stone, Clot, 1);
        info.SetWidth = 244;
        var infoContent = Column(8);
        infoContent.Margin = new Thickness(10);
        info.AddChild(infoContent);
        body.AddChild(info);

        _picture = Panel(Pit, Clot, 1);
        _picture.MinHeight = 112;
        infoContent.AddChild(_picture);
        _name = new Label { FontOverride = _nameFont, FontColorOverride = Bone, ClipText = true, MouseFilter = MouseFilterMode.Pass };
        infoContent.AddChild(_name);

        var details = Column(8);
        _description = new RichTextLabel();
        details.AddChild(_description);
        details.AddChild(Heading("circle-obelisk-price"));
        _cost = Column(4);
        details.AddChild(_cost);
        var detailsScroll = new ScrollContainer { HScrollEnabled = false, VerticalExpand = true };
        detailsScroll.AddChild(details);
        infoContent.AddChild(detailsScroll);

        _status = new RichTextLabel();
        infoContent.AddChild(_status);

        _progress = Column(3);
        _progressText = new Label { FontColorOverride = Bone, ClipText = true };
        _progressBar = new ProgressBar
        {
            MinHeight = 10,
            MaxValue = 1,
            BackgroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = Pit },
            ForegroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = Fresh },
        };
        _progress.AddChild(_progressText);
        _progress.AddChild(_progressBar);
        infoContent.AddChild(_progress);

        _make = new ObeliskButton(Loc.GetString("circle-obelisk-make"), _tabFont) { MinHeight = 46, Active = true };
        _make.OnPressed += _ =>
        {
            if (_selected != null)
                Craft?.Invoke(_selected.ID);
        };
        infoContent.AddChild(_make);

        if (!still)
            AddChild(new BloodFlood());

        OpenPath(_path);
    }

    protected override DragMode GetDragModeFor(Vector2 position)
    {
        return position.Y <= HeaderHeight ? DragMode.Move : DragMode.None;
    }

    protected override void Opened()
    {
        base.Opened();

        // The columns scroll if the game's window is smaller.
        if (Parent is { Width: > 0, Height: > 0 } parent)
            SetSize = Vector2.Min(WindowSize, parent.Size);
    }

    public void Present(CircleObeliskState state)
    {
        _state = state;
        Refresh();
    }

    private ScrollContainer BuildStock()
    {
        var panel = Panel(Stone, Clot, 1);
        var column = Column(6);
        column.Margin = new Thickness(8);
        panel.AddChild(column);

        var resources = _prototypes.EnumeratePrototypes<CircleObeliskResourcePrototype>().OrderBy(resource => resource.Order).ToList();
        foreach (var flesh in new[] { false, true })
        {
            column.AddChild(Heading(flesh ? "circle-obelisk-flesh" : "circle-obelisk-ore"));
            var grid = new GridContainer { Columns = 2, HSeparationOverride = 4, VSeparationOverride = 4 };
            foreach (var resource in resources.Where(resource => resource.Flesh == flesh))
            {
                var slot = new StockSlot(resource);
                slot.OnPressed += _ => Smelt?.Invoke(resource.ID);
                _slots.Add(resource.ID, slot);
                grid.AddChild(slot);
            }
            column.AddChild(grid);
        }

        var scroll = new ScrollContainer { HScrollEnabled = false, SetWidth = 224 };
        scroll.AddChild(panel);
        return scroll;
    }

    private void OpenPath(CircleObeliskPath path)
    {
        _path = path;
        foreach (var (key, tab) in _tabs)
        {
            tab.Active = key == path;
        }

        _tree.Clear();
        _nodes.Clear();
        var recipes = _prototypes.EnumeratePrototypes<CircleObeliskRecipePrototype>()
            .Where(recipe => recipe.Path == path)
            .OrderBy(recipe => recipe.Position.Y)
            .ThenBy(recipe => recipe.Position.X)
            .ToList();
        foreach (var recipe in recipes)
        {
            var node = new RecipeNode(recipe.Product);
            node.OnPressed += _ => Select(recipe);
            _nodes.Add(recipe.ID, node);
            _tree.AddNode(node, recipe.Position, Loc.GetString(recipe.Name), VeinStart(recipe, recipes)?.Position);
        }

        if (recipes.Count > 0)
            Select(recipes[0]);
    }

    /// <summary>
    /// The recipe the vein comes from. Ammunition requires a weapon of another tab, so it follows the weapons' own order.
    /// Null for the obelisk itself.
    /// </summary>
    private CircleObeliskRecipePrototype? VeinStart(
        CircleObeliskRecipePrototype recipe,
        List<CircleObeliskRecipePrototype> shown)
    {
        if (recipe.Requires is not { } required)
            return null;

        if (shown.Find(other => other.ID == required.Id) is { } parent)
            return parent;

        return _prototypes.Index(required).Requires is { } before
            ? shown.Find(other => other.Requires == before)
            : null;
    }

    private void Select(CircleObeliskRecipePrototype recipe)
    {
        _selected = recipe;
        var product = _prototypes.Index(recipe.Product);
        _picture.RemoveAllChildren();
        _picture.AddChild(Picture(recipe.Product, new Vector2(200, 100)));
        _name.Text = Loc.GetString(recipe.Name);
        _name.ToolTip = product.Name;
        _description.SetMessage(FormattedMessage.FromUnformatted(product.Description), Ash);

        _cost.RemoveAllChildren();
        foreach (var (id, _) in recipe.Cost)
        {
            _cost.AddChild(new CostRow(_prototypes.Index(id)));
        }

        Refresh();
    }

    private void Refresh()
    {
        foreach (var (id, slot) in _slots)
        {
            slot.Refresh(_state.Stored.GetValueOrDefault(id), _selected?.Cost.ContainsKey(id) == true);
        }

        foreach (var (id, node) in _nodes)
        {
            var recipe = _prototypes.Index<CircleObeliskRecipePrototype>(id);
            var open = CircleObeliskRules.IsOpen(recipe.Requires, _state.Made) &&
                       CircleObeliskRules.Left(recipe, _state.Ordered) != 0;
            node.Refresh(open, CircleObeliskRules.Gathered(_state.Stored, recipe.Cost), recipe == _selected);
            _tree.SetLive(node, open);
        }

        if (_selected is not { } selected)
            return;

        foreach (var row in _cost.Children.OfType<CostRow>())
        {
            row.Refresh(_state.Stored.GetValueOrDefault(row.Resource), selected.Cost[row.Resource]);
        }

        var opened = CircleObeliskRules.IsOpen(selected.Requires, _state.Made);
        var paid = CircleObeliskRules.Gathered(_state.Stored, selected.Cost) >= 1f;
        var left = CircleObeliskRules.Left(selected, _state.Ordered);
        _make.Disabled = !opened || !paid || left == 0;
        var status = string.Empty;
        if (!opened && selected.Requires is { } required)
            status = Loc.GetString("circle-obelisk-locked", ("name", Loc.GetString(_prototypes.Index(required).Name)));
        else if (left == 0)
            status = Loc.GetString("circle-obelisk-sold-out");
        else if (!paid)
            status = Loc.GetString("circle-obelisk-poor");
        else
            status = Loc.GetString("circle-obelisk-time", ("seconds", (int) selected.Time.TotalSeconds));

        if (left > 0)
            status += "\n" + Loc.GetString("circle-obelisk-left", ("left", left.Value), ("limit", selected.Limit!.Value));

        _status.SetMessage(FormattedMessage.FromUnformatted(status), Bone);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        var user = _entities.GetNetEntity(_player.LocalEntity);
        CircleObeliskJob? current = null;
        var waiting = -1;
        foreach (var job in _state.Jobs)
        {
            if (job.User != user)
                continue;

            current ??= job;
            waiting++;
        }

        _progress.Visible = current != null;
        if (current == null)
            return;

        var recipe = _prototypes.Index(current.Recipe);
        var left = current.End is { } end ? Math.Max(0, (end - _timing.CurTime).TotalSeconds) : recipe.Time.TotalSeconds;
        _progressBar.Value = recipe.Time > TimeSpan.Zero ? 1f - (float) (left / recipe.Time.TotalSeconds) : 1f;
        _progressText.Text = Loc.GetString("circle-obelisk-progress",
            ("name", Loc.GetString(recipe.Name)), ("seconds", (int) Math.Ceiling(left)), ("waiting", waiting));
    }

    private Label Heading(string text) => new()
    {
        Text = Loc.GetString(text),
        FontOverride = _sectionFont,
        FontColorOverride = Bone,
    };

    private static BoxContainer Row(int separation) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Horizontal,
        SeparationOverride = separation,
    };

    private static BoxContainer Column(int separation) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        SeparationOverride = separation,
    };

    private static StyleBoxFlat Box(Color background, Color border, float thickness) => new()
    {
        BackgroundColor = background,
        BorderColor = border,
        BorderThickness = new Thickness(thickness),
    };

    private static PanelContainer Panel(Color background, Color border, float thickness) => new()
    {
        PanelOverride = Box(background, border, thickness),
    };

    private static EntityPrototypeView Picture(EntProtoId entity, Vector2 size)
    {
        var view = new EntityPrototypeView
        {
            SetSize = size,
            Stretch = SpriteView.StretchMode.Fill,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
        };
        view.SetPrototype(entity);
        return view;
    }

    private sealed class ObeliskButton : ContainerButton
    {
        private readonly Label? _label;
        private bool _active;

        /// <summary>Filled with blood: the open tab or the main button.</summary>
        public bool Active
        {
            get => _active;
            set
            {
                _active = value;
                DrawModeChanged();
            }
        }

        public ObeliskButton(string text, Font? font)
        {
            _label = new Label
            {
                Text = text,
                FontOverride = font,
                HorizontalAlignment = HAlignment.Center,
                VerticalAlignment = VAlignment.Center,
                MouseFilter = MouseFilterMode.Ignore,
            };
            AddChild(_label);
            DrawModeChanged();
        }

        protected override void DrawModeChanged()
        {
            base.DrawModeChanged();

            // Also called by the base constructor.
            if (_label == null)
                return;

            var hover = DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed;
            if (Disabled)
                StyleBoxOverride = Box(Clot, Dry, 1);
            else if (Active)
                StyleBoxOverride = Box(hover ? Fresh : Blood, Fresh, 1);
            else
                StyleBoxOverride = Box(Stone, hover ? Fresh : Dry, 1);

            _label.FontColorOverride = Disabled || !Active && !hover ? Ash : Bone;
        }
    }

    /// <summary>One resource of the stock. An ore is smelted by a press.</summary>
    private sealed class StockSlot : ContainerButton
    {
        private readonly Label _amount;
        private readonly bool _smelts;

        public StockSlot(CircleObeliskResourcePrototype resource)
        {
            _smelts = resource.Smelted != null;
            SetSize = new Vector2(100, 44);
            var row = Row(2);
            row.MouseFilter = MouseFilterMode.Ignore;
            row.AddChild(Picture(resource.Icon, new Vector2(34, 34)));
            var text = Column(-4);
            text.VerticalAlignment = VAlignment.Center;
            text.MouseFilter = MouseFilterMode.Ignore;
            _amount = new Label { MouseFilter = MouseFilterMode.Ignore };
            text.AddChild(_amount);
            text.AddChild(new Label
            {
                Text = Loc.GetString(resource.Name),
                FontColorOverride = Ash,
                ClipText = true,
                SetWidth = 58,
                MouseFilter = MouseFilterMode.Ignore,
            });
            row.AddChild(text);
            AddChild(row);
            ToolTip = Loc.GetString(resource.Name) +
                      (_smelts ? "\n" + Loc.GetString("circle-obelisk-smelt") : string.Empty);
        }

        public void Refresh(int amount, bool needed)
        {
            _amount.Text = amount.ToString();
            _amount.FontColorOverride = amount > 0 ? Bone : Ash;
            Disabled = !_smelts || amount == 0;
            StyleBoxOverride = Box(Pit, needed ? Fresh : Clot, 1);
        }
    }

    private sealed class CostRow : PanelContainer
    {
        public readonly ProtoId<CircleObeliskResourcePrototype> Resource;
        private readonly Label _amount;

        public CostRow(CircleObeliskResourcePrototype resource)
        {
            Resource = resource.ID;
            PanelOverride = Box(Pit, Clot, 1);
            var row = Row(4);
            row.Margin = new Thickness(2, 1, 8, 1);
            row.AddChild(Picture(resource.Icon, new Vector2(28, 28)));
            row.AddChild(new Label { Text = Loc.GetString(resource.Name), FontColorOverride = Bone, HorizontalExpand = true });
            _amount = new Label();
            row.AddChild(_amount);
            AddChild(row);
        }

        public void Refresh(int have, int need)
        {
            _amount.Text = $"{have} / {need}";
            _amount.FontColorOverride = have >= need ? Bone : Lacking;
        }
    }

    /// <summary>An item of the tree. The blood in it rises with the gathered part of the price.</summary>
    public sealed class RecipeNode : ContainerButton
    {
        public static readonly Vector2 NodeSize = new(100, 72);

        private readonly Control _shade;
        private bool _open;
        private bool _chosen;
        private float _share;

        public RecipeNode(EntProtoId product)
        {
            SetSize = NodeSize;
            StyleBoxOverride = new StyleBoxEmpty();
            AddChild(Picture(product, NodeSize - new Vector2(8, 8)));
            _shade = new PanelContainer
            {
                PanelOverride = new StyleBoxFlat { BackgroundColor = Pit.WithAlpha(0.72f) },
                Margin = new Thickness(3),
                MouseFilter = MouseFilterMode.Ignore,
            };
            AddChild(_shade);
        }

        public void Refresh(bool open, float share, bool chosen)
        {
            _open = open;
            _share = share;
            _chosen = chosen;
            _shade.Visible = !open;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);

            var box = (UIBox2) PixelSizeBox;
            var ready = _open && _share >= 1f;
            var hover = DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed;
            var border = _chosen ? Bone : hover ? Ash : ready ? Fresh : _open ? Dry : Clot;
            var edge = (_chosen ? 3 : 2) * UIScale;
            handle.DrawRect(box, border);

            var inside = new UIBox2(box.Left + edge, box.Top + edge, box.Right - edge, box.Bottom - edge);
            handle.DrawRect(inside, Stone);
            if (!_open || _share <= 0f)
                return;

            var top = inside.Bottom - inside.Height * _share;
            handle.DrawRect(new UIBox2(inside.Left, top, inside.Right, inside.Bottom), Color.FromHex("#6d0d16"));
            handle.DrawRect(new UIBox2(inside.Left, top, inside.Right, Math.Min(top + 2 * UIScale, inside.Bottom)), Fresh);
        }
    }

    private static float Noise(float seed)
    {
        var value = MathF.Sin(seed * 99.7f) * 43758.5f;
        return value - MathF.Floor(value);
    }

    /// <summary>Blood hanging from the upper edge, short in the middle so as not to cover the title.</summary>
    private sealed class BloodDrips : Control
    {
        private const float Pixel = 4;

        public BloodDrips()
        {
            MouseFilter = MouseFilterMode.Ignore;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            var pixel = Pixel * UIScale;
            var columns = (int) (PixelWidth / pixel);
            var dark = Color.FromHex("#7d0d17");
            for (var x = 0; x < columns; x++)
            {
                var height = MathF.Round(3 + MathF.Sin(x * 0.13f) * 1.5f + MathF.Sin(x * 0.041f) * 2);
                handle.DrawRect(UIBox2.FromDimensions(new Vector2(x, 0) * pixel, new Vector2(1, height) * pixel), dark);
            }

            for (var i = 0; i < 26; i++)
            {
                var x = MathF.Floor(Noise(i + 3) * (columns - 4));
                var edge = Math.Abs(x * 2 / columns - 1);
                if (edge < 0.35f)
                    continue;

                var height = 5 + MathF.Floor(Noise(i + 40) * (7 + 12 * edge));
                handle.DrawRect(UIBox2.FromDimensions(new Vector2(x, 0) * pixel, new Vector2(3, height) * pixel), dark);
                handle.DrawRect(UIBox2.FromDimensions(new Vector2(x + 1, 1) * pixel, new Vector2(1, height - 2) * pixel), Blood);
            }
        }
    }

    /// <summary>Blood floods the window as it opens, then runs down and is gone.</summary>
    private sealed class BloodFlood : Control
    {
        private const int Columns = 65;
        private const float Duration = 2.1f;
        private float _time;

        public BloodFlood()
        {
            MouseFilter = MouseFilterMode.Ignore;
        }

        protected override void FrameUpdate(FrameEventArgs args)
        {
            base.FrameUpdate(args);
            _time += args.DeltaSeconds;
            if (_time >= Duration)
                Visible = false;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            var width = PixelWidth / (float) Columns;
            for (var i = 0; i < Columns; i++)
            {
                var delay = Noise(i + 7) * 0.38f;
                var fall = Math.Max(0, _time - delay);
                var bottom = Math.Min(1.02f, fall * fall * 2.4f * (0.5f + 0.5f * Noise(i + 9)) + 0.04f) * PixelHeight;
                var drain = Math.Max(0, _time - 0.95f - delay * 0.8f);
                var top = _time < 0.95f ? 0 : drain * drain * 2.4f * PixelHeight;
                if (top >= bottom)
                    continue;

                handle.DrawRect(new UIBox2(i * width, top, (i + 1) * width, bottom), Color.FromHex(i % 3 == 0 ? "#8f101b" : "#7d0d17"));
                if (bottom < PixelHeight)
                    handle.DrawRect(new UIBox2((i + 0.25f) * width, bottom - 3 * UIScale, (i + 0.75f) * width, bottom), Fresh);
            }
        }
    }
}
