// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoMapWindow : DefaultWindow
{
    private readonly List<(string Name, Button Button)> _toolButtons = new();
    private readonly BoxContainer _filters = Column();
    private readonly GizmoMapCanvas _grid = new();
    private readonly List<string> _undo = new();
    private readonly List<string> _redo = new();
    private readonly Label _status = new() { ClipText = true, HorizontalExpand = true };
    private readonly Label _hover = new() { ClipText = true, MinWidth = 165 };
    private readonly Label _size = new();
    private readonly Label _tool = new();
    private readonly LineEdit _id = Input("unit1");
    private readonly LineEdit _art = Input("medibot");
    private readonly LineEdit _width = Input("19");
    private readonly LineEdit _height = Input("11");
    private static readonly string[] Themes = ["doom", "wolf", "side"];
    private static readonly string[] Types = ["npc", "key", "potion", "shield", "button", "decor", "guard", "zone", "door", "item", "wall", "lamp"];
    private static readonly string[] Icons = ["medibot", "gold", "medkit", "battery", "terminal", "crate", "bear", "2 2", "", "battery", "", "192 85 mint"];
    private readonly OptionButton _theme = Choice(Themes);
    private readonly OptionButton _kind = Choice(Types);
    private readonly List<Button> _sideTools = new();
    private readonly List<Button> _commands = new();
    private static readonly Color Mint = Color.FromHex("#89ECC3");
    private static readonly Color Pink = Color.FromHex("#FF8F80");
    private string _clean = "";
    private string _confirm = "";
    internal GizmoMapDraft Map => _grid.Map;
    public Func<string, bool, int?, int, bool, string>? Export;

    private readonly Dictionary<char, Button> _brushes = new();
    private readonly bool _inline;
    private const int TextLimit = GizmoProject.MaxSource;
    internal Action<string>? Change;
    internal BoxContainer Body { get; }
    internal bool Pending => OpenContour();

    public GizmoMapWindow(string source, bool inline = false)
    {
        Title = L("title");
        SetSize = new Vector2(1140, 705);
        MinSize = new Vector2(985, 586);
        _inline = inline;
        var root = Body = Column();
        if (!inline)
            Contents.AddChild(root);
        root.VerticalExpand = root.HorizontalExpand = true;
        var bar = Row(root);
        _tileBar = bar;
        foreach (var name in new[] { "pen", "rect", "fill", "pick", "pan", "objects" })
            _toolButtons.Add((name, Command(bar, L(name), () => Tool(name))));
        Command(bar, "ABC", () => _grid.Labels = !_grid.Labels);
        Command(bar, "-", () => _grid.Zoom(-1));
        Command(bar, "1:1", () => _grid.Zoom(0));
        Command(bar, "+", () => _grid.Zoom(1));
        Command(bar, L("undo"), () => Undo(_undo, _redo));
        Command(bar, L("redo"), () => Undo(_redo, _undo));

        BuildSectorBar(root);
        var content = Row(root);
        content.VerticalExpand = true;
        var left = Side(content, 159);
        _tiles = left.Parent!;
        if (!inline)
            PlanButtons(left);
        Section(left, "tiles");
        foreach (var (symbol, name) in new[] { ('=', "ledge"), ('^', "spring"), ('$', "gold") })
            _sideTools.Add(_brushes[symbol] = Command(left, new string(symbol, 1) + "   " + L(name), () => Brush(symbol)));
        foreach (var (symbol, name) in new (char, string)[]
                 {
                     ('#', "wall"), ('.', "floor"), ('D', "door"), ('S', "secret"), ('P', "spawn"), ('X', "exit"),
                     ('E', "enemy"), ('W', "gun"), ('A', "ammo"), ('+', "health"), ('~', "acid"), ('B', "barrel"),
                 })
        {
            var button = _brushes[symbol] = Command(left, new string(symbol, 1) + "   " + L(name), () => Brush(symbol));
            if (symbol is '~' or 'B')
                _commands.Add(button);
        }
        Section(left, "new");
        var dimensions = Row(left);
        dimensions.AddChild(_width);
        dimensions.AddChild(new Label { Text = "x" });
        dimensions.AddChild(_height);
        left.AddChild(_theme);
        Command(left, L("create"), CreateMap);

        BuildSectorPanel(content);
        var center = Column();
        center.HorizontalExpand = true;
        content.AddChild(center);
        var info = Row(center);
        info.AddChild(_tool);
        info.AddChild(new Control { HorizontalExpand = true });
        info.AddChild(_size);
        info.AddChild(_hover);
        center.AddChild(_grid);
        center.AddChild(_sectors);
        var tasks = Row(center);
        tasks.AddChild(new GizmoHubButton(MapLibrary));
        OnClose += CloseLibrary;
        _validate = Command(tasks, L("validate"), ValidateMap);
        _from = Command(tasks, L("from"), () => Tool("test"));
        if (!inline)
            Command(tasks, L("play"), () => SendToGame(CurrentSource, true));
        Command(tasks, L("code"), () => SendToGame(CurrentSource, false));

        var right = Side(content, 248);
        Section(right, "objects");
        right.AddChild(_regularObjects);
        var layer = Row(_regularObjects);
        layer.AddChild(_kind);
        layer.AddChild(_id);
        _kind.OnItemSelected += e =>
        {
            _art.Text = Icons[e.Id];
            Tool("objects");
        };
        _art.PlaceHolder = L("art");
        _art.ToolTip = L("fields");
        _id.ToolTip = L("id");
        var icon = Row(_regularObjects);
        icon.AddChild(_art);
        Command(icon, L("place"), () => Tool("objects"));
        BuildSectorObjects(right);
        {
            right.AddChild(_filters);
            Section(_filters, "layers");
            var toggles = Row(_filters);
            var zones = Command(toggles, L("zones"), () => _grid.ShowZones ^= true);
            var objects = Command(toggles, L("objects"), () => _grid.ShowObjects ^= true);
            zones.ToggleMode = objects.ToggleMode = true;
            zones.Pressed = objects.Pressed = true;
            Section(right, "quick");
            foreach (var key in new[] { "pickhint", "draghelp", "mousehelp", "lettershelp" })
                right.AddChild(new Label { Text = L(key), FontColorOverride = GizmoChrome.Dim });
        }
        root.AddChild(_status);
        _grid.Applied = Remember;
        _grid.Picked = Brush;
        _grid.Place = Place;
        _grid.Point = (x, y) => _hover.Text = $"  X {x + 1}   Y {y + 1}   " + Map.Layer.GetValueOrDefault(y * Map.Width + x, "") + " " + Map.Lamps.GetValueOrDefault(y * Map.Width + x, "");
        if (!LoadDraft(source))
        {
            if (!string.IsNullOrWhiteSpace(source))
                throw new GizmoScriptException(1, L("single"));
            LoadDraft(GizmoStudioExamples.Sample);
        }
        _clean = CurrentSource;
        Changed();
        if (!_sectors.Visible)
            Brush('#');
    }

    private static string L(string key) => Loc.GetString("gizmo-studio-" + key);
    private static BoxContainer Column() => new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
    private static LineEdit Input(string text) => new() { HorizontalExpand = true, Text = text };
    private static OptionButton Choice(string[] options)
    {
        var choice = new OptionButton { HorizontalExpand = true };
        for (var i = 0; i < options.Length; i++)
            choice.AddItem(options[i], i);
        choice.SelectId(0);
        choice.OnItemSelected += e => choice.SelectId(e.Id);
        return choice;
    }

    private static BoxContainer Row(Control parent)
    {
        var row = new BoxContainer { SeparationOverride = 4 };
        parent.AddChild(row);
        return row;
    }

    private static BoxContainer Side(Control parent, int width)
    {
        var scroll = new ScrollContainer { HScrollEnabled = false, MinWidth = width, MaxWidth = width, VerticalExpand = true };
        var body = Column();
        scroll.AddChild(body);
        parent.AddChild(scroll);
        return body;
    }

    private static void Section(Control parent, string name) =>
        parent.AddChild(new Label { Text = L(name), FontColorOverride = Mint });

    private static Button Command(Control parent, string title, Action run)
    {
        var button = new Button { Text = title, HorizontalExpand = true, ToggleMode = false };
        button.OnPressed += _ => run();
        parent.AddChild(button);
        return button;
    }

    private void Note(string message, bool error = false)
    {
        _status.Text = message;
        _status.ToolTip = message;
        _status.FontColorOverride = error ? Pink : Mint;
    }

    private bool Confirm(string key)
    {
        if (_confirm == key)
        {
            _confirm = "";
            return true;
        }
        _confirm = key;
        Note(L("confirm") + "   " + key, true);
        return false;
    }

    private void Tool(string name)
    {
        if (_sectors.Visible)
        {
            SectorTool(name);
            return;
        }
        ShowTool(name);
        _grid.Tool = name;
        _grid.Objects = name == "objects";
        _tool.Text = L(name) + (_grid.Objects ? "   " + Types[_kind.SelectedId] : "   " + new string(_grid.Brush, 1));
        _tool.FontColorOverride = Mint;
        Note(L(name == "objects" ? "fields" : name == "test" ? "fromhint" : "hint"));
    }

    private void ShowTool(string tool)
    {
        foreach (var (name, button) in _toolButtons)
        {
            button.StyleBoxOverride = name == tool ? GizmoChrome.Frame(Color.FromHex("#143932"), Mint) : null;
            button.Label.FontColorOverride = name == tool ? Mint : GizmoChrome.Text;
        }
    }

    private void Brush(char symbol)
    {
        _grid.Brush = symbol;
        foreach (var (key, button) in _brushes)
        {
            button.Label.FontColorOverride = key == symbol ? GizmoChrome.Mint : GizmoChrome.Text;
            button.StyleBoxOverride = key == symbol ? GizmoChrome.Frame(Color.FromHex("#143932"), Mint) : null;
        }
        if (_grid.Tool is not ("rect" or "fill"))
            Tool("pen");
        else
            Tool(_grid.Tool);
    }

    private bool LoadDraft(string text)
    {
        if (GizmoSectorDraft.Supports(text))
            return LoadSectors(text, true);
        if (!GizmoMapDraft.TryRead(text, out var map))
            return false;
        _grid.Map = map;
        SetSectors(false);
        _grid.Route.Clear();
        _width.Text = map.Width.ToString();
        _height.Text = map.Height.ToString();
        _theme.SelectId(Array.IndexOf(Themes, map.Theme));
        foreach (var button in _sideTools)
            button.Visible = map.Theme == "side";
        if (map.Theme == "side")
            _validate.Text = L("verify");
        foreach (var button in _commands)
            button.Disabled = map.Theme == "wolf";
        Changed();
        return true;
    }

    private void Changed()
    {
        _confirm = "";
        _grid.Route.Clear();
        var source = CurrentSource;
        Change?.Invoke(source);
        if (_inline)
        {
            _size.Text = _sectors.Visible ? L("sectors") + " " + (_sectors.Draft.Level?.Sectors.Length ?? 0) :
                $"{Map.Width} x {Map.Height}";
            return;
        }
        if (_sectors.Visible)
        {
            _size.Text = $"{(_sectors.Draft.Hangar ? "E1M1" : L("rooms"))}    {_sectors.Draft.Level?.Sectors.Length ?? 0}    {source.Length}/{TextLimit}" +
                         (source != _clean ? " *" : "");
            return;
        }
        _size.Text = $"{Map.Theme}    {Map.Width} x {Map.Height}     {source.Length}/{TextLimit}" + (source != _clean ? " *" : "");
    }

    private void CreateMap()
    {
        if (!int.TryParse(_width.Text, out var w) || !int.TryParse(_height.Text, out var h) ||
            w is < 3 or > 64 || h is < 3 or > 64)
        {
            Note(L("size"), true);
            return;
        }
        if (_clean != CurrentSource && !Confirm(L("create")))
            return;
        var previous = CurrentSource;
        LoadDraft(GizmoMapDraft.Blank(w, h, Themes[_theme.SelectedId]));
        _grid.Zoom(0);
        Brush('#');
        Remember(previous);
    }

    private void Remember(string previous)
    {
        if (previous == CurrentSource)
            return;
        if (!GizmoProject.Fits(CurrentSource))
        {
            LoadDraft(previous);
            Note(L("limit"), true);
            return;
        }
        if (_undo.Count >= 40)
            _undo.RemoveAt(0);
        _undo.Add(previous);
        _redo.Clear();
        Changed();
    }

    private void Undo(List<string> source, List<string> target)
    {
        if (_sectors.Visible && _sectors.Shape.Count != 0)
        {
            if (source == _undo)
                _sectors.Shape.RemoveAt(_sectors.Shape.Count - 1);
            return;
        }
        if (source.Count == 0)
            return;
        var previous = CurrentSource;
        if (_sectors.Visible && GizmoSectorDraft.Supports(source[^1]))
        {
            if (!LoadSectors(source[^1], false))
                return;
        }
        else if (!LoadDraft(source[^1]))
            return;
        target.Add(previous);
        source.RemoveAt(source.Count - 1);
    }

    private void Place(int x, int y, bool erase)
    {
        if (_grid.Tool == "test")
        {
            SendToGame(CurrentSource, true, x, y);
            return;
        }
        var previous = CurrentSource;
        var id = _id.Text.Trim();
        var kind = Types[_kind.SelectedId];
        var old = (kind == "lamp" ? Map.Lamps : Map.Layer).GetValueOrDefault((y - 1) * Map.Width + x - 1);
        var art = _art.Text.Trim();
        if (erase && old != null)
            Map.Rule("", old);
        else if (!erase)
        {
            if (!GizmoOs.ValidName(id) || art.Length > 48 || art.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not (' ' or '_' or '-')))
            {
                Note(L("fields"), true);
                return;
            }
            if (old != null && id != old && !Confirm(old + " > " + id))
                return;
            var target = $"{id} {x} {y}";
            if (kind == "wall" && Map.Rows[y - 1][x - 1] is not ('S' or 'D'))
            {
                Note(Loc.GetString("gizmo-work-terraintip"), true);
                return;
            }
            var value = kind is "zone" or "door" or "wall" or "lamp" ? $"{kind} {target} {art}".TrimEnd() : $"put {target} {kind} {art}";
            Map.Rule(value, old ?? id);
            if (old == null && id.StartsWith("unit", StringComparison.Ordinal))
                _id.Text = "unit" + (Map.Layer.Count + Map.Lamps.Count + 1);
        }
        Remember(previous);
    }

    private void ValidateMap()
    {
        if (OpenContour())
            return;
        try
        {
            var level = GizmoArcadeLevel.Compile(CurrentSource);
            if (level.SideView)
            {
                Note(L("sidevalid"));
                return;
            }
            if (_sectors.Visible)
            {
                Note($"{L("ok")}   {L("sectors")} {level.Sectors.Length}   /   {L("objects")} {level.Props.Length}");
                return;
            }
            _grid.TraceRoute(level);
            Note(L("valid") + $"   {_grid.Route.Count}   /   {level.Props.Length} " + L("objects"));
        }
        catch (GizmoScriptException e)
        {
            _grid.Route.Clear();
            Note("L" + e.Line + "  " + e.Message, true);
        }
    }

    private bool SendToGame(string source, bool play, int? x = null, int y = 0, bool project = false)
    {
        if (OpenContour())
            return false;
        var error = Export?.Invoke(source, play, x, y, project);
        if (error == "" && !_inline)
            Close();
        else if (!string.IsNullOrEmpty(error))
            Note(error, true);
        return error == "";
    }
}
