// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow : GizmoLabWindow
{
    private static readonly Color Ink = Color.FromHex("#101113");
    private static readonly Color Tile = Color.FromHex("#1b1d21");
    private static readonly Color Edge = Color.FromHex("#303238");
    private static readonly Color Soft = Color.FromHex("#abafb8");
    private static readonly Color Orange = Color.FromHex("#ff9900");
    private static readonly Color Paper = Color.FromHex("#f4f4f5");
    private static readonly Color Green = Color.FromHex("#64dcb2");
    private static int _serial;
    private readonly Action<GizmoHubRequest> _send;
    private readonly Func<string, GizmoHubRequest?> _capture;
    private readonly Func<GizmoHubResult, bool> _load;
    private readonly string _mode;
    private readonly BoxContainer _nav = new() { SeparationOverride = 5 };
    private readonly BoxContainer _filters = new() { SeparationOverride = 6 };
    private readonly BoxContainer _main = new() { SeparationOverride = 12, VerticalExpand = true };
    private readonly BoxContainer _list = Column();
    private readonly BoxContainer _detail = Column(10);
    private readonly Label _status;
    private readonly LineEdit _file = new() { HorizontalExpand = true };
    private readonly LineEdit _search = new() { HorizontalExpand = true };
    private readonly LineEdit _title = new() { HorizontalExpand = true };
    private readonly VectorFont _brand = FontAt(20, true);
    private readonly VectorFont _heading = FontAt(17, true);
    private readonly VectorFont _bold = FontAt(12, true);
    private readonly VectorFont _text = FontAt(11);
    private readonly VectorFont _mono = new(IoCManager.Resolve<IResourceCache>()
        .GetResource<FontResource>("/EngineFonts/NotoSans/NotoSansMono-Regular.ttf"), 10);
    private GizmoWikiWindow? _wiki;
    private GizmoHubRequest? _pending;
    private GizmoHubCard[] _cards = [];
    private bool _more;
    private string _tab = "mine";
    private string _category = "";
    private int _page;
    private string _confirm = "";
    private readonly List<GizmoNugget> _packages = [];
    private bool _synced;
    private bool _curator;
    internal Action<GizmoHubRequest>? Saved;

    private static string L(string key) => Loc.GetString("gizmo-hub-" + key);
    private static VectorFont FontAt(int size, bool bold = false) => new(IoCManager.Resolve<IResourceCache>().GetResource<FontResource>(
        bold ? "/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf" : "/Fonts/NotoSansDisplay/NotoSansDisplay-Regular.ttf"), size);
    private static BoxContainer Column(int gap = 6) => new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = gap };
    private static BoxContainer Row(Control parent, int gap = 6)
    {
        var row = new BoxContainer { SeparationOverride = gap, HorizontalExpand = true };
        parent.AddChild(row);
        return row;
    }

    private Label Line(string text, Color color, bool fill = false, VectorFont? font = null) => new()
    {
        Text = text, FontColorOverride = color, FontOverride = font ?? _text, HorizontalExpand = fill,
        ClipText = fill, VerticalAlignment = VAlignment.Center, MouseFilter = MouseFilterMode.Ignore,
    };

    private static PanelContainer Surface(Control parent, Control content, Color tint, int gap, bool tall = false)
    {
        var panel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(tint),
            HorizontalExpand = true, VerticalExpand = tall, RectClipContent = true,
        };
        content.Margin = new Thickness(gap);
        panel.AddChild(content);
        parent.AddChild(panel);
        return panel;
    }

    private sealed class Key : Button
    {
        private readonly bool _primary;
        public Key(bool primary)
        {
            _primary = primary;
            Label.Margin = new Thickness(11, 5, 11, 5);
            DrawModeChanged();
        }

        protected override void DrawModeChanged()
        {
            base.DrawModeChanged();
            if (Label == null)
                return;
            var over = DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed;
            Label.FontColorOverride = _primary ? Ink : over ? Orange : Paper;
            StyleBoxOverride = new StyleBoxFlat(_primary ? over ? Color.FromHex("#ffb74c") : Orange :
                over ? Color.FromHex("#454545") : Edge);
        }
    }

    private Button Add(Control parent, string label, Action click, bool primary = false)
    {
        var button = new Key(primary) { Text = label, MinHeight = 30 };
        button.Label.FontOverride = primary ? _bold : _text;
        button.OnPressed += _ => click();
        parent.AddChild(button);
        return button;
    }

    private sealed class TabButton : ContainerButton
    {
        public bool Active;

        protected override void DrawModeChanged()
        {
            base.DrawModeChanged();
            var hot = DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed;
            StyleBoxOverride = new StyleBoxFlat(hot ? Edge : Ink)
            {
                BorderColor = Active ? Orange : hot ? Soft : Ink,
                BorderThickness = new Thickness(0, 0, 0, 2),
            };
        }

        public void UpdateStyle() => DrawModeChanged();
    }

    private void Tab(Control parent, string title, Action click, bool active)
    {
        var control = new TabButton { Active = active, MinHeight = 32 };
        control.UpdateStyle();
        var text = Line(title, active ? Orange : Paper, false, _bold);
        text.Margin = new Thickness(9, 4, 9, 5);
        control.AddChild(text);
        control.OnPressed += _ => click();
        parent.AddChild(control);
    }

    private static ScrollContainer Scroll(Control parent, Control child)
    {
        var scroll = new ScrollContainer { VerticalExpand = true, HorizontalExpand = true, HScrollEnabled = false };
        scroll.AddChild(child);
        parent.AddChild(scroll);
        return scroll;
    }

    public GizmoHubWindow(string mode, string name, Action<GizmoHubRequest> send,
        Func<string, GizmoHubRequest?> capture, Func<GizmoHubResult, bool> load)
    {
        _mode = mode;
        _send = send;
        _capture = capture;
        _load = load;
        Title = L("window");
        SetSize = new Vector2(1160, 738);
        MinSize = new Vector2(1000, 638);
        TitleLabel.FontColorOverride = Soft;
        WindowHeader.PanelOverride = new StyleBoxFlat(Ink);
        foreach (var panel in Children.OfType<PanelContainer>())
            panel.PanelOverride = new StyleBoxFlat(Ink);
        var root = Column(11);
        root.Margin = new Thickness(6, 0, 6, 4);
        Contents.AddChild(root);
        var header = Row(root, 0);
        header.AddChild(Line("Gizmo", Color.White, false, _brand));
        var logo = new PanelContainer { PanelOverride = new StyleBoxFlat(Orange) };
        logo.AddChild(Line(" HUB ", Ink, false, _brand));
        header.AddChild(logo);
        _nav.HorizontalExpand = true;
        _nav.Margin = new Thickness(15, 3, 0, 3);
        header.AddChild(_nav);
        _file.Text = name;
        _file.PlaceHolder = L("filename");
        _title.PlaceHolder = L("title");
        _search.PlaceHolder = L("search");
        _search.OnTextEntered += _ => Browse(_tab, _category, 0);
        root.AddChild(_filters);
        root.AddChild(_main);
        var footer = Row(root);
        _status = Line("", Orange, true);
        Add(footer, "GizmosWiki", () =>
        {
            _wiki?.Close();
            _wiki = new GizmoWikiWindow((category, key) => Learn(category, key), Parts);
            _wiki.OnClose += () => _wiki = null;
            _wiki.OpenCentered();
        });
        OnClose += () => _wiki?.Close();
        footer.AddChild(_status);
        footer.AddChild(Line("GIZMO  /  " + (mode == "" ? "PIXEL" : mode.ToUpperInvariant()), Soft, false, _mono));
    }

#if DEBUG
    internal void OpenSection(string action, GizmoHubCard card, GizmoHubResult current)
    {
        if (action is "stations" or "featured")
            Ask(new(action));
        else if (action == "issues")
            Ask(new("issues") { Repo = card.Id });
        else
            Description(card, current);
    }
#endif

    internal void Start(string category = "", string search = "")
    {
        if (category == "learn")
        {
            Learn();
            return;
        }
        _search.Text = search;
        Browse(category == "lib" ? "feed" : "mine", category, 0);
    }

    private void Browse(string tab, string category, int page)
    {
        if (_pending != null)
            return;
        Ask(new(tab) { Kind = category, Name = _search.Text.Trim(), Page = page, Sync = !_synced && tab is "mine" or "feed" });
    }

    private void Ask(GizmoHubRequest request)
    {
        if (_pending != null)
            return;
        if (request.Name.Length > 40 || request.Description.Length > GizmoHubRequest.MaxDescription || request.Description.Count(c => c == '\n') > 11 ||
            (request.Name + request.Description.Replace("\n", "")).Any(c => char.IsControl(c) || c is '[' or ']') ||
            request.Action is "new" or "fork" or "commit" && request.Name.Length == 0)
        {
            _status.Text = L("names");
            return;
        }
        request.Token = ++_serial;
        _confirm = "";
        _pending = request;
        _status.Text = L("waiting");
        _send(request);
    }

    private bool Confirm(string key, string which)
    {
        if (_confirm == key)
            return true;
        _confirm = key;
        _status.Text = L(which);
        return false;
    }

    private void Message(string title, string body, Action? retry = null)
    {
        _detail.RemoveAllChildren();
        _detail.AddChild(new Control { VerticalExpand = true });
        _detail.AddChild(Line(title, Orange, false, _heading));
        _detail.AddChild(Line(body, Paper));
        if (retry != null)
            Add(_detail, L("retry"), retry);
        _detail.AddChild(new Control { VerticalExpand = true });
    }

    internal static string ErrorText(GizmoHubResult result) =>
        result.Error == "hours"
            ? Loc.GetString("gizmo-hub-hours", ("hours", result.RequiredScienceHours))
            : L(result.Error);

    internal void Receive(GizmoHubResult result)
    {
        if (_pending is not { } sent || result.Token != sent.Token || sent.Action != result.Action)
            return;
        if (result.Packages != null)
        {
            if (!result.AppendPackages)
                _packages.Clear();
            _packages.AddRange(result.Packages);
            if (result.MorePackages)
                return;
            _synced = true;
        }
        _pending = null;
        _status.Text = "";
        if (result.Error != "")
        {
            _status.Text = ErrorText(result);
            _curator = false;
            if (result.Error is "disabled" or "login" or "invalid-hours" or "rules-changed" or
                "discord-disabled" or "discord" or "hours" or "offline" or "missing" ||
                _main.ChildCount == 0)
            {
                ResetView();
                _cards = [];
                Surface(_main, _detail, Tile, 24, true);
                Message(L("gate"), _status.Text, () => Start());
                Add(_detail, L("learn"), () => Learn(), true);
            }
            return;
        }
        _curator = result.Curator;
        if (result.Action == "stations")
        {
            Stations(result, sent.Page);
            return;
        }
        if (sent.Action is "pull" or "drop" or "libs")
        {
            Installed(sent.Name);
            return;
        }
        if (sent.Action == "take")
        {
            if (_load(result))
                Close();
            else
                _status.Text = L("incompatible");
            return;
        }
        var browsing = result.Action is "mine" or "feed" or "liked" or "top" or "featured";
        if (browsing)
        {
            _tab = sent.Action;
            _category = sent.Kind;
            _page = sent.Page;
            _cards = result.Cards;
            _more = result.More;
        }
        else if (result.Action is "delete" or "unfeature")
            _cards = _cards.Where(c => c.Id != sent.Repo).ToArray();
        else if (result.Action is "new" or "fork")
        {
            _tab = "mine";
            _category = _search.Text = "";
            _page = 0;
            _more = false;
            _cards = result.Cards;
        }
        var card = result.Cards.FirstOrDefault();
        if (!browsing && card != null)
            _cards = _cards.Select(c => c.Id == card.Id ? card : c).ToArray();
        DrawBrowser(card);
        if (card == null)
        {
            if (result.Action == "unfeature")
            {
                Message(L("removed"), L("original"));
                return;
            }
            Message(L(result.Action == "delete" ? "deleted" : "emptylist"), L("nothing"));
            var quick = Row(_detail);
            Add(quick, "+  " + L("new"), () => Create(null), true);
            Add(quick, L("feed"), () => { _search.Text = ""; Browse("feed", "", 0); });
        }
        else if (sent.Action is "issues" or "resolve" or "report")
            Issues(card, result, sent.Page);
        else if (sent.Action == "describe")
            Description(card, result);
        else
            Details(card, result);
        if (result.ImportNotice != "")
            _status.Text = L(result.ImportNotice);
        if (sent.Action == "feature")
            _status.Text = L("featured-ok");
        if (sent.Action == "commit")
        {
            Saved?.Invoke(sent);
            _status.Text = L("saved") + "   " + sent.Name + "   v" + card!.Version;
        }
    }

    private void ResetView()
    {
        _search.Orphan();
        _list.Orphan();
        _file.Orphan();
        _title.Orphan();
        _detail.Orphan();
        _nav.RemoveAllChildren();
        _filters.RemoveAllChildren();
        _main.RemoveAllChildren();
        _list.RemoveAllChildren();
        _detail.RemoveAllChildren();
    }

    private void Navigation(string current)
    {
        ResetView();
        foreach (var tab in new[] { "mine", "feed", "top", "liked", "featured" })
            Tab(_nav, L(tab), () => Browse(tab, current is "learn" or "stations" ? "" : _category, 0), current == tab);
        Tab(_nav, L("learn"), () => Learn(), current == "learn");
        Tab(_nav, L("stations"), () => Ask(new("stations")), current == "stations");
    }

    private void DrawBrowser(GizmoHubCard? selected)
    {
        Navigation(_tab);
        _nav.AddChild(new Control { HorizontalExpand = true });
        Add(_nav, "+  " + L("new"), () => Create(null), true);
        foreach (var kind in new[] { "", "board", "scheme", "ui", "code", "game", "map", "lib" })
        {
            var active = kind == _category;
            var button = new ContainerButton { MinHeight = 36, HorizontalExpand = true };
            var row = Row(button, 7);
            row.Margin = new Thickness(10, 5, 10, 5);
            row.HorizontalAlignment = HAlignment.Center;
            row.AddChild(new Glyph(kind) { VerticalAlignment = VAlignment.Center });
            row.AddChild(Line(L(kind == "" ? "all" : "filter-" + kind), active ? Orange : Paper, false, _bold));
            button.StyleBoxOverride = new StyleBoxFlat(active ? Color.FromHex("#382a17") : Tile)
            {
                BorderColor = active ? Orange : Tile, BorderThickness = new Thickness(0, 0, 0, 2),
            };
            button.OnPressed += _ => Browse(_tab, kind, 0);
            _filters.AddChild(button);
        }
        var results = Column(9);
        results.SetWidth = 326;
        _main.AddChild(results);
        var search = Row(results);
        search.AddChild(_search);
        Add(search, L("find"), () => Browse(_tab, _category, 0));
        if (_category == "lib")
        {
            var installed = new ContainerButton { MinHeight = 44, StyleBoxOverride = new StyleBoxFlat(Edge) };
            var bar = Row(installed, 10);
            bar.Margin = new Thickness(11, 0, 11, 0);
            bar.AddChild(new Glyph("lib", 40));
            bar.AddChild(Line(L("installed"), Paper, true, _bold));
            bar.AddChild(Line(_packages.Count.ToString(), Orange, false, _mono));
            installed.OnPressed += _ => Installed("");
            results.AddChild(installed);
        }
        _list.HorizontalExpand = true;
        Scroll(results, _list);
        foreach (var card in _cards)
        {
            var active = card.Id == selected?.Id;
            var tile = new ContainerButton { ToolTip = card.Description.Split('\n')[0], HorizontalExpand = true };
            tile.StyleBoxOverride = new StyleBoxFlat(active ? Color.FromHex("#352a1e") : Tile)
            {
                BorderColor = active ? Orange : Tile, BorderThickness = new Thickness(3, 0, 0, 0),
            };
            var box = Row(tile, 12);
            box.Margin = new Thickness(10, 10, 10, 10);
            var icon = _category == "" ? card.Kinds.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "" : _category;
            box.AddChild(new Glyph(icon, 40) { VerticalAlignment = VAlignment.Center });
            var column = Column(3);
            column.HorizontalExpand = true;
            box.AddChild(column);
            var head = Row(column);
            head.AddChild(Line(card.Title, active ? Orange : Paper, true, _bold));
            if (card.Shared)
            {
                head.AddChild(new Glyph("heart", 16) { VerticalAlignment = VAlignment.Center });
                head.AddChild(Line(card.Likes.ToString(), Soft));
            }
            var meta = Row(column);
            meta.AddChild(Line(card.Author, Soft, true));
            meta.AddChild(Line(card.Shared ? L("files") + " " + card.Files : L("closed"), Soft));
            tile.OnPressed += _ => Ask(new("open") { Repo = card.Id, Kind = _category });
            _list.AddChild(tile);
        }
        var pager = Row(results);
        if (_page > 0)
            Add(pager, "<", () => Browse(_tab, _category, _page - 1));
        pager.AddChild(Line(L("page") + " " + (_page + 1), Soft, true));
        if (_more)
            Add(pager, ">", () => Browse(_tab, _category, _page + 1));
        Surface(_main, _detail, Tile, 16, true);
    }

    private void Installed(string selected, int page = 0)
    {
        _detail.RemoveAllChildren();
        _confirm = "";
        var title = Row(_detail, 12);
        title.AddChild(new Glyph("lib", 60));
        title.AddChild(Line(L("installed"), Paper, true, _heading));
        Add(title, L("refresh"), () => Ask(new("libs")));
        Add(title, L("back"), () => Browse(_tab, _category, _page));
        _status.Text = L("howpull");
        if (_packages.Count == 0)
        {
            _detail.AddChild(Line(L("nolibs"), Soft));
            return;
        }

        const int size = GizmoHubRequest.FilesPerPage;
        var index = _packages.FindIndex(p => p.Name == selected);
        if (index >= 0)
            page = index / size;
        var first = page * size;
        var item = _packages[index >= 0 ? index : first];
        var choose = new OptionButton { HorizontalExpand = true };
        for (var i = first; i < Math.Min(first + size, _packages.Count); i++)
        {
            var p = _packages[i];
            choose.AddItem($"{p.Name}   v{p.Revision}    /    {p.Author} / {p.Title}", i);
        }
        choose.SelectId(index >= 0 ? index : first);
        choose.OnItemSelected += e => Installed(_packages[e.Id].Name);
        var line = Row(_detail);
        if (page > 0)
            Add(line, "<", () => Installed("", page - 1));
        line.AddChild(choose);
        if (first + size < _packages.Count)
            Add(line, ">", () => Installed("", page + 1));
        Add(line, L("drop"), () =>
        {
            if (Confirm("drop", "dropask"))
                Ask(new("drop") { Name = item.Name });
        });
        _detail.AddChild(Line("include " + item.Name, Orange, false, _bold));
        _detail.AddChild(SourceView(item.Text));
    }

    private void Create(GizmoHubCard? source)
    {
        if (_pending != null)
            return;
        _file.Orphan();
        _detail.RemoveAllChildren();
        _title.Text = source?.Title ?? "";
        _detail.AddChild(Line(L(source == null ? "new" : "fork"), Orange, false, _heading));
        _detail.AddChild(_title);
        var about = Compose(source?.Description ?? "");
        var row = Row(_detail);
        Add(row, L("create"), () => SubmitText(new(source == null ? "new" : "fork")
        {
            Repo = source?.Id ?? "", Version = source?.Version ?? 0, Name = _title.Text.Trim(),
        }, about), true);
        Add(row, L("back"), () => Browse(_tab, _category, _page));
        _detail.AddChild(Line(L("privacy"), Soft));
        _status.Text = L("limits");
    }

}
