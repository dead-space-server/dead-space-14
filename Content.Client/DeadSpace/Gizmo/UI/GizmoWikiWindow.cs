// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using static Content.Client.DeadSpace.Gizmo.UI.GizmoWikiCatalog;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiWindow : GizmoLabWindow
{
    private static readonly Color Ink = Color.FromHex("#0d131e");
    private static readonly Color Nav = Color.FromHex("#141d2b");
    private static readonly Color Tile = Color.FromHex("#1b2739");
    private static readonly Color Edge = Color.FromHex("#2a394f");
    private static readonly Color Light = Color.FromHex("#f0f5ff");
    private static readonly Color Soft = Color.FromHex("#aec1d8");
    private static readonly Color Muted = Color.FromHex("#899fb9");
    private static readonly Color Accent = Color.FromHex("#60e5cb");
    private static readonly Color Gold = Color.FromHex("#ffca7b");
    private static readonly Color Violet = Color.FromHex("#c3acff");
    private static readonly Color Sky = Color.FromHex("#83caff");
    private static readonly string[] Walkthrough = ["first", "wiring", "solder", "delay", "flash"];
    private static readonly List<string> Bookmarks = [];

    private readonly VectorFont _title = FontAt(21, true);
    private readonly VectorFont _heading = FontAt(15, true);
    private readonly VectorFont _bold = FontAt(12, true);
    private readonly VectorFont _sidebar = FontAt(11);
    private readonly VectorFont _normal = FontAt(12);
    private readonly VectorFont _small = FontAt(10);
    private readonly VectorFont _tag = FontAt(10, true);
    private readonly VectorFont _mono = new(IoCManager.Resolve<IResourceCache>()
        .GetResource<FontResource>("/EngineFonts/NotoSans/NotoSansMono-Regular.ttf"), 11);

    private readonly Dictionary<string, LinkButton> _sections = new();
    private readonly LineEdit _search = new() { HorizontalExpand = true, PlaceHolder = L("search") };
    private readonly BoxContainer _body = Column(16);
    private readonly WikiScroll _scroll = new() { HorizontalExpand = true, VerticalExpand = true, HScrollEnabled = false };
    private readonly BoxContainer _footer = new() { HorizontalExpand = true, SeparationOverride = 10 };
    private readonly LinkButton _back;
    private readonly LinkButton _forward;
    private readonly LinkButton _clear;
    private readonly LinkButton _saved;
    private readonly GizmoWikiCatalog _catalog;
    private readonly Action<int, string>? _lesson;
    private readonly Action? _nuggets;
    private readonly IReadOnlyList<GizmoTerminalPartInfo> _parts;
    private sealed record Visit(string Id, Vector2 Offset = default, int Results = 16);
    private readonly List<Visit> _history = [];
    private int _position = -1;
    private string? _topResult;
    internal string Current => _history[_position].Id;

    internal GizmoWikiWindow(Action<int, string>? lesson = null, IReadOnlyList<GizmoTerminalPartInfo>? parts = null,
        string topic = "", Action? nuggets = null)
    {
        _lesson = lesson;
        _nuggets = nuggets;
        _parts = parts?.ToArray() ?? [];
        _catalog = new GizmoWikiCatalog(IoCManager.Resolve<IPrototypeManager>(), _parts);
        SetSize = new Vector2(1100, 680);
        MinSize = new Vector2(810, 490);
        Contents.Margin = new Thickness(0);
        foreach (var panel in Children.OfType<PanelContainer>())
            panel.PanelOverride = new StyleBoxFlat(Ink);

        Title = L("window");
        WindowHeader.PanelOverride = Border(Nav, Edge, new Thickness(0, 0, 0, 1));
        TitleLabel.Visible = false;
        var header = Row(TitleLabel.Parent!, 8);
        header.SetPositionInParent(0);
        header.Margin = new Thickness(0, 11, 12, 11);
        var brand = Row(header, 0);
        brand.SetWidth = 216;
        brand.HorizontalExpand = false;
        brand.Margin = new Thickness(18, 0, 0, 0);
        brand.AddChild(new Symbol("parts", Accent, 27) { Margin = new Thickness(0, 0, 10, 0) });
        brand.AddChild(Line("Gizmos", Light, FontAt(18, true)));
        brand.AddChild(Line("Wiki", Accent, FontAt(18, true)));
        _back = ActionKey(header, "back", "", () => Move(-1), L("prev"));
        _forward = ActionKey(header, "next", "", () => Move(1), L("next"));

        var field = new BoxContainer { SeparationOverride = 7, Margin = new Thickness(11, 1, 4, 1) };
        Surface(header, field, Ink, Edge);
        field.AddChild(new Symbol("search", Soft));
        _search.StyleBoxOverride = new StyleBoxFlat(Color.Transparent);
        _search.OnTextChanged += _ => Find();
        _search.OnTextEntered += _ =>
        {
            if (_topResult != null)
                Navigate(_topResult);
        };
        field.AddChild(_search);
        _clear = ActionKey(field, "clear", "", ClearSearch, L("clear"));
        _saved = ActionKey(header, "save", L("saved"), () => Navigate("saved"), L("session"));
        _saved.Margin = new Thickness(6, 0, 6, 0);

        var split = Row(Contents, 0);
        var index = Column(1);
        index.Margin = new Thickness(10, 12, 10, 12);
        var side = new ScrollContainer { HScrollEnabled = false, VerticalExpand = true };
        side.AddChild(index);
        var sidebar = Surface(split, side, Nav);
        sidebar.HorizontalExpand = false;
        sidebar.SetWidth = 223;
        foreach (var id in Groups.Prepend("home"))
        {
            if (id is "hardware" or "parts")
            {
                var section = Row(index, 9);
                section.Margin = new Thickness(12, 11, 10, 5);
                section.AddChild(Line(L(id == "hardware" ? "guides" : "reference"), Muted, _tag));
                section.AddChild(Rule());
            }
            var key = Key(index, () => Navigate(id), Color.Transparent, true);
            key.ToolTip = L(id);
            var row = Row(key, 12);
            row.Margin = new Thickness(11, 6, 4, 6);
            row.AddChild(new Symbol(id, Tint(id)));
            row.AddChild(Line(L(id), Light, _sidebar, true));
            _sections.Add(id, key);
        }

        var view = Column(0);
        view.VerticalExpand = true;
        split.AddChild(view);
        _body.Margin = new Thickness(24, 16, 24, 12);
        _scroll.AddChild(_body);
        view.AddChild(_scroll);
        _footer.Margin = new Thickness(24, 11, 24, 11);
        Surface(view, _footer, Nav);
        Navigate("home");
        if (topic != "")
            Navigate(_catalog.Resolve(topic));
    }

    private static Color Tint(string id) => id switch
    {
        "terminal" or "script" or "vim" or "functions" or "samples" => Sky,
        "games" or "ui" or "widgets" => Violet,
        "hub" or "lessons" or "hardware" or "parts" => Gold,
        _ => Accent,
    };

    private static VectorFont FontAt(int size, bool bold = false) => new(IoCManager.Resolve<IResourceCache>().GetResource<FontResource>(
        bold ? "/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf" : "/Fonts/NotoSansDisplay/NotoSansDisplay-Regular.ttf"), size);

    private static StyleBoxFlat Border(Color fill, Color edge, Thickness border) =>
        new(fill) { BorderColor = edge, BorderThickness = border };

    private static PanelContainer Surface(Control parent, Control child, Color fill, Color? edge = null)
    {
        var panel = new PanelContainer
        {
            HorizontalExpand = true,
            PanelOverride = edge is { } line ? GizmoChrome.Frame(fill, line) : new StyleBoxFlat(fill),
        };
        panel.AddChild(child);
        parent.AddChild(panel);
        return panel;
    }

    private static PanelContainer Rule() => new()
    {
        PanelOverride = new StyleBoxFlat(Edge), SetHeight = 1, HorizontalExpand = true, VerticalAlignment = VAlignment.Center,
    };

    private static BoxContainer Column(int gap) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = gap, HorizontalExpand = true,
    };

    private static BoxContainer Row(Control parent, int gap)
    {
        var row = new BoxContainer { SeparationOverride = gap, HorizontalExpand = true };
        parent.AddChild(row);
        return row;
    }

    private Label Line(string text, Color color, VectorFont? font = null, bool fill = false) => new()
    {
        Text = text, FontOverride = font ?? _normal, FontColorOverride = color, HorizontalExpand = fill, ClipText = fill,
        VerticalAlignment = VAlignment.Center, MouseFilter = MouseFilterMode.Ignore,
    };

    private static void Paragraph(Control parent, string text, Color color)
    {
        var label = new RichTextLabel { HorizontalExpand = true, MouseFilter = MouseFilterMode.Ignore };
        label.SetMessage(text, color);
        parent.AddChild(label);
    }

    private sealed class LinkButton(Color background) : ContainerButton
    {
        public bool Active;
        public bool Underline;

        public void Refresh() => DrawModeChanged();

        protected override void DrawModeChanged()
        {
            base.DrawModeChanged();
            var hot = DrawMode == DrawModeEnum.Hover;
            var fill = Active ? Color.FromHex("#1b4144") : background;
            if (hot || DrawMode == DrawModeEnum.Pressed)
                fill = Color.InterpolateBetween(fill == Color.Transparent ? Nav : fill, Light, hot ? 0.1f : 0.16f);
            Modulate = Disabled ? Color.White.WithAlpha(0.35f) : Color.White;
            StyleBoxOverride = Border(fill, Active ? Accent : Color.Transparent,
                Underline ? new Thickness(0, 0, 0, 2) : new Thickness(2, 0, 0, 0));
        }
    }

    private static LinkButton Key(Control parent, Action action, Color fill, bool expand = false)
    {
        var key = new LinkButton(fill) { HorizontalExpand = expand };
        key.Refresh();
        key.OnPressed += _ => action();
        parent.AddChild(key);
        return key;
    }

    private LinkButton ActionKey(Control parent, string icon, string label, Action action, string? tip = null,
        bool primary = false, bool flat = false, bool expand = false)
    {
        var key = Key(parent, action, primary ? Accent : flat ? Color.Transparent : Tile, expand);
        key.ToolTip = tip;
        var color = primary ? Ink : flat ? Accent : Light;
        var row = Row(key, 8);
        row.Margin = new Thickness(flat ? 4 : 10, flat ? 3 : 7);
        if (icon != "" && icon != "next")
            row.AddChild(new Symbol(icon, color));
        if (label.Length != 0)
            row.AddChild(Line(label, color, primary ? _bold : _normal, expand));
        if (icon == "next")
            row.AddChild(new Symbol("next", color));
        return key;
    }

    private void Find()
    {
        var query = _search.Text;
        if (string.IsNullOrWhiteSpace(query))
        {
            ClearSearch();
            return;
        }

        if (Current.StartsWith('?'))
        {
            _history[_position] = new Visit("?" + query);
            _history.RemoveRange(_position + 1, _history.Count - _position - 1);
            Display();
        }
        else
            Navigate("?" + query);
    }

    private void ClearSearch()
    {
        _search.Text = "";
        if (Current.StartsWith('?'))
            Move(-1);
        _search.GrabKeyboardFocus();
    }

    private void Remember()
    {
        if (_position >= 0)
            _history[_position] = _history[_position] with { Offset = _scroll.GetScrollValue() };
    }

    internal void Navigate(string id)
    {
        if (_position >= 0 && Current == id)
            return;
        Remember();
        _history.RemoveRange(_position + 1, _history.Count - _position - 1);
        _history.Add(new Visit(id));
        if (_history.Count > 64)
            _history.RemoveAt(0);
        _position = _history.Count - 1;
        Display();
    }

    internal void Move(int delta)
    {
        if (_position + delta < 0 || _position + delta >= _history.Count)
            return;
        Remember();
        _position += delta;
        Display();
    }

    private void Display()
    {
        _body.RemoveAllChildren();
        _footer.RemoveAllChildren();
        _footer.Parent!.Visible = false;
        _back.Disabled = _position == 0;
        _forward.Disabled = _position == _history.Count - 1;
        _saved.Active = Current == "saved";
        _saved.Refresh();
        _topResult = null;
        _clear.Visible = Current.StartsWith('?');
        _search.Text = _clear.Visible ? Current[1..] : "";
        var page = _catalog.Pages.GetValueOrDefault(Current);
        var group = page?.Group == "" ? Current : page?.Group;
        foreach (var (id, button) in _sections)
        {
            button.Active = id == group;
            button.Refresh();
        }
        if (Current == "saved")
            Results(Bookmarks.Where(_catalog.Pages.ContainsKey).Select(id => _catalog.Pages[id]).ToArray(), true);
        else if (page == null)
            Results(_catalog.Search(_search.Text).ToArray(), false);
        else if (page.Id == "home")
            Home();
        else if (page.Group == "")
            Section(page);
        else
            Article(page);
        _scroll.Restore(_history[_position].Offset);
    }

    private sealed class WikiScroll : ScrollContainer
    {
        private Vector2? _pending;

        public void Restore(Vector2 value)
        {
            _pending = value;
            InvalidateArrange();
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize)
        {
            var size = base.ArrangeOverride(finalSize);
            if (_pending is not { } target)
                return size;
            _pending = null;
            if (target == GetScrollValue(true))
                return size;
            SetScrollValue(target);
            return base.ArrangeOverride(finalSize);
        }
    }
}
