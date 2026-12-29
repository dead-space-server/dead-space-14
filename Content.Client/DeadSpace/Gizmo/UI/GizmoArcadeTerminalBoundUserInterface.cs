// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using static Content.Client.DeadSpace.Gizmo.UI.GizmoChrome;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoArcadeTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GizmoWorkshop? _workshop;

    protected override void Open()
    {
        base.Open();
        _workshop = this.CreateWindow<GizmoWorkshop>();
        _workshop.Send = message => SendMessage(message);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoTerminalBoundUserInterfaceState terminal)
            _workshop?.State(terminal, terminal.Operator == EntMan.GetNetEntity(IoCManager.Resolve<IPlayerManager>().LocalEntity));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is GizmoHubResult library)
            _workshop?.Receive(library);
        if (message is GizmoCrewMenu crew)
            _workshop?.Crew(crew);
    }
}

internal sealed partial class GizmoWorkshop : GizmoLabWindow
{
    internal Action<BoundUserInterfaceMessage>? Send;
    private static string L(string key) => Loc.GetString("gizmo-work-" + key);
    private static BoxContainer Column() => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 7, HorizontalExpand = true,
    };

    private static BoxContainer Row(Control parent, bool fill = false)
    {
        var row = new BoxContainer { SeparationOverride = 7, HorizontalExpand = true, VerticalExpand = fill };
        parent.AddChild(row);
        return row;
    }

    private static GizmoLabButton Key(Control parent, string key, Action action, bool accent = false, bool fill = false)
    {
        var button = new GizmoLabButton(accent) { Text = L(key), HorizontalExpand = fill };
        parent.AddChild(button);
        button.OnPressed += _ => action();
        return button;
    }

    private static Label Caption(string text, Color color) => new() { Text = text, FontColorOverride = color, ClipText = true };
    private static readonly Color Sky = Color.FromHex("#8ACDFF");
    private static readonly Color Coral = Color.FromHex("#ff917d");
    private readonly BoxContainer _root = Column();
    private readonly BoxContainer _home = Column();
    private readonly BoxContainer _work = Column();
    private readonly BoxContainer _editorRow = new() { VerticalExpand = true, SeparationOverride = 8 };
    private readonly BoxContainer _maps = Column();
    private readonly BoxContainer _levels = Column();
    private readonly Label _status = Caption("", Mint);
    private readonly Label _cartridge = Caption("", Gold);
    private readonly Label _size = Caption("", Dim);
    private readonly Label _template = Caption("", Mint);
    private readonly Label _summary = Caption("", Dim);
    private readonly LineEdit _name = new() { MinWidth = 142, HorizontalExpand = true };
    private readonly OptionButton _starter = new() { HorizontalExpand = true };
    private readonly OptionButton _stageList = new() { MinWidth = 110 };
    private readonly List<string> _stages = new();
    private readonly List<GizmoLabButton> _tabs = new();
    private readonly List<GizmoLabButton> _modes = new();
    private readonly GizmoGameBoard _preview = new() { FocusToRun = true };
    private readonly GizmoGameBoard _demo = new();
    private readonly TextEdit _code = new() { VerticalExpand = true, HorizontalExpand = true };
    private readonly TextEdit _markup = new() { VerticalExpand = true, HorizontalExpand = true };
    private readonly Label _editorTitle = Caption("", Gold);
    private readonly Label _previewTitle = Caption("", Mint);
    private readonly Label _context = Caption("", Dim);
    private readonly GizmoLabButton _write;
    private readonly GizmoLabButton _read;
    private readonly GizmoLabButton _eject;
    private readonly GizmoHubButton _save;
    private GizmoMapWindow? _map;
    private GizmoCrewWindow? _people;
    private int _page;
    private int _stage;
    private int _mode;
    internal static readonly string[][] Templates =
    [
        ["rooms", "rescue", "hangar", "castle", "maze", "blackout", "blank3"],
        ["jump", "factory", "scouts", "topblank", "king", "picnic", "hamster", "blankside"],
        ["snake", "pairs", "sudoku", "blankui"],
    ];

    private string Starter => Templates[_mode][_starter.SelectedId];

    private int _epoch;
    private bool _ready;
    private bool _inserted;
    private string _cart = "";
    private string _clean = "";
    private string _writing = "";
    private string _confirm = "";
    private string _mapSeed = "";
    private float _refresh;
    private bool _busy;
    private string _lastCode = "";
    private string _lastHud = "";

    public GizmoWorkshop()
    {
        Title = L("title");
        SetSize = new Vector2(1180, 734);
        MinSize = new Vector2(1010, 655);
        Contents.AddChild(_root);
        var head = Row(_root);
        head.AddChild(new Label { Text = "P I X E L    /    14", FontColorOverride = Mint, MinWidth = 149 });
        head.AddChild(new Control { HorizontalExpand = true });
        _cartridge.MinWidth = 190;
        head.AddChild(_cartridge);
        _read = Key(head, "read", ReadCart);
        _eject = Key(head, "eject", () => Send?.Invoke(new GizmoTerminalEjectMessage(GizmoTerminalEject.Game)));
        _root.AddChild(_home);
        _root.AddChild(_work);
        _work.Visible = false;
        _home.VerticalExpand = _work.VerticalExpand = true;
        var start = Row(_home, true);
        var menu = Column();
        menu.MinWidth = 350;
        menu.MaxWidth = 384;
        start.AddChild(menu);
        menu.AddChild(Header(L("new")));
        var modeRow = Row(menu);
        foreach (var key in new[] { "fps", "side", "ui" })
        {
            var id = _modes.Count;
            _modes.Add(Key(modeRow, key, () => SelectMode(id), fill: true));
        }
        menu.AddChild(_starter);
        _starter.OnItemSelected += e =>
        {
            _starter.SelectId(e.Id);
            Demo();
        };
        Key(menu, "create", () => Begin(Template(), "", _mode == 2 ? 1 : Starter is "hamster" or "blackout" ? 0 : 2), true, true);
        var guide = Column();
        guide.AddChild(Header(Loc.GetString("gizmo-hub-learn")));
        guide.AddChild(Caption(Loc.GetString("gizmo-hub-learn-pixel"), Dim));
        Key(guide, "study", () => OpenHub(true), fill: true);
        menu.AddChild(Card(Mint, guide));
        menu.AddChild(new Control { VerticalExpand = true });
        var library = Column();
        library.AddChild(Header(Loc.GetString("gizmo-hub-projects")));
        library.AddChild(Caption(Loc.GetString("gizmo-hub-pixel"), Dim));
        library.AddChild(new GizmoHubButton(OpenHub) { HorizontalExpand = true });
        menu.AddChild(Card(Color.FromHex("#ff9900"), library, Color.FromHex("#19191b")));
        menu.AddChild(Caption(L("limits"), Dim));
        var display = Column();
        display.AddChild(_template);
        display.AddChild(_demo);
        display.AddChild(_summary);
        var card = Card(Sky, display);
        card.VerticalExpand = true;
        start.AddChild(card);
        var project = Row(_work);
        Key(project, "home", Home);
        _name.PlaceHolder = L("name");
        _name.OnTextChanged += _ => _confirm = "";
        project.AddChild(_name);
        _save = new GizmoHubButton(OpenHub);
        project.AddChild(_save);
        Key(project, "check", () => Check());
        Key(project, "run", Run);
        Key(project, "help", Help);
        _write = Key(project, "build", Build);
        var tabs = Row(_work);
        foreach (var key in new[] { "code", "markup", "maps" })
        {
            var index = _tabs.Count;
            _tabs.Add(Key(tabs, key, () => Page(index), fill: true));
        }
        tabs.AddChild(_stageList);
        _stageList.OnItemSelected += e => ChangeLevel(e.Id);
        _size.MinWidth = 207;
        tabs.AddChild(_size);
        _work.AddChild(_editorRow);
        _work.AddChild(_maps);
        _maps.VerticalExpand = true;
        _maps.Visible = false;
        BuildEditors();
        _root.AddChild(_status);
        _status.MinHeight = 24;
        _read.Disabled = _write.Disabled = _eject.Disabled = _save.Disabled = true;
        _cartridge.Text = L("nocart");
        OnClose += () =>
        {
            _hub?.Close();
            _map?.CloseLibrary();
            _people?.Close();
            _playWindow?.Close();
        };
        SelectMode(0);
        Note(L("choose"));
    }

    private void Note(string message, bool error = false)
    {
        _status.Text = _status.ToolTip = message;
        _status.FontColorOverride = error ? Coral : Mint;
    }

    private bool Confirm(string key)
    {
        if (_confirm == key)
        {
            _confirm = "";
            return true;
        }
        _confirm = key;
        Note(L(key), true);
        return false;
    }

    private static void Highlight(List<GizmoLabButton> buttons, int selected)
    {
        for (var i = 0; i < buttons.Count; i++)
        {
            buttons[i].ToggleMode = true;
            buttons[i].Pressed = i == selected;
        }
    }

    private void SelectMode(int index)
    {
        _mode = index;
        Highlight(_modes, index);
        _starter.Clear();
        var i = 0;
        foreach (var key in Templates[index])
            _starter.AddItem(L(key), i++);
        _starter.SelectId(0);
        Demo();
    }

    internal const string Counter = "on start\n  score 0\nend\n\non click add\n  score 1\nend\n:hud\n" +
                 "<screen dock=\"full\">\n  <readout value=\"{score}\"/>\n  <button id=\"add\">+1</button>\n</screen>";

    private string Template() => LessonTemplate(Starter);

    internal static string LessonTemplate(string starter)
    {
        var resources = IoCManager.Resolve<IResourceManager>();
        return starter switch
        {
            "rooms" => GizmoArcadeLevel.RoomExample,
            "rescue" => GizmoStudioExamples.Rescue,
            "hangar" => GizmoArcadeLevel.Template(GizmoArcadeMap.Hangar, resources),
            "castle" => GizmoArcadeLevel.Template(GizmoArcadeMap.Castle, resources),
            "maze" => GizmoStudioExamples.Sample,
            "blackout" => GizmoStudioExamples.Blackout,
            "blank3" => GizmoSectorDraft.Blank,
            "scouts" => GizmoStudioExamples.Scouts,
            "factory" => GizmoStudioExamples.Factory,
            "topblank" => GizmoStudioExamples.TopBlank,
            "king" => GizmoStudioExamples.King,
            "jump" => GizmoStudioExamples.Platforms,
            "picnic" => GizmoStudioExamples.Picnic,
            "hamster" => GizmoGameDocument.Example.Replace("\r\n", "\n"),
            "blankside" => GizmoMapDraft.Blank(24, 10, "side"),
            "snake" => GizmoStudioExamples.Snake,
            "pairs" => GizmoStudioExamples.Pairs,
            "sudoku" => GizmoStudioExamples.Sudoku,
            "blankui" => Counter,
            _ => throw new InvalidOperationException(),
        };
    }

    private void Demo()
    {
        var text = Template();
        var blank = text == GizmoSectorDraft.Blank;
        _template.Text = L("demo" + _mode);
        _summary.Text = L(Starter is "scouts" or "factory" or "topblank" or "king" or "rescue" or "picnic" or "pairs" ? Starter + "-hint" :
            blank ? "draw" : "summary" + _mode);
        var error = _demo.Play(blank ? GizmoArcadeLevel.RoomExample : text, false);
        _demo.Pause(true);
        if (error != "")
            Note(error, true);
    }

    private void Home()
    {
        if (!SyncMap() || Source != _clean && !Confirm("discard"))
            return;
        _work.Visible = false;
        _home.Visible = true;
        _map = null;
        _maps.RemoveAllChildren();
        _confirm = "";
        Note(L("choose"));
    }

    internal void Begin(string source, string name, int page = 0)
    {
        source = source.Replace("\r\n", "\n").Replace('\r', '\n');
        if (!GizmoProject.Fits(source))
        {
            Note(L("limit"), true);
            return;
        }
        _stages.Clear();
        if (source.Contains(":next", StringComparison.Ordinal))
            source = string.Join("\n", source.Split('\n').Select(line => line.Trim() == ":next" ? ":next" : line));
        _stages.AddRange(source.Split(GizmoProject.Separator, StringSplitOptions.None));
        _stage = 0;
        _topCanvas = null;
        _section = 0;
        _page = 0;
        _name.Text = name;
        _home.Visible = false;
        _work.Visible = true;
        _map = null;
        _confirm = "";
        LoadStage();
        _clean = name == "" ? "" : Source;
        Page(page);
        Note(L("editing"));
    }

    internal string Source => string.Join(GizmoProject.Separator, _stages);
}
