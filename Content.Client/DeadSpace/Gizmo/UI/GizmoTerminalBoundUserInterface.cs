// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoTerminalBoundUserInterface : BoundUserInterface
{
    private GizmoTerminalWindow? _window;

    public GizmoTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GizmoTerminalWindow>();
        _window.OnUpload += (source, blocks) => SendMessage(new GizmoTerminalUploadMessage(source, blocks));
        _window.OnWriteDisk += kind => SendMessage(new GizmoTerminalWriteDiskMessage(kind));
        _window.OnWriteGame += source => SendMessage(new GizmoTerminalWriteGameMessage(source));
        _window.OnEject += what => SendMessage(new GizmoTerminalEjectMessage(what));
        _window.OnCommand += line => SendMessage(new GizmoOsCommandMessage(line));
        _window.OnSave += (name, source, game) => SendMessage(new GizmoOsSaveMessage(name, source, game));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoTerminalBoundUserInterfaceState st)
            _window?.UpdateState(st);
    }
}

public sealed class GizmoTerminalWindow : DefaultWindow
{
    private static readonly Color Bg = Color.FromHex("#070a08");
    private static readonly Color Bar = Color.FromHex("#0c120e");
    private static readonly Color Green = Color.FromHex("#9cffb0");
    private static readonly Color GreenDim = Color.FromHex("#3d6b48");
    private static readonly Color Dim = Color.FromHex("#4e6656");
    private static readonly Color Amber = Color.FromHex("#d7b56d");

    private static readonly string[] TagNames = { "sh", "edit", "blocks", "play", "disk", "set" };

    public event Action<string, string>? OnUpload;
    public event Action<GizmoDiskKind>? OnWriteDisk;
    public event Action<string>? OnWriteGame;
    public event Action<GizmoTerminalEject>? OnEject;
    public event Action<string>? OnCommand;
    public event Action<string, string, bool>? OnSave;

    private readonly PanelContainer _hackBanner;
    private readonly PanelContainer _boot;
    private readonly Label _bootText;
    private readonly Label _barAuth;
    private readonly Label _title;
    private readonly Label _close;
    private readonly GizmoTag[] _tags;
    private readonly Label _shell;
    private readonly ScrollContainer _shellScroll;
    private readonly GizmoCodeEdit _editor;
    private readonly Label _locked;
    private readonly Label _empty;
    private readonly Control[] _pages;
    private readonly GizmoBlockEditor _blocks;
    private readonly GizmoTermButton _uploadBlocks;
    private readonly GizmoGameBoard _gameBoard;
    private readonly Label _gameStatus;
    private readonly GizmoTermButton _writeGame;
    private readonly Label _diskStatus;
    private readonly BoxContainer _antivirusButtons;
    private readonly BoxContainer _virusButtons;

    private readonly List<GizmoTerminalPartInfo> _parts = new();
    private readonly List<string> _screen = new();
    private List<string> _seen = new();
    private readonly bool[] _open = { true, false, false, false, false, true };
    private readonly List<GizmoTermButton> _buttons = new();
    private readonly List<Label> _ink = new();
    private readonly List<Label> _gold = new();
    private readonly List<GizmoSwatch> _swatches = new();
    private StyleBoxFlat? _rootBox;
    private StyleBoxFlat? _barBox;
    private PanelContainer? _windowPanel;
    private Label? _promptLabel;
    private HistoryLineEdit? _prompt;
    private Font? _font;
    private string _loadedBlocks = "";
    private string _loadedSource = "";
    private bool _hasBoard;
    private int _epoch = -1;
    private bool _epochSeen;
    private int _followShell;
    private readonly List<string> _bootScript = new();
    private int _page;
    private float _bootWait;
    private int _bootShown;
    private bool _bootSent;
    private bool _bootDone;
    private bool _bootLive;
    private bool _bsod;
    private bool _booted;
    private bool _unlocked;
    private bool _emptyShown;

    public GizmoTerminalWindow()
    {
        Title = "gizmo";
        MinSize = SetSize = new Vector2(1100, 700);
        Contents.Margin = new Thickness(0);

        var font = PdaArcadeArt.Font(14);
        _font = font;
        _rootBox = new StyleBoxFlat(Bg);
        var root = new PanelContainer
        {
            PanelOverride = _rootBox,
            VerticalExpand = true,
            HorizontalExpand = true,
        };
        var column = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true };

        _hackBanner = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(Color.FromHex("#7a0d1a")),
            Visible = false,
        };
        _hackBanner.AddChild(new Label
        {
            Text = "safety protocols disabled",
            FontColorOverride = Color.FromHex("#ffd0d0"),
            FontOverride = font,
            HorizontalAlignment = HAlignment.Center,
            Margin = new Thickness(4),
        });
        column.AddChild(_hackBanner);

        _barBox = new StyleBoxFlat(Bar) { BorderColor = GreenDim, BorderThickness = new Thickness(0, 0, 0, 1) };
        var bar = new PanelContainer { PanelOverride = _barBox };
        var barRow = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, Margin = new Thickness(6, 2) };
        _tags = new GizmoTag[TagNames.Length];
        for (var i = 0; i < TagNames.Length; i++)
        {
            var tag = new GizmoTag(i, font);
            var page = i;
            tag.OnPressed += _ => FocusTag(page);
            _tags[i] = tag;
            barRow.AddChild(tag);
        }

        _title = Ink(" sh", font, gold: true);
        _title.HorizontalExpand = true;
        _title.Margin = new Thickness(8, 0, 4, 0);
        barRow.AddChild(_title);
        _close = new Label { Text = "x", FontColorOverride = Green, FontOverride = font, Margin = new Thickness(4, 0, 8, 0), Visible = false, MouseFilter = MouseFilterMode.Stop };
        _ink.Add(_close);
        _close.OnKeyBindDown += args =>
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;
            args.Handle();
            CloseApp();
        };
        barRow.AddChild(_close);

        _barAuth = new Label
        {
            HorizontalExpand = true,
            HorizontalAlignment = HAlignment.Right,
            FontColorOverride = Amber,
            FontOverride = font,
            Margin = new Thickness(8, 0, 4, 0),
        };
        barRow.AddChild(_barAuth);
        bar.AddChild(barRow);
        column.AddChild(bar);

        var shellPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true };
        _shellScroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false, Margin = new Thickness(10, 8, 10, 0) };
        _shell = new Label
        {
            FontColorOverride = Green,
            FontOverride = font,
            VerticalAlignment = VAlignment.Top,
            VAlign = Label.VAlignMode.Top,
        };
        _ink.Add(_shell);
        _shellScroll.AddChild(_shell);
        shellPage.AddChild(_shellScroll);
        var promptRow = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, Margin = new Thickness(10, 4, 10, 8) };
        _promptLabel = Ink("op@gizmo:~$ ", font);
        _promptLabel.Margin = new Thickness(0);
        promptRow.AddChild(_promptLabel);
        var prompt = new HistoryLineEdit { HorizontalExpand = true, Stylesheet = PromptSheet(font) };
        _prompt = prompt;
        prompt.OnTextEntered += args => Submit(prompt, args.Text);
        promptRow.AddChild(prompt);
        shellPage.AddChild(promptRow);

        var editPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true };
        _locked = new Label
        {
            Text = "Editor locked.",
            FontColorOverride = Amber,
            FontOverride = font,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            VerticalExpand = true,
        };
        _gold.Add(_locked);
        _editor = new GizmoCodeEdit();
        _editor.Command += OnEditor;
        editPage.AddChild(_locked);
        editPage.AddChild(_editor);

        var blocksPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true, Margin = new Thickness(8) };
        _blocks = new GizmoBlockEditor();
        _uploadBlocks = Button("flash blocks", font);
        _uploadBlocks.OnPressed += () => OnUpload?.Invoke("", _blocks.Serialize());
        blocksPage.AddChild(_blocks);
        blocksPage.AddChild(_uploadBlocks);

        var playPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, VerticalExpand = true, Margin = new Thickness(8) };
        _gameBoard = new GizmoGameBoard();
        playPage.AddChild(_gameBoard);
        var side = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, MinWidth = 260, Margin = new Thickness(8, 0, 0, 0) };
        _gameStatus = Ink("", font);
        side.AddChild(_gameStatus);
        var run = Button("run", font);
        run.OnPressed += () => RunGame();
        _writeGame = Button("write cartridge", font);
        _writeGame.OnPressed += () => OnWriteGame?.Invoke(_editor.Text);
        var ejectGame = Button("eject cartridge", font);
        ejectGame.OnPressed += () => OnEject?.Invoke(GizmoTerminalEject.Game);
        side.AddChild(run);
        side.AddChild(_writeGame);
        side.AddChild(ejectGame);
        var pictures = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        pictures.AddChild(PictureList(font));
        side.AddChild(pictures);
        playPage.AddChild(side);

        var diskPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, Margin = new Thickness(8) };
        _diskStatus = Ink("no disk", font);
        _diskStatus.Margin = new Thickness(0, 0, 0, 6);
        diskPage.AddChild(_diskStatus);
        _antivirusButtons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        _virusButtons = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        foreach (var kind in new[] { GizmoDiskKind.VirusSpider, GizmoDiskKind.VirusGlitch, GizmoDiskKind.VirusAdware })
        {
            var captured = kind;
            var anti = Button("cure " + DiskName(kind), font);
            anti.OnPressed += () => new GizmoAntivirusWindow(captured, () => OnWriteDisk?.Invoke(AntivirusFor(captured))).OpenCentered();
            _antivirusButtons.AddChild(anti);
            var virus = Button("write " + DiskName(kind), font);
            virus.OnPressed += () => OnWriteDisk?.Invoke(captured);
            _virusButtons.AddChild(virus);
        }

        diskPage.AddChild(_antivirusButtons);
        diskPage.AddChild(_virusButtons);
        var ejectDisk = Button("eject disk", font);
        ejectDisk.OnPressed += () => OnEject?.Invoke(GizmoTerminalEject.Disk);
        var ejectBoard = Button("eject board", font);
        ejectBoard.OnPressed += () => OnEject?.Invoke(GizmoTerminalEject.Board);
        diskPage.AddChild(ejectDisk);
        diskPage.AddChild(ejectBoard);

        var setPage = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(12),
        };
        setPage.AddChild(Ink("theme", font, gold: true));
        var themes = new GridContainer { Columns = 4 };
        for (var i = 0; i < GizmoTermTheme.Presets.Length; i++)
        {
            var index = i;
            themes.AddChild(Button(GizmoTermTheme.Presets[i].Name, font, () => GizmoTermTheme.ApplyPreset(index)));
        }

        setPage.AddChild(themes);
        setPage.AddChild(Swatches("background", GizmoTermTheme.Backgrounds, color => GizmoTermTheme.Apply(color, GizmoTermTheme.Text, GizmoTermTheme.Accent)));
        setPage.AddChild(Swatches("text", GizmoTermTheme.Texts, color => GizmoTermTheme.Apply(GizmoTermTheme.Background, color, GizmoTermTheme.Accent)));
        setPage.AddChild(Swatches("accent", GizmoTermTheme.Accents, color => GizmoTermTheme.Apply(GizmoTermTheme.Background, GizmoTermTheme.Text, color)));

        _empty = new Label
        {
            FontColorOverride = Dim,
            FontOverride = font,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            VerticalExpand = true,
            Visible = false,
        };

        _pages = new Control[] { shellPage, editPage, blocksPage, playPage, diskPage, setPage };
        foreach (var page in _pages)
        {
            page.VerticalExpand = true;
            column.AddChild(page);
        }

        column.AddChild(_empty);

        _boot = new PanelContainer { PanelOverride = new StyleBoxFlat(Bg), VerticalExpand = true };
        _bootText = new Label
        {
            FontColorOverride = Green,
            FontOverride = font,
            Margin = new Thickness(12),
            VerticalAlignment = VAlignment.Top,
            VAlign = Label.VAlignMode.Top,
        };
        _boot.AddChild(_bootText);
        column.AddChild(_boot);
        root.AddChild(column);
        Contents.AddChild(root);
        foreach (var child in Children)
        {
            if (child is PanelContainer panel)
                _windowPanel = panel;
        }

        RefreshChrome();
        _boot.Visible = false;
        Show(0);
    }

    public void UpdateState(GizmoTerminalBoundUserInterfaceState state)
    {
        _booted = state.Booted;
        var unlocked = state.OsUnlocked || !GizmoOs.LockEnabled;
        _unlocked = unlocked;
        _hackBanner.Visible = state.Hacked;
        _barAuth.Text = unlocked ? "auth open" : "auth sealed";
        if (!_bootLive)
        {
            _bootLive = true;
            if (state.Booted)
            {
                _bootDone = true;
                _bsod = false;
                _boot.Visible = false;
            }
            else
                BeginBoot();
        }

        _boot.Visible = !_bootDone;
        SyncLog(state.Log);
        _locked.Visible = !unlocked;
        _editor.Visible = unlocked;
        _parts.Clear();
        _parts.AddRange(state.Parts);
        _blocks.SetParts(state.Parts, state.Hacked);
        var programmable = state.HasBoard && state.Stage == GizmoBoardStage.Soldered;
        _uploadBlocks.Disabled = !programmable;
        _writeGame.Disabled = !state.HasGame || !unlocked;
        if (state.HasBoard != _hasBoard || state.Blocks != _loadedBlocks)
        {
            _loadedBlocks = state.Blocks;
            _blocks.Load(state.Blocks);
        }

        if (state.HasBoard != _hasBoard || state.Source != _loadedSource)
        {
            _loadedSource = state.Source;
            if (state.Source.Length > 0 && _editor.Text.Length == 0)
                _editor.SetText(state.Source);
        }

        _hasBoard = state.HasBoard;
        if (!_epochSeen)
        {
            _epoch = state.LoadEpoch;
            _epochSeen = true;
        }
        else if (state.LoadEpoch != _epoch && state.LoadedSource.Length > 0)
        {
            _epoch = state.LoadEpoch;
            _editor.File = state.LoadedName;
            _editor.Game = state.LoadedGame;
            _editor.SetText(state.LoadedSource);
            if (unlocked)
                Launch(1);
        }

        _diskStatus.Text = state.HasDisk ? "disk: " + DiskName(state.DiskKind) : "no disk";
        foreach (var child in _antivirusButtons.Children)
        {
            if (child is GizmoTermButton button)
                button.Disabled = !state.HasDisk;
        }

        _virusButtons.Visible = state.Hacked;
        foreach (var child in _virusButtons.Children)
        {
            if (child is GizmoTermButton button)
                button.Disabled = !state.HasDisk;
        }

        PaintTitle();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_followShell > 0)
        {
            _followShell--;
            _shellScroll.SetScrollValue(new Vector2(0, 1000000));
        }

        if (_bootDone)
            return;
        _bootWait += args.DeltaSeconds;
        var due = Math.Min(_bootScript.Count, 1 + (int) (_bootWait / 1.05f));
        if (due != _bootShown)
        {
            _bootShown = due;
            _bootText.Text = string.Join("\n", _bootScript.Take(due));
        }

        if (!_bootSent && due >= 1)
        {
            _bootSent = true;
            OnCommand?.Invoke("boot");
        }

        if (due >= _bootScript.Count && _bootScript.Count > 0 && _bootWait > _bootScript.Count * 1.05f + 1.4f)
        {
            _bootDone = true;
            _bsod = false;
            _boot.Visible = false;
            RefreshChrome();
        }
    }

    private void Submit(HistoryLineEdit prompt, string text)
    {
        var line = text.Trim();
        prompt.Clear();
        if (line.Length == 0 || line.Length > GizmoOs.MaxLine)
            return;
        Echo("op@gizmo:~$ " + line);
        if (line is "blocks" or "play" or "disk" or "set")
        {
            Launch(line == "blocks" ? 2 : line == "play" ? 3 : line == "disk" ? 4 : 5);
            Echo("started " + line);
            return;
        }

        if (line == "edit")
            Launch(1);
        OnCommand?.Invoke(line);
    }

    private void FocusTag(int page)
    {
        if (page != 0 && !_open[page])
        {
            _page = page;
            _emptyShown = true;
            _empty.Text = "tag " + (page + 1) + " is empty. type " + TagNames[page];
            for (var i = 0; i < _pages.Length; i++)
                _pages[i].Visible = false;
            _empty.Visible = true;
            _close.Visible = false;
            PaintTags();
            PaintTitle();
            return;
        }

        Show(page);
    }

    private void Launch(int page)
    {
        _open[page] = true;
        Show(page);
    }

    private void CloseApp()
    {
        if (_page <= 0)
            return;
        if (_page != TagNames.Length - 1)
            _open[_page] = false;
        Show(0);
    }

    private void Show(int page)
    {
        if (page < 0 || page >= _pages.Length)
            page = 0;
        if (page != 0 && !_open[page])
            page = 0;
        _page = page;
        _emptyShown = false;
        _empty.Visible = false;
        for (var i = 0; i < _pages.Length; i++)
            _pages[i].Visible = i == page;
        _close.Visible = page != 0;
        PaintTags();
        PaintTitle();
        if (page == 0)
            _prompt?.GrabKeyboardFocus();
        else if (page == 1 && _unlocked)
            _editor.GrabKeyboardFocus();
    }

    private void PaintTags()
    {
        for (var i = 0; i < _tags.Length; i++)
            _tags[i].Paint(i == _page, _open[i]);
    }

    private void PaintTitle()
    {
        if (_emptyShown)
        {
            _title.Text = " " + (_page + 1);
            return;
        }

        var name = TagNames[_page];
        if (_page == 1)
            name += _editor.Game ? " game" : " board";
        if (_page == 1 && _editor.File.Length > 0)
            name += "  " + _editor.File;
        _title.Text = " " + (_page + 1) + ":" + name;
    }

    private void OnEditor(string line)
    {
        if (line == "q")
        {
            CloseApp();
            return;
        }

        if (line == "clear")
        {
            _editor.SetText("");
            _editor.SetErrors(Array.Empty<string>());
            return;
        }

        if (line == "game" || line == "board")
        {
            _editor.Game = line == "game";
            PaintTitle();
            _editor.SetErrors(new[] { _editor.Game ? "game" : "board" });
            return;
        }

        if (line == "make" || line == "make game" || line == "make board")
        {
            if (line == "make game")
                _editor.Game = true;
            if (line == "make board")
                _editor.Game = false;
            PaintTitle();
            Make(_editor.Game);
            return;
        }

        if (line == "flash")
        {
            if (_editor.Game)
            {
                _editor.SetErrors(new[] { "game file. use :flashcart" });
                return;
            }

            OnUpload?.Invoke(_editor.Text, "");
            return;
        }

        if (line == "flashcart")
        {
            if (!_editor.Game)
            {
                _editor.SetErrors(new[] { "board file. use :flash" });
                return;
            }

            OnWriteGame?.Invoke(_editor.Text);
            return;
        }

        if (line == "run")
        {
            if (!_editor.Game)
            {
                _editor.SetErrors(new[] { "board file. :game first" });
                return;
            }

            _gameBoard.Pause(false);
            RunGame();
            Launch(3);
            return;
        }

        if (line == "pause")
        {
            if (!_editor.Game)
            {
                _editor.SetErrors(new[] { "board file. :game first" });
                return;
            }

            _gameBoard.Pause(!_gameBoard.Paused);
            _editor.SetErrors(new[] { _gameBoard.Paused ? "paused" : "running" });
            return;
        }

        if (line == "step")
        {
            Step();
            return;
        }

        if (line == "sprites")
        {
            Sprites();
            return;
        }

        if (line == "cmp")
        {
            var editor = _editor.Text.Replace("\r", "");
            var board = _loadedSource.Replace("\r", "");
            _editor.SetErrors(new[] { editor == board ? "same" : "different" });
            return;
        }

        if (line.StartsWith("w "))
        {
            var name = line[2..].Trim();
            _editor.File = name;
            PaintTitle();
            OnSave?.Invoke(name, _editor.Text, _editor.Game);
            return;
        }

        if (line.StartsWith("e "))
            OnCommand?.Invoke("load " + line[2..].Trim());
    }

    private GizmoInterpreter? _stepVm;
    private bool _stepStarted;
    private string _stepText = "";

    private void Step()
    {
        if (_editor.Game)
        {
            var result = _gameBoard.Step(_editor.Text);
            ShowStep(result);
            Launch(3);
            return;
        }

        if (_stepText != _editor.Text || _stepVm == null)
        {
            _stepText = _editor.Text;
            _stepStarted = false;
            var program = GizmoParser.Parse(_editor.Text, new Dictionary<string, GizmoPartRole>(), new Dictionary<string, bool>(), out var errors, false, null);
            if (errors.Count > 0)
            {
                ShowStep(errors[0].ToString());
                return;
            }

            _stepVm = new GizmoInterpreter(program, new QuietHost());
        }

        var kind = _stepStarted ? GizmoEventKind.Tick : GizmoEventKind.Start;
        _stepStarted = true;
        var failed = _stepVm.Fire(kind);
        ShowStep(failed?.ToString() ?? kind.ToString().ToLowerInvariant());
    }

    private void ShowStep(string result)
    {
        _editor.SetErrors(new[] { result });
        var cut = result.IndexOf(':');
        if (cut > 0 && int.TryParse(result[..cut], out var line))
            _editor.Mark(line);
    }

    private void Sprites()
    {
        var lines = new List<string>();
        foreach (var picture in GizmoGamePictures.Collect(IoCManager.Resolve<IPrototypeManager>()).OrderBy(id => id))
        {
            if (lines.Count >= 12)
                break;
            lines.Add(picture);
        }

        if (lines.Count == 0)
            lines.Add("no pictures");
        _editor.SetErrors(lines);
    }

    private void RunGame()
    {
        _gameStatus.Text = _gameBoard.Play(_editor.Text);
        if (_gameStatus.Text.Length == 0)
            _gameStatus.Text = "running. arrows move, click acts.";
    }

    private void Make(bool game)
    {
        var roles = new Dictionary<string, GizmoPartRole>();
        var harm = new Dictionary<string, bool>();
        if (!game)
        {
            foreach (var part in _parts)
            {
                if (!part.Linked || part.Role == GizmoPartRole.Processor)
                    continue;
                roles[part.Name] = part.Role;
                harm[part.Name] = part.Harmful;
            }
        }

        var pictures = game ? GizmoGamePictures.Collect(IoCManager.Resolve<IPrototypeManager>()) : null;
        GizmoParser.Parse(_editor.Text, roles, harm, out var errors, game, pictures);
        var lines = new List<string>();
        foreach (var error in errors)
            lines.Add(error.Line + ": " + error.Message);
        if (lines.Count == 0)
            lines.Add("no errors");
        _editor.SetErrors(lines);
    }

    private void Echo(string line)
    {
        if (line.Length > GizmoOs.MaxLine)
            line = line[..GizmoOs.MaxLine];
        _screen.Add(line);
        while (_screen.Count > 40)
            _screen.RemoveAt(0);
        _shell.Text = string.Join("\n", _screen);
        _followShell = 3;
    }

    private void BeginBoot()
    {
        var show = GizmoBoot.Pick();
        _bsod = show.Blue;
        _bootScript.Clear();
        _bootScript.AddRange(show.Lines);
        _bootShown = 0;
        _bootWait = 0;
        _bootSent = false;
        _bootDone = false;
        _boot.Visible = true;
        _bootText.Text = "";
        if (_bsod)
            PaintBoot();
        else
            _bootText.FontColorOverride = GizmoTermTheme.Text;
    }

    private void SyncLog(IReadOnlyList<string> log)
    {
        var next = new List<string>(log.Count);
        for (var i = 0; i < log.Count; i++)
            next.Add(log[i].Length > GizmoOs.MaxLine ? log[i][..GizmoOs.MaxLine] : log[i]);
        if (next.Count == 0)
        {
            if (_seen.Count > 0)
            {
                _screen.Clear();
                _shell.Text = "";
                _followShell = 3;
            }

            _seen = next;
            return;
        }

        var overlap = 0;
        var max = Math.Min(_seen.Count, next.Count);
        for (var keep = max; keep >= 0; keep--)
        {
            var same = true;
            for (var i = 0; i < keep; i++)
            {
                if (_seen[_seen.Count - keep + i] != next[i])
                {
                    same = false;
                    break;
                }
            }

            if (!same)
                continue;
            overlap = keep;
            break;
        }

        for (var i = overlap; i < next.Count; i++)
            _screen.Add(next[i]);
        while (_screen.Count > 40)
            _screen.RemoveAt(0);
        _seen = next;
        _shell.Text = string.Join("\n", _screen);
        _followShell = 3;
    }

    private Control PictureList(Font font)
    {
        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        var sprites = IoCManager.Resolve<IEntityManager>().System<SpriteSystem>();
        foreach (var picture in prototypes.EnumeratePrototypes<GizmoGameSpritePrototype>().OrderBy(sprite => sprite.ID))
        {
            if (picture.ID.Length == 0 || picture.ID.Length > 32)
                continue;
            var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, Margin = new Thickness(0, 2) };
            row.AddChild(new TextureRect
            {
                Texture = sprites.Frame0(picture.Sprite),
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                MinSize = new Vector2(28, 28),
            });
            var id = picture.ID;
            var button = Button(id, font) ;
            button.OnPressed += () => _editor.Insert(id + " ");
            row.AddChild(button);
            list.AddChild(row);
        }

        return list;
    }

    private Label Ink(string text, Font font, bool gold = false)
    {
        var label = new Label
        {
            Text = text,
            FontOverride = font,
            FontColorOverride = gold ? Amber : Green,
            Margin = new Thickness(0, 6, 0, 2),
        };
        if (gold)
            _gold.Add(label);
        else
            _ink.Add(label);
        return label;
    }

    private GizmoTermButton Button(string text, Font font, Action? pressed = null)
    {
        var button = new GizmoTermButton(text, font) { Margin = new Thickness(0, 2, 8, 2) };
        if (pressed != null)
            button.OnPressed += pressed;
        _buttons.Add(button);
        return button;
    }

    private Control Swatches(string title, Color[] colors, Action<Color> apply)
    {
        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(0, 8, 0, 0),
        };
        box.AddChild(Ink(title, _font!, gold: true));
        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        foreach (var color in colors)
        {
            var swatch = new GizmoSwatch(color);
            var captured = color;
            swatch.OnPressed += () => apply(captured);
            _swatches.Add(swatch);
            row.AddChild(swatch);
        }

        box.AddChild(row);
        return box;
    }

    private void RefreshChrome()
    {
        var background = GizmoTermTheme.Background;
        var text = GizmoTermTheme.Text;
        var accent = GizmoTermTheme.Accent;
        if (_rootBox != null)
            _rootBox.BackgroundColor = background;
        if (_barBox != null)
        {
            _barBox.BackgroundColor = background;
            _barBox.BorderColor = text.WithAlpha(0.45f);
        }

        _boot.PanelOverride = new StyleBoxFlat(background);
        if (_windowPanel != null)
        {
            _windowPanel.PanelOverride = new StyleBoxFlat(background)
            {
                BorderColor = text.WithAlpha(0.7f),
                BorderThickness = new Thickness(1),
            };
        }

        WindowHeader.PanelOverride = new StyleBoxFlat(background)
        {
            BorderColor = text.WithAlpha(0.45f),
            BorderThickness = new Thickness(0, 0, 0, 1),
        };
        TitleLabel.FontColorOverride = text;
        if (_font != null)
            TitleLabel.FontOverride = _font;
        foreach (var label in _ink)
            label.FontColorOverride = text;
        foreach (var label in _gold)
            label.FontColorOverride = accent;
        _barAuth.FontColorOverride = accent;
        _empty.FontColorOverride = GizmoTermTheme.Muted;
        if (_prompt != null && _font != null)
            _prompt.Stylesheet = PromptSheet(_font);
        foreach (var button in _buttons)
            button.Repaint();
        foreach (var swatch in _swatches)
            swatch.SetBorder(text);
        PaintTags();
        if (_bsod && !_bootDone)
            PaintBoot();
    }

    private void PaintBoot()
    {
        var blue = Color.FromHex("#0000aa");
        if (_rootBox != null)
            _rootBox.BackgroundColor = blue;
        if (_barBox != null)
        {
            _barBox.BackgroundColor = blue;
            _barBox.BorderColor = Color.White;
        }

        _boot.PanelOverride = new StyleBoxFlat(blue);
        _bootText.FontColorOverride = Color.White;
        if (_windowPanel != null)
            _windowPanel.PanelOverride = new StyleBoxFlat(blue);
        WindowHeader.PanelOverride = new StyleBoxFlat(blue);
        TitleLabel.FontColorOverride = Color.White;
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        GizmoTermTheme.Changed += RefreshChrome;
    }

    protected override void ExitedTree()
    {
        GizmoTermTheme.Changed -= RefreshChrome;
        base.ExitedTree();
    }

    private static string DiskName(GizmoDiskKind kind)
    {
        return kind switch
        {
            GizmoDiskKind.VirusSpider => "spider",
            GizmoDiskKind.VirusGlitch => "glitch",
            GizmoDiskKind.VirusAdware => "adware",
            GizmoDiskKind.Antivirus => "antivirus",
            GizmoDiskKind.AntivirusSpider => "spider cure",
            GizmoDiskKind.AntivirusGlitch => "glitch cure",
            GizmoDiskKind.AntivirusAdware => "adware cure",
            _ => "empty",
        };
    }

    private static Stylesheet PromptSheet(Font font)
    {
        var box = new StyleBoxFlat(GizmoTermTheme.Background)
        {
            ContentMarginLeftOverride = 2,
            ContentMarginTopOverride = 2,
            ContentMarginBottomOverride = 2,
        };
        return new Stylesheet(new List<StyleRule>
        {
            new(new SelectorElement(typeof(LineEdit), null, null, null), new[]
            {
                new StyleProperty(LineEdit.StylePropertyStyleBox, box),
                new StyleProperty(LineEdit.StylePropertyCursorColor, GizmoTermTheme.Text),
                new StyleProperty("font", font),
                new StyleProperty("font-color", GizmoTermTheme.Text),
            }),
        });
    }

    private static GizmoDiskKind AntivirusFor(GizmoDiskKind virus)
    {
        return virus switch
        {
            GizmoDiskKind.VirusGlitch => GizmoDiskKind.AntivirusGlitch,
            GizmoDiskKind.VirusAdware => GizmoDiskKind.AntivirusAdware,
            _ => GizmoDiskKind.AntivirusSpider,
        };
    }
}

public sealed class GizmoTag : PanelContainer
{
    private readonly Label _label;
    private readonly StyleBoxFlat _box;
    public event Action<int>? OnPressed;

    public GizmoTag(int index, Font font)
    {
        MouseFilter = MouseFilterMode.Stop;
        Margin = new Thickness(2, 0);
        _box = new StyleBoxFlat(Color.Transparent);
        PanelOverride = _box;
        _label = new Label
        {
            Text = " " + (index + 1) + " ",
            FontOverride = font,
            FontColorOverride = Color.FromHex("#4e6656"),
            Margin = new Thickness(2, 1),
        };
        AddChild(_label);
        OnKeyBindDown += args =>
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;
            args.Handle();
            OnPressed?.Invoke(index);
        };
    }

    public void Paint(bool focused, bool open)
    {
        if (focused)
        {
            _box.BackgroundColor = GizmoTermTheme.Text;
            _label.FontColorOverride = GizmoTermTheme.Background;
            return;
        }

        _box.BackgroundColor = Color.Transparent;
        _label.FontColorOverride = open ? GizmoTermTheme.Text : GizmoTermTheme.Muted;
    }
}

public sealed class GizmoTermButton : PanelContainer
{
    private readonly Label _label;
    private readonly StyleBoxFlat _box;
    private bool _disabled;
    public event Action? OnPressed;

    public bool Disabled
    {
        get => _disabled;
        set
        {
            _disabled = value;
            Paint();
        }
    }

    public GizmoTermButton(string text, Font font)
    {
        MouseFilter = MouseFilterMode.Stop;
        Margin = new Thickness(0, 2);
        _box = new StyleBoxFlat(Color.FromHex("#10160f"))
        {
            BorderColor = Color.FromHex("#3d6b48"),
            BorderThickness = new Thickness(1),
        };
        PanelOverride = _box;
        _label = new Label
        {
            Text = " " + text,
            FontOverride = font,
            FontColorOverride = Color.FromHex("#9cffb0"),
            Margin = new Thickness(6, 4),
        };
        AddChild(_label);
        OnKeyBindDown += args =>
        {
            if (_disabled || args.Function != EngineKeyFunctions.UIClick)
                return;
            args.Handle();
            OnPressed?.Invoke();
        };
    }

    public void Repaint()
    {
        Paint();
    }

    private void Paint()
    {
        var color = _disabled ? GizmoTermTheme.Muted : GizmoTermTheme.Text;
        _label.FontColorOverride = color;
        _box.BackgroundColor = GizmoTermTheme.Background;
        _box.BorderColor = _disabled ? GizmoTermTheme.Muted : GizmoTermTheme.Text.WithAlpha(0.55f);
    }
}

public sealed class QuietHost : IGizmoHost
{
    public double Time => 0;
    public double Random(double min, double max) => min;
    public double ReadInput(string part) => 0;
    public void Output(string part, GizmoValue value) { }
    public void Say(string part, string text) { }
    public void Show(string part, string text) { }
    public void Beep(string part) { }
    public void SetTimer(string name, double seconds) { }
    public void Drive(string part, GizmoDriveMode mode) { }
    public GizmoValue Read(string part, string field) => GizmoValue.Zero;
    public void Send(string part, string text) { }
    public void Tune(string part, double frequency) { }
    public void Pulse(string part) { }
    public void Play(string part, string sound) { }
    public void Point(string part) { }
    public void Pull(string part, bool start) { }
    public void Door(string mode) { }
    public void Dispense() { }
    public void Pay(double amount) { }
    public void Fire() { }
    public void Target(string mode) { }
    public void Throw(string part) { }
}
