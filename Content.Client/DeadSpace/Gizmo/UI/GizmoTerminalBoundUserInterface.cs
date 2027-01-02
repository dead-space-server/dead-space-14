// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Client.Eye;
using Content.Client.Viewport;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoTerminalBoundUserInterface : GizmoBoundUserInterface
{
    private GizmoTerminalWindow? _window;

    public GizmoTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void OpenWindow()
    {
        _window = CreateGizmoWindow<GizmoTerminalWindow>();
        _window.OnClose += () =>
        {
            if (EntMan.TryGetComponent<GizmoTerminalComponent>(Owner, out var terminal))
                _window?.SaveDraft(terminal);
            _window?.SetCamera(null);
            _window?.CloseStudio();
        };
        _window.OnCrew += request => SendMessage(request);
        _window.OnHub += request => SendMessage(request);
        _window.OnView += view => SendMessage(new GizmoTerminalViewMessage(view));
        _window.OnUpload += (source, blocks) =>
        {
            var layout = _window.LayoutUpload;
            SendMessage(new GizmoTerminalUploadMessage(source, blocks) { Layout = layout, ClearLayout = layout == "" });
        };
        _window.OnWriteDisk += kind => SendMessage(new GizmoTerminalWriteDiskMessage(kind));
        _window.OnWriteGame += source => SendMessage(new GizmoTerminalWriteGameMessage(source));
        _window.OnEject += what => SendMessage(new GizmoTerminalEjectMessage(what));
        _window.OnCommand += line => SendMessage(new GizmoOsCommandMessage(line));
        _window.OnTraceAnswer += choice => SendMessage(choice);
        _window.OnExamineMemory += request => SendMessage(request);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is GizmoCrewMenu crew)
            _window?.CrewResult(crew);
        if (message is GizmoHubResult library)
            _window?.HubResult(library);
        if (message is GizmoCameraFeedMessage feed)
            _window?.SetCamera(feed.Camera);
        if (message is GizmoTerminalViewMessage screen)
            _window?.Mirror(screen.View);
        if (message is GizmoDisassembly challenge)
            _window?.BeginDisassembly(challenge);
        if (message is GizmoMemoryDump dump)
            _window?.ReceiveMemory(dump);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoTerminalBoundUserInterfaceState st)
            _window?.UpdateState(st, st.Operator != EntMan.GetNetEntity(IoCManager.Resolve<IPlayerManager>().LocalEntity),
                EntMan.GetComponent<GizmoTerminalComponent>(Owner));
    }
}

public sealed partial class GizmoTerminalWindow : DefaultWindow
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

    public event Action<GizmoDisassemblyChoice>? OnTraceAnswer;
    public event Action<GizmoExamineMemory>? OnExamineMemory;

    private readonly GizmoDisassemblyShell _trace = new();

    private readonly PanelContainer _hackBanner;
    private readonly PanelContainer _boot;
    private readonly Label _bootText;
    private readonly Label _barAuth;
    private readonly Label _title;
    private readonly Label _close;
    private readonly GizmoTag[] _tags;
    private readonly Label _shell;
    private string _shellSource = "";
    private int _shellWidth;
    private float _shellScale;
    private readonly ScrollContainer _shellScroll;
    private readonly GizmoCodeEdit _editor;
    private readonly Label _empty;
    private readonly Control[] _pages;
    private readonly GizmoBlockEditor _blocks;
    private readonly GizmoTermButton _uploadBlocks;
    private readonly GizmoGameBoard _gameBoard;
    private readonly Label _gameStatus;
    private string? _previewSource;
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
    private readonly GizmoThemeSettings _settings;
    private StyleBoxFlat? _rootBox;
    private StyleBoxFlat? _barBox;
    private PanelContainer? _windowPanel;
    private readonly Label _promptLabel;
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
    private bool _emptyShown;
    private readonly Control _cover = new() { MouseFilter = MouseFilterMode.Stop, Visible = false };
    private bool _sharing;
    private bool _watching;
    private float _viewDelay;
    private float _refreshDelay;
    private GizmoTerminalView? _lastView;
    public event Action<GizmoTerminalView>? OnView;

    public GizmoTerminalWindow()
    {
        GizmoThemeSettings.Load();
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

        var wiki = new GizmoLabButton { Text = "Wiki", ToolTip = "GizmosWiki" };
        wiki.OnPressed += _ => OpenWiki();
        barRow.AddChild(wiki);
        barRow.AddChild(new GizmoHubButton(() => OpenHub(), true));
        OnClose += () =>
        {
            _wiki?.Close();
            _hub?.Close();
            _previewPanel?.Close();
            foreach (var window in _antivirusWindows.ToArray())
                window.Close();
        };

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
        _promptLabel = Ink(_trace.Prompt, font);
        _promptLabel.Margin = new Thickness(0);
        promptRow.AddChild(_promptLabel);
        var prompt = new HistoryLineEdit
        {
            HorizontalExpand = true,
            Stylesheet = PromptSheet(font),
            IsValid = text => text.Length <= GizmoOs.MaxLine,
        };
        _prompt = prompt;
        prompt.OnTextEntered += args => Submit(prompt, args.Text);
        promptRow.AddChild(prompt);
        shellPage.AddChild(promptRow);

        var editPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true };
        _editor = new GizmoCodeEdit();
        _editor.Command += OnEditor;
        _editor.ValueOf = key => _stepVm != null && _stepText == _editor.Text &&
            _stepVm.Variables.TryGetValue(key, out var value) ? value.ToString() : null;
        editPage.AddChild(_editor);

        var blocksPage = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, VerticalExpand = true, Margin = new Thickness(8) };
        _blocks = new GizmoBlockEditor();
        _blocks.Learn += () => OpenHub(learn: true);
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
        _writeGame.OnPressed += () => OnWriteGame?.Invoke(Packed(_previewSource ?? _editor.Text, true));
        var ejectGame = Button("eject cartridge", font);
        ejectGame.OnPressed += () => OnEject?.Invoke(GizmoTerminalEject.Game);
        side.AddChild(run);
        var studio = Button("mapedit", font);
        studio.OnPressed += () => StudioCommand("mapedit");
        side.AddChild(studio);
        var hud = Button("HUD", font);
        hud.OnPressed += () => StudioCommand("hud");
        side.AddChild(hud);
        var crew = Button("crew", font);
        crew.OnPressed += () => StudioCommand("crew");
        side.AddChild(crew);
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
            anti.OnPressed += () =>
            {
                var window = new GizmoAntivirusWindow(captured, () => OnWriteDisk?.Invoke(AntivirusFor(captured)));
                _antivirusWindows.Add(window);
                window.OnClose += () => _antivirusWindows.Remove(window);
                window.OpenCentered();
            };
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

        _settings = new GizmoThemeSettings(font);
        var setPage = new ScrollContainer { HScrollEnabled = false };
        setPage.AddChild(_settings);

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
        root.AddChild(_cover);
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

    private int? _boardEpoch;
    private string _boardBuffer = "";
    private string _layout = "";
    private string? _originalLayout;
    public string? LayoutUpload => _originalLayout == null || LayoutSource == _originalLayout ? null : LayoutSource;
    public string LayoutSource => _editor.Panel ? _editor.Text : _layout;
    private GizmoPanelWindow? _previewPanel;
    private readonly List<GizmoAntivirusWindow> _antivirusWindows = new();

    private void PanelMode(bool panel)
    {
        if (panel == _editor.Panel)
            return;
        if (panel)
            _boardBuffer = _editor.Text;
        else
            _layout = _editor.Text;
        _editor.Panel = panel;
        _editor.Game = false;
        _editor.File = "";
        _editor.SetText(panel ? _layout.Length == 0 ? GizmoLayout.Sample : _layout : _boardBuffer);
        PaintTitle();
    }

    public void SaveDraft(GizmoTerminalComponent terminal)
    {
        if (!_watching && _boardEpoch is { } epoch)
        {
            terminal.PanelDraft = (_editor.Panel, _boardBuffer, LayoutSource, _originalLayout);
            terminal.Draft = (epoch, _editor.Capture(false), _blocks.Serialize(), _page,
                _editor.ScrollPosition.Top, _editor.ScrollPosition.Left);
        }
    }

    public void UpdateState(GizmoTerminalBoundUserInterfaceState state, bool watching, GizmoTerminalComponent? terminal = null)
    {
        var first = _boardEpoch == null;
        var changed = first || _boardEpoch != state.BoardEpoch;
        if (changed || (state.Interface == null) != (_originalLayout == null))
        {
            if (_editor.Panel)
                _editor.SetText(changed || state.Interface == null ? "" : _boardBuffer);
            _editor.Panel = false;
            _boardBuffer = "";
            _originalLayout = state.Interface;
            _layout = state.Interface ?? "";
        }
        else if (_originalLayout != state.Interface)
        {
            if (LayoutSource == _originalLayout && state.Interface is { } updated)
            {
                _layout = updated;
                if (_editor.Panel)
                    _editor.SetText(updated);
            }
            _originalLayout = state.Interface;
        }
        if (!first && _boardEpoch != state.BoardEpoch)
        {
            _editor.SetText("");
            _editor.File = "";
            _editor.Game = false;
            _blocks.Load("");
            _stepVm = null;
            _loadedSource = _loadedBlocks = "";
        }
        _boardEpoch = state.BoardEpoch;
        if (terminal != null && terminal.Draft?.Epoch != state.BoardEpoch)
            terminal.Draft = null;
        _sharing = state.Sharing && !watching;
        if (!_sharing)
            _lastView = null;
        if (_watching != watching)
        {
            _watching = _cover.Visible = watching;
            if (watching)
            {
                _wiki?.Close();
                _hub?.Close();
                ForgetGit();
                CloseStudio();
                _prompt?.ReleaseKeyboardFocus();
                _editor.ReleaseKeyboardFocus();
                _bootDone = true;
            }
            else
            {
                _editor.WatchPrompt = null;
                _prompt?.Clear();
                _bootLive = _bootDone = state.Booted;
                Show(0);
            }
        }

        Title = watching ? "gizmo / view" : _sharing ? "gizmo / live" : "gizmo";
        _booted = state.Booted;
        var restored = _editor.CombatUnlocked && !state.Hacked;
        _editor.CombatUnlocked = state.Hacked;
        if (restored)
        {
            _stepVm = null;
            if (GizmoSafety.Restricted(_editor.Text))
                _editor.SetText("");
        }
        if (state.Hacked && _trace.Active)
        {
            _trace.Leave();
            _promptLabel.Text = _trace.Prompt;
            _prompt?.Clear();
        }
        _hackBanner.Visible = state.Hacked;
        _barAuth.Text = state.Hacked ? "auth open" : "auth sealed";
        if (!_bootLive)
        {
            _bootLive = true;
            if (state.Booted || watching)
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
        if (!_parts.Select(p => (p.Name, p.Part, p.Role, p.Link)).SequenceEqual(state.Parts.Select(p => (p.Name, p.Part, p.Role, p.Link))))
        {
            _stepVm = null;
            _editor.HideHelp();
        }
        _parts.Clear();
        _parts.AddRange(state.Parts);
        _editor.PartNames = _parts.Where(p => p.Linked).Select(p => p.Name).ToArray();
        _editor.PartFields.Clear();
        var catalog = IoCManager.Resolve<IPrototypeManager>();
        foreach (var info in _parts)
        {
            if (info.Linked && catalog.TryIndex<GizmoPartPrototype>(info.Part, out var proto))
                _editor.PartFields[info.Name] = GizmoPartHelp.Fields(proto).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        }
        _blocks.SetParts(state.Parts, state.Hacked);
        var programmable = state.HasBoard && state.Stage == GizmoBoardStage.Soldered;
        _uploadBlocks.Disabled = !programmable;
        _writeGame.Disabled = !state.HasGame;
        if (state.HasBoard != _hasBoard || state.Blocks != _loadedBlocks)
        {
            _loadedBlocks = state.Blocks;
            _blocks.Load(state.Blocks);
        }

        if (state.HasBoard != _hasBoard || state.Source != _loadedSource)
        {
            _loadedSource = state.Source;
            if (!_editor.Panel && state.Source.Length > 0 && _editor.Text.Length == 0)
                _editor.SetText(state.Source);
        }

        _hasBoard = state.HasBoard;
        if (!_epochSeen)
        {
            _epoch = state.LoadEpoch;
            _epochSeen = true;
        }
        else if (!watching && state.LoadEpoch != _epoch && state.LoadedName.Length > 0)
        {
            _epoch = state.LoadEpoch;
            PanelMode(GizmoOs.FileLimit(state.LoadedSource) == GizmoLayout.Limit);
            if (_editor.SetText(state.LoadedSource, state.LoadedGame))
            {
                _editor.File = state.LoadedName.StartsWith('#') ? "" : state.LoadedName;
            }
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

        if (first && !watching && terminal?.Draft is { } draft &&
            (terminal.PanelDraft?.Original == null) == (state.Interface == null) &&
            (state.Hacked || !GizmoSafety.Restricted(draft.View.Text)))
        {
            if (terminal.PanelDraft is { } ui && ui.Original != null &&
                (ui.Original == state.Interface || ui.Layout != ui.Original))
            {
                _layout = ui.Layout;
                _boardBuffer = ui.Board;
                _editor.Panel = ui.Active;
            }
            _editor.Mirror(draft.View);
            _editor.WatchPrompt = null;
            _editor.ScrollPosition = (draft.Top, draft.Left);
            _blocks.Load(draft.Blocks);
            _open[draft.Page] = true;
            Show(draft.Page);
        }
        PaintTitle();
        if (watching && state.View != null)
            Mirror(state.View);
    }

    public void Mirror(GizmoTerminalView view)
    {
        if (!_watching)
            return;

        if (view.Page == 0)
        {
            if (_prompt != null)
                _prompt.Text = view.Prompt;
            SetShell(view.Text);
            _followShell = 3;
        }
        else if (view.Page == 1)
            _editor.Mirror(view);
        else if (view.Page == 2 && view.Text != _blocks.Serialize())
            _blocks.Load(view.Text);

        _open[view.Page] = !view.Empty;
        FocusTag(view.Page);
    }

    private void ShareView(float elapsed)
    {
        _refreshDelay -= elapsed;
        _viewDelay -= elapsed;
        if (_viewDelay > 0)
            return;

        _viewDelay = 0.15f;
        var text = _page switch
        {
            0 => _shellSource,
            2 => _blocks.Serialize(),
            _ => "",
        };
        if (text.Length > 25000)
            text = text[^25000..];
        var prompt = _page == 0 && _prompt?.Text is { Length: <= GizmoOs.MaxLine } line ? line : "";
        var view = _page == 1
            ? _editor.Capture(_emptyShown)
            : new GizmoTerminalView(_page, text, prompt, 0, 0, false, "", _emptyShown);
        if (view == _lastView && _refreshDelay > 0)
            return;

        _refreshDelay = 2f;
        _lastView = view;
        OnView?.Invoke(view);
    }

    private DefaultWindow? _monitor;
    private NetEntity? _feed;
    private EntityUid? _cameraEye;
    private readonly FixedEye _monitorEye = new() { DrawFov = false };

    public void SetCamera(NetEntity? feed)
    {
        _feed = feed;
        var old = _monitor;
        _monitor = null;
        old?.Close();
        if (_cameraEye is { } previous)
            IoCManager.Resolve<IEntityManager>().System<EyeLerpingSystem>().RemoveEye(previous);
        _cameraEye = null;
    }

    private void UpdateCamera()
    {
        if (_feed == null)
            return;
        var entities = IoCManager.Resolve<IEntityManager>();
        if (entities.GetEntity(_feed) is not { } camera || !entities.TryGetComponent<EyeComponent>(camera, out var eye))
            return;
        _monitorEye.Position = eye.Eye.Position;
        _monitorEye.Offset = eye.Eye.Offset;
        _monitorEye.Rotation = eye.Eye.Rotation;
        _monitorEye.Zoom = eye.Eye.Zoom;
        if (_monitor != null)
            return;
        _cameraEye = camera;
        entities.System<EyeLerpingSystem>().AddEye(camera);
        var window = new DefaultWindow { Title = Loc.GetString("gizmo-robot-camera") };
        window.Contents.AddChild(new ScalingViewport
        {
            ViewportSize = new Vector2i(400, 400),
            MinSize = new Vector2(400, 400),
            Eye = _monitorEye,
            MouseFilter = MouseFilterMode.Ignore,
        });
        window.OnClose += () =>
        {
            if (_monitor != window)
                return;
            _monitor = null;
            SetCamera(null);
            OnCommand?.Invoke("cam off");
        };
        _monitor = window;
        window.OpenCentered();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_pushDelay > 0 && (_pushDelay -= args.DeltaSeconds) <= 0)
            PushBatch();
        UpdateCamera();
        if (_page == 0 && _shellScroll.PixelSize.X > 0 &&
            (_shellWidth != _shellScroll.PixelSize.X || _shellScale != UIScale))
            ReflowShell();
        if (_followShell > 0)
        {
            _followShell--;
            _shellScroll.SetScrollValue(new Vector2(0, 1000000));
        }

        if (_sharing && _bootDone)
            ShareView(args.DeltaSeconds);
        if (_bootDone || _watching)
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

    public void ReceiveMemory(GizmoMemoryDump dump)
    {
        if (!_trace.Receive(dump))
            return;

        _promptLabel.Text = _trace.Prompt;
        Echo(dump.Line);
    }

    public void BeginDisassembly(GizmoDisassembly puzzle)
    {
        if (_editor.CombatUnlocked)
            return;

        _trace.Begin(puzzle);
        _promptLabel.Text = _trace.Prompt;
        _prompt?.Clear();
        if (puzzle.Retry)
            _screen.Add(Loc.GetString("gizmo-disasm-retry"));
        _screen.Add(Loc.GetString("gizmo-disasm-title") + "  /  " +
            Loc.GetString("gizmo-disasm-stage", ("stage", puzzle.Stage + 1), ("total", GizmoDisassembly.Total)));
        _screen.Add("");
        _screen.AddRange(_trace.Listing());
        _screen.Add("");
        Echo(Loc.GetString("gizmo-disasm-input"));
        if (_page == 0)
            _prompt?.GrabKeyboardFocus();
        PaintTitle();
    }

    private void Submit(HistoryLineEdit prompt, string text)
    {
        var line = text.Trim();
        prompt.Clear();
        if (line.Length == 0 || line.Length > GizmoOs.MaxLine)
            return;
        if (_trace.Waiting)
            return;
        Echo(_trace.Prompt + line);
        if (_trace.Active)
        {
            if (line.Equals("x", StringComparison.OrdinalIgnoreCase))
            {
                if (_trace.Memory is { } memory)
                    Echo(memory);
                else if (_trace.Examine() is { } request)
                {
                    _promptLabel.Text = _trace.Prompt;
                    OnExamineMemory?.Invoke(request);
                }
                return;
            }

            var choice = _trace.Submit(line);
            _promptLabel.Text = _trace.Prompt;
            if (choice != null)
                OnTraceAnswer?.Invoke(choice);
            else if (_trace.Active)
                Echo(Loc.GetString("gizmo-disasm-input"));
            else
                PaintTitle();
            return;
        }

        if (WikiCommand(line) || GitCommand(line))
            return;
        if (line == "learn")
        {
            OpenHub(learn: true);
            return;
        }
        if (line == "nuggets")
        {
            OpenHub("", true);
            return;
        }
        if (line is "hub" or "ls" || line.StartsWith("load ", StringComparison.Ordinal))
        {
            OpenHub(line.StartsWith("load ", StringComparison.Ordinal) ? line[5..] : "");
            return;
        }
        if (StudioCommand(line) || OpenSprites(line))
            return;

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
        if (_watching)
            return;
        if (page == 0)
            _prompt?.GrabKeyboardFocus();
        else if (page == 1)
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

        var name = _page == 0 && _trace.Active ? "sh / GZ-4" : TagNames[_page];
        if (_page == 1)
            name += _editor.Panel ? " ui" : _editor.Game ? " game" : " board";
        if (_page == 1 && _editor.File.Length > 0)
            name += "  " + _editor.File;
        _title.Text = " " + (_page + 1) + ":" + name;
    }

    public event Action<GizmoHubRequest>? OnHub;
    private GizmoHubWindow? _hub;
    private GizmoWikiWindow? _wiki;

    private bool WikiCommand(string line)
    {
        if (line != "wiki" && !line.StartsWith("wiki ", StringComparison.Ordinal))
            return false;
        OpenWiki(line[4..].Trim());
        return true;
    }

    private void OpenWiki(string topic = "")
    {
        _wiki?.Close();
        _wiki = new GizmoWikiWindow(_watching ? null : (category, key) => OpenHub(lesson: (category, key)),
            _parts, topic, _watching ? null : () => OpenHub(nuggets: true));
        _wiki.OnClose += () => _wiki = null;
        _wiki.OpenCentered();
    }

    internal void HubResult(GizmoHubResult result)
    {
        if (_watching)
            return;
        if (result.Imports != null)
            _imports = result.Imports;
        if (result.Packages != null)
        {
            if (!result.AppendPackages)
                _packages.Clear();
            _packages.AddRange(result.Packages);
            _stepVm = null;
        }
        if (GitResult(result))
            return;
        _hub?.Receive(result);
        _studio?.ReceiveHub(result);
    }

    internal bool LoadHubFile(GizmoHubResult result)
    {
        if (_watching || result.Item is not { } item || item.Kind == "scheme")
            return false;
        var game = item.Kind is "game" or "map";
        if (game ? !GizmoProject.Fits(result.Text) :
            result.Text.Length > (item.Kind == "ui" ? GizmoLayout.Limit : GizmoTerminalComponent.BoardLimit))
            return false;
        if (result.Action == "learn" && item.Kind == "board" && _originalLayout == null)
            return false;
        CloseStudio();
        PanelMode(item.Kind == "ui");
        if (!_editor.SetText(result.Text, game))
            return false;
        _editor.File = item.Name;
        if (item.Kind == "board")
        {
            _boardBuffer = result.Text;
            _layout = result.Panel;
            _blocks.Load(result.Blocks);
        }
        _previewSource = null;
        PaintTitle();
        Launch(result.Action == "learn" && result.Blocks.Length > 0 ? 2 : 1);
        return true;
    }

    private void OpenHub(string name = "", bool nuggets = false, bool learn = false, (int Category, string Key)? lesson = null)
    {
        if (_watching)
            return;
        _hub?.Close();
        string Mode() => _editor.Panel ? "ui" : _editor.Game ? "game" : "code";
        _hub = new GizmoHubWindow(Mode(), name == "" ? _editor.File : name, q => OnHub?.Invoke(q),
            kind => kind == "board" ? new GizmoHubRequest("commit") :
                kind == Mode() || kind == "lib" && !_editor.Panel ? new GizmoHubRequest("commit") { Text = _editor.Text } : null,
            LoadHubFile);
        _hub.Saved = q =>
        {
            if (q.Kind == Mode() && q.Text == _editor.Text)
                _editor.File = q.Name;
            PaintTitle();
        };
        _hub.OnClose += () => _hub = null;
        _hub.OpenCentered();
        _hub.Parts = _parts;
        if (lesson is { } target)
            _hub.Learn(target.Category, target.Key);
        else
            _hub.Start(learn ? "learn" : nuggets ? "lib" : "", nuggets ? name : "");
    }

    internal void OnEditor(string line)
    {
        if (WikiCommand(line) || StudioCommand(line))
            return;
        if (line is "q" or "q!" or "quit")
        {
            CloseApp();
            return;
        }

        if (line.StartsWith("goto ", StringComparison.Ordinal) && int.TryParse(line[5..], out var row))
        {
            _editor.GoTo(row);
            return;
        }
        if (line.StartsWith("help ", StringComparison.Ordinal))
        {
            _editor.ShowHelp(GizmoPartHelp.Describe(line[5..], _parts, IoCManager.Resolve<IPrototypeManager>()));
            return;
        }
        if (line is "map" or "map!" || line.StartsWith("map ", StringComparison.Ordinal) || line.StartsWith("map! ", StringComparison.Ordinal))
        {
            var template = line.Split(' ', 2).ElementAtOrDefault(1)?.Trim().ToUpperInvariant() ?? "";
            if (template is not ("" or "E1M1" or "WL6"))
            {
                _editor.ShowHelp(GizmoPartHelp.Describe("map", _parts, IoCManager.Resolve<IPrototypeManager>()));
                return;
            }
            if (_editor.Panel || !line.StartsWith("map!", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(_editor.Text))
            {
                _editor.SetErrors([Loc.GetString("gizmo-map-busy")]);
                return;
            }
            _editor.Game = true;
            _editor.File = "";
            _editor.SetText(template == "" ? GizmoArcadeLevel.Example :
                GizmoArcadeLevel.Template(template == "WL6" ? GizmoArcadeMap.Castle : GizmoArcadeMap.Hangar,
                    IoCManager.Resolve<IResourceCache>()));
            PaintTitle();
            return;
        }
        if (line is "learn" or "example")
        {
            OpenHub(learn: true);
            return;
        }
        if (line == "example!" || line.StartsWith("example ") || line.StartsWith("example! "))
        {
            var exampleId = line.Split(' ', 2).ElementAtOrDefault(1)?.Trim() ?? "";
            if (!GizmoExamples.Library.TryGetValue(exampleId == "clock" ? "shift" : exampleId, out var pair))
            {
                _editor.ShowHelp(GizmoPartHelp.Describe("examples", _parts, IoCManager.Resolve<IPrototypeManager>()));
                return;
            }
            if (_originalLayout == null || !line.StartsWith("example! ") &&
                (!string.IsNullOrWhiteSpace(_editor.Panel ? _boardBuffer : _editor.Text) || !string.IsNullOrWhiteSpace(LayoutSource)))
            {
                _editor.SetErrors([Loc.GetString(_originalLayout == null ? "gizmo-example-locked" : "gizmo-example-busy")]);
                return;
            }
            PanelMode(false);
            _editor.Game = false;
            _editor.File = "";
            _editor.SetText(pair.Source);
            _layout = pair.Layout;
            _boardBuffer = pair.Source;
            PaintTitle();
            return;
        }
        if (line is "version 1" or "version 2" or "version 3")
        {
            OnCommand?.Invoke(line);
            return;
        }
        if (line == "sim" || line.StartsWith("sim ", StringComparison.Ordinal))
        {
            if (_editor.Panel || _editor.Game)
            {
                _editor.SetErrors([":board"]);
                return;
            }
            if (line == "sim reset")
            {
                _stepVm = null;
                _stepHost.ResetScene();
            }
            if (line.StartsWith("sim add ") || line.StartsWith("sim remove "))
                _stepHost.Place(line);
            else if (line != "sim reset")
                Step(line.Length == 3 ? "step" : "step" + line[3..], true);
            _editor.ShowHelp(_stepHost.Scene());
            return;
        }
        if (line == "nuggets")
        {
            OpenHub("", true);
            return;
        }
        if (line == "ui")
        {
            if (_editor.Game)
            {
                _editor.SetErrors(["game file. use :board"]);
                return;
            }
            PanelMode(true);
            return;
        }
        if (line == "preview" || _editor.Panel && line is "make" or "flash")
        {
            if (!GizmoLayout.TryParse(LayoutSource, out var panel, out var at, _parts.Any(p => p.Linked && p.Part == "GraphicsCpu")))
                _editor.SetErrors([$"GizmoUI L{at}"]);
            else if (line == "preview")
            {
                _previewPanel?.Close();
                _previewPanel = new GizmoPanelWindow();
                _previewPanel.Display(new GizmoPanelView(LayoutSource, panel.FirstPage, new(), false, 0));
                _previewPanel.OpenCentered();
            }
            else if (line == "flash")
                OnUpload?.Invoke(Packed(_boardBuffer, false), "");
            else
                _editor.SetErrors(["GizmoUI OK"]);
            return;
        }
        if (line is "board" or "make board" && _editor.Game &&
            (_editor.Text.Length > GizmoTerminalComponent.BoardLimit ||
                _editor.Text.Count(c => c == '\n') >= GizmoTerminalComponent.BoardLines))
        {
            _editor.SetErrors([Loc.GetString("gizmo-script-error-too-long")]);
            return;
        }
        if (line == "game" || line == "board")
        {
            PanelMode(false);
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

            OnUpload?.Invoke(Packed(_editor.Text, false), "");
            return;
        }

        if (line == "flashcart")
        {
            if (!_editor.Game)
            {
                _editor.SetErrors(new[] { "board file. use :flash" });
                return;
            }

            OnWriteGame?.Invoke(Packed(_editor.Text, true));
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

        if (line == "step" || line.StartsWith("step ") || line.StartsWith("mock "))
        {
            Step(line);
            return;
        }

        if (OpenSprites(line) || GeometryHelp(line))
            return;

        if (line == "cmp")
        {
            var editor = _editor.Text.Replace("\r", "");
            var board = _loadedSource.Replace("\r", "");
            _editor.SetErrors(new[] { editor == board ? "same" : "different" });
            return;
        }

        var args = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 0)
            return;
        if (args[0] is "hub" or "w" or "write" or "wq" or "x" or "e" or "edit")
        {
            OpenHub(args.Length == 2 ? args[1].Trim() : _editor.File);
            return;
        }
        _editor.SetErrors(new[] { "Unknown command. Use :help" });
    }

    private GizmoInterpreter? _stepVm;
    private bool _stepStarted;
    private string _stepText = "";

    private readonly QuietHost _stepHost = new();

    private void Step(string command, bool simulate = false)
    {
        if (_stepHost.Simulating != simulate)
            _stepVm = null;
        _stepHost.Simulating = simulate;
        _stepHost.Trace.Clear();
        if (_editor.Game)
        {
            _previewSource = null;
            var result = _gameBoard.Step(Packed(_editor.Text, true));
            ShowStep(result);
            Launch(3);
            return;
        }

        if (_stepText != _editor.Text || _stepVm == null)
        {
            _stepVm = null;
            _stepText = _editor.Text;
            _stepStarted = false;
            var program = GizmoParser.Parse(Packed(_editor.Text, false),
                _parts.Where(p => p.Linked).ToDictionary(p => p.Name, p => p.Role),
                _parts.Where(p => p.Linked).ToDictionary(p => p.Name, p => p.Harmful), out var errors, libraries: _imports);
            if (errors.Count > 0)
            {
                ShowStep(errors[0].ToString());
                return;
            }

            _stepHost.Fields.Clear();
            _stepVm = new GizmoInterpreter(program, _stepHost);
        }

        var args = command.Split(' ', 4, StringSplitOptions.RemoveEmptyEntries);
        if (args[0] == "mock")
        {
            if (args.Length != 4 || !_parts.Any(p => p.Linked && p.Name == args[1]))
            {
                ShowStep("mock part field value");
                return;
            }
            _stepHost.Write(args[1], args[2], QuietHost.Parse(args[3]));
            ShowStep(command);
            return;
        }

        var kind = _stepStarted ? GizmoEventKind.Tick : GizmoEventKind.Start;
        if (args.Length > 1 && !Enum.TryParse(args[1], true, out kind))
        {
            ShowStep("step event [part] [value]");
            return;
        }
        var target = args.Length > 2 ? args[2] : "";
        if (simulate)
            _stepHost.Advance();
        if (!_stepVm.Has(kind, target))
        {
            _stepStarted |= kind == GizmoEventKind.Start;
            ShowStep("no handler " + kind + " " + target);
            return;
        }
        if (args.Length == 4)
        {
            var variable = kind switch
            {
                GizmoEventKind.Signal => "signal",
                GizmoEventKind.Type => "typed",
                GizmoEventKind.Hear => "heard",
                GizmoEventKind.Enter => "item",
                _ => "value",
            };
            _stepVm.Variables[variable] = QuietHost.Parse(args[3]);
        }
        _stepStarted = true;
        _stepHost.Trace.Clear();
        var failed = _stepVm.Fire(kind, target);
        if (failed != null)
            ShowStep(failed.ToString());
        else
        {
            _stepHost.Trace.Insert(0, $"{kind} {target}  ops {_stepVm.Spent}");
            _editor.SetErrors(_stepHost.Trace);
        }
    }

    private void ShowStep(string result)
    {
        if (_stepHost.Simulating)
            _stepHost.Trace.Add(result);
        _editor.SetErrors(new[] { result });
        var cut = result.IndexOf(':');
        if (cut > 0 && int.TryParse(result[..cut], out var line))
            _editor.Mark(line);
    }

    private void RunGame()
    {
        _previewSource = null;
        _gameStatus.Text = _gameBoard.Play(Packed(_editor.Text, true));
        if (_gameStatus.Text.Length == 0)
            _gameStatus.Text = _gameBoard.ArcadeActive
                ? Loc.GetString("gizmo-arcade-focus")
                : "running. arrows move, click acts.";
    }

    internal IReadOnlyList<string> Diagnostics => _editor.Diagnostics;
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
        GizmoParser.Parse(Packed(_editor.Text, game), roles, harm, out var errors, game, pictures, libraries: _imports);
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
        RefreshShell();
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
            if (_seen.Count > 0 && !_trace.Active)
            {
                _screen.Clear();
                SetShell("");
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
        _seen = next;
        RefreshShell();
    }

    private void RefreshShell()
    {
        if (_screen.Count > 40)
            _screen.RemoveRange(0, _screen.Count - 40);
        SetShell(string.Join("\n", _screen));
        _followShell = 3;
    }

    private void SetShell(string text)
    {
        if (_shellSource == text)
            return;
        _shellSource = text;
        ReflowShell();
    }

    private void ReflowShell()
    {
        _shellWidth = _shellScroll.PixelSize.X;
        _shellScale = UIScale;
        if (_shellWidth == 0 || _font == null)
            return;
        var advance = _font.GetCharMetrics(new System.Text.Rune('0'), _shellScale)?.Advance ?? 12;
        var columns = Math.Max(24, (_shellWidth - (int) (24 * _shellScale)) / Math.Max(1, advance));
        _shell.Text = string.Join("\n", GizmoCodeEdit.WrapLines(_shellSource.Split('\n'), columns));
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
        _settings.RefreshTheme();
        _blocks.RefreshTheme();
        _bootText.FontColorOverride = text;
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
        RefreshChrome();
    }

    protected override void ExitedTree()
    {
        GizmoTermTheme.Changed -= RefreshChrome;
        _settings.SaveIfChanged();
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
                new StyleProperty(LineEdit.StylePropertySelectionColor, GizmoTermTheme.Text.WithAlpha(0.13f)),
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

    public void Caption(string text) => _label.Text = " " + text;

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

public sealed partial class QuietHost : IGizmoHost, IGizmoAutomation
{
    public readonly Dictionary<(string, string), GizmoValue> Fields = new();
    public readonly List<string> Trace = new();

    public static GizmoValue Parse(string text) => double.TryParse(text, System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var value) ? new GizmoValue(value) : new GizmoValue(text);

    private void Log(string text)
    {
        if (Trace.Count < 8)
            Trace.Add(text);
    }

    public void Write(string part, string key, GizmoValue value)
    {
        if (Simulating && key is "grab" or "drop" or "store" or "take" or "throw" or "use" or "apply" or "activate")
        {
            Hand(key);
            return;
        }
        if (Fields.Count < 128 || Fields.ContainsKey((part, key)))
            Fields[(part, key)] = value;
        Log($"write {part} {key} {value}");
    }

    public double Time { get; private set; }
    public double Random(double min, double max) => min;
    public double ReadInput(string part) => Read(part, "value").AsNumber();
    public void Output(string part, GizmoValue value) => Log($"output {part} {value}");
    public void Say(string part, string text) => Log($"say {part} {text}");
    public void Show(string part, string text) => Log($"show {part} {text}");
    public void Beep(string part) => Log($"beep {part}");
    public void SetTimer(string name, double seconds) => Log($"settimer {name} {seconds}");
    public void Drive(string part, GizmoDriveMode mode)
    {
        if (Simulating)
            _drive = mode;
        Log($"drive {part} {mode}");
    }
    public GizmoValue Read(string part, string field)
    {
        if (Fields.TryGetValue((part, field == "" ? "value" : field), out var value))
            return value;
        return Simulating ? Sensor(field) : GizmoValue.Zero;
    }
    public void Send(string part, string text) => Log($"send {part} {text}");
    public void Tune(string part, double frequency) => Log($"tune {part} {frequency}");
    public void Pulse(string part) => Log($"pulse {part}");
    public void Play(string part, string sound) => Log($"play {part} {sound}");
    public void Point(string part) => Log($"point {part}");
    public void Pull(string part, bool start) => Log($"pull {part} {start}");
    public void Door(string mode) => Log($"door {mode}");
    public void Dispense() => Log($"dispense ");
    public void Fire() => Log($"fire ");
    public void Target(string mode) => Log($"target {mode}");
    public void Throw(string part) => Write(part, "throw", GizmoValue.One);
}
