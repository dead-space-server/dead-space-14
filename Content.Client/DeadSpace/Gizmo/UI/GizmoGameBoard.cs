// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Input;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.ResourceManagement;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Shared.Utility;
using Robust.Client.UserInterface;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoGameBoard : Control, IGizmoHost, IGizmoGameHost
{
    private const float Field = 160f;
    private const float Box = 18f;

    private static readonly Dictionary<string, GizmoPartRole> NoParts = new();
    private static readonly Dictionary<string, bool> NoHarm = new();
    private static readonly SoundSpecifier BeepSound = new SoundPathSpecifier("/Audio/Effects/Arcade/player_charge.ogg");

    private static readonly SoundSpecifier AttackSound = new SoundPathSpecifier("/Audio/Effects/Arcade/player_attack.ogg");
    private static readonly SoundSpecifier PickupSound = new SoundPathSpecifier("/Audio/Effects/Arcade/player_heal.ogg");
    private static readonly SoundSpecifier WinSound = new SoundPathSpecifier("/Audio/Effects/Arcade/win.ogg");
    private static readonly SoundSpecifier LoseSound = new SoundPathSpecifier("/Audio/Effects/Arcade/gameover.ogg");

    private int _sequence;
    private byte _pendingAudio;
    private byte _pendingVolume;
    private int _audioStage = -1;

    public void Sound(byte sound, byte volume)
    {
        _pendingAudio = sound;
        _pendingVolume = volume;
    }

    private void PlayEffect(byte sound, byte volume)
    {
        if (volume == 0 || _soundDelay > 0 || GizmoAudioCatalog.PathFor(sound) is not { } path)
            return;
        _soundDelay = 0.18f;
        _audio ??= IoCManager.Resolve<IEntityManager>().System<SharedAudioSystem>();
        _audio.PlayGlobal(new SoundPathSpecifier(path), Filter.Local(), false,
            AudioParams.Default.WithVolume(GizmoAudioCatalog.Decibels(volume)));
    }
    private int _soundTick = -1;
    private float _soundDelay;
    private bool _endSound;

    private readonly List<Actor> _actors = new();
    private readonly List<LabelMark> _labels = new();
    private readonly List<TimerMark> _timers = new();
    private readonly HashSet<string> _held = new();
    private readonly Random _random = new();

    private IPrototypeManager? _prototypes;
    private IResourceCache? _resources;
    private SharedAudioSystem? _audio;
    private HashSet<string> _pictures = new();
    private GizmoInterpreter? _vm;
    private string _fault = "";
    private bool _over;
    private bool _paused;
    internal bool FocusToRun { get; init; }
    private string _running = "";
    private bool _won;
    private bool _beeped;
    private int _score;
    private float _clock;
    private float _tick;

    public Action<string, bool>? Controller;

    public void Receive(GizmoMatchView frame)
    {
        _pendingHud = frame;
        if (_sequence != frame.Sequence)
        {
            _sequence = frame.Sequence;
            Sound(frame.Sound, frame.Volume);
        }
        _arcadeState = frame.Arcade;
        _score = frame.Score;
        _over = frame.Over;
        _won = frame.Won;
        _actors.Clear();
        _labels.Clear();
        foreach (var f in frame.Figures)
            _actors.Add(new Actor { Picture = f.Image, X = f.X, Y = f.Y });
        foreach (var label in frame.Labels)
            _labels.Add(new LabelMark(label.X, label.Y, label.Image));
    }

    public GizmoGameBoard()
    {
        CanKeyboardFocus = true;
        KeyboardFocusOnClick = true;
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        VerticalExpand = true;
        HorizontalExpand = true;
        MinSize = new Vector2(220, 220);
        OnKeyBindDown += OnKey;
        OnKeyBindUp += args =>
        {
            if (_arcadeState != null && CaptureArcade(args))
            {
                if (args.Function == EngineKeyFunctions.UIClick)
                    EndSelection(args.RelativePixelPosition);
                return;
            }
            if (!TryCommand(args.Function, out var command))
                return;
            args.Handle();
            Controller?.Invoke(command, false);
            _held.Remove(command);
        };
    }

    public string Play(string source, bool focus = true)
    {
        _prototypes ??= IoCManager.Resolve<IPrototypeManager>();
        _pictures = GizmoGamePictures.Collect(_prototypes);
        _actors.Clear();
        _labels.Clear();
        _timers.Clear();
        _held.Clear();
        _score = 0;
        _clock = 0;
        _tick = 0;
        _over = false;
        _won = false;
        _beeped = false;
        _fault = "";
        _pendingHud = null;
        SetHud(null);
        _vm = null;
        _dirtyHud = false;
        _arcadeState = null;
        _anchor = null;
        _painting = false;
        _localGame = null;
        _localCheckpoint = null;
        RefreshCampaign();
        _soundTick = -1;
        _pendingAudio = 0;
        _painting = false;
        _endSound = false;
        _arcadeScreen?.Dispose();
        _arcadeScreen = null;
        _arcadePressed.Clear();
        _map = false;

        if (source.Length > GizmoGameCartridgeComponent.MaxSource)
        {
            _fault = Loc.GetString("gizmo-game-too-long", ("max", GizmoGameCartridgeComponent.MaxSource));
            return _fault;
        }

        var map = GizmoArcadeLevel.Identify(source);
        if (map != GizmoArcadeMap.None || GizmoArcadeLevel.Editable(source))
        {
            var resources = IoCManager.Resolve<IResourceCache>();
            try
            {
                _localGame = map == GizmoArcadeMap.None
                    ? new GizmoArcadeGame(GizmoArcadeLevel.Compile(source, resources))
                    : new GizmoArcadeGame(map, resources);
            }
            catch (GizmoScriptException e)
            {
                return _fault = new GizmoScriptError(e.Line, e.Message).ToString();
            }
            _running = source;
            _arcadeState = _localGame.Snapshot();
            RefreshCampaign();
            if (focus)
                GrabKeyboardFocus();
            return "";
        }

        var program = GizmoParser.Parse(source, NoParts, NoHarm, out var errors, true, _pictures);
        if (errors.Count > 0)
        {
            _fault = errors[0].ToString();
            return _fault;
        }

        _running = source;
        _vm = new GizmoInterpreter(program, this);
        _dirtyHud = true;
        var failed = _vm.Fire(GizmoEventKind.Start);
        SetHud(program.Hud, program.Hud?.Values(_vm, _score), 0, _over);
        if (failed != null)
            _fault = failed.ToString();
        if (focus)
            GrabKeyboardFocus();
        return _fault;
    }

    public bool Paused => _paused;

    public void Pause(bool paused)
    {
        _paused = paused;
    }

    public string Step(string source)
    {
        _paused = true;
        if (_localGame != null && source == _running)
        {
            _localGame.Advance(_held);
            _arcadeState = _localGame.Snapshot();
            RefreshCampaign();
            return "tick";
        }
        if (_vm == null || source != _running || _over)
        {
            var fault = Play(source);
            _paused = true;
            return fault.Length == 0 ? "start" : fault;
        }

        _labels.Clear();
        _dirtyHud = true;
        var failed = _vm.Fire(GizmoEventKind.Tick);
        if (failed == null)
            return "tick";
        _fault = failed.ToString();
        return _fault;
    }

    private void OnKey(GUIBoundKeyEventArgs args)
    {
        if (_arcadeState != null && CaptureArcade(args))
        {
            BeginStroke(args);
            return;
        }
        if (!TryCommand(args.Function, out var command))
            return;

        args.Handle();
        if (Controller != null)
        {
            if (_held.Add(command))
                Controller(command, true);
            return;
        }
        if (_over || _vm == null)
            return;

        _held.Add(command);
        _dirtyHud = true;
        var failed = _vm.Fire(GizmoEventKind.Press, command);
        if (failed != null)
            _fault = failed.ToString();
    }

    protected override void KeyboardFocusExited()
    {
        foreach (var key in _held)
            Controller?.Invoke(key, false);
        _held.Clear();
        _arcadePressed.Clear();
        _painting = false;
        _anchor = null;
        base.KeyboardFocusExited();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        UpdateHud();
        if (_arcadeState != null)
        {
            UpdateArcade(args.DeltaSeconds);
            PlayArcadeSound(_arcadeState, args.DeltaSeconds);
            return;
        }
        _soundDelay = MathF.Max(0, _soundDelay - args.DeltaSeconds);
        if (_pendingAudio != 0)
        {
            if (VisibleInTree && HasKeyboardFocus())
                PlayEffect(_pendingAudio, _pendingVolume);
            _pendingAudio = 0;
        }
        if (_vm == null || _over || _paused || _fault.Length > 0 || FocusToRun && (!VisibleInTree || !HasKeyboardFocus()))
            return;

        _clock += args.DeltaSeconds;
        _beeped = false;
        for (var i = _timers.Count - 1; i >= 0; i--)
        {
            var timer = _timers[i];
            timer.Remaining -= args.DeltaSeconds;
            if (timer.Remaining > 0)
            {
                _timers[i] = timer;
                continue;
            }

            var name = timer.Name;
            _timers.RemoveAt(i);
            _dirtyHud = true;
            var failed = _vm.Fire(GizmoEventKind.Timer, name);
            if (failed != null)
            {
                _fault = failed.ToString();
                return;
            }
        }

        _tick += args.DeltaSeconds;
        if (_tick < 0.05f)
            return;

        _tick = 0;
        ReadHeld();
        _labels.Clear();
        _dirtyHud = true;
        var tickFailed = _vm.Fire(GizmoEventKind.Tick);
        if (tickFailed != null)
            _fault = tickFailed.ToString();
    }

    internal Texture GetFrame(SpriteSpecifier sprite)
    {
        if (sprite is SpriteSpecifier.Rsi rsi)
        {
            _resources ??= IoCManager.Resolve<IResourceCache>();
            if (_resources.TryGetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / rsi.RsiPath, out var resource) &&
                resource.RSI.TryGetState(rsi.RsiState, out var state))
                return state.Frame0;
        }

        return IoCManager.Resolve<IEntityManager>().System<SpriteSystem>().Frame0(sprite);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        handle.DrawRect(new UIBox2(0, 0, PixelSize.X, PixelSize.Y), Color.FromHex("#12141c"));
        if (_arcadeState is { } state)
        {
            DrawArcade(handle, state);
            return;
        }
        if (_hud?.Layout.Dock == "full")
            return;
        var inset = _hud?.Layout.Dock is "top" or "bottom" ? _pane?.PixelSize.Y ?? 0 : 0;
        var side = Math.Min(PixelSize.X, PixelSize.Y - inset);
        if (side < 8)
            return;

        var originX = (PixelSize.X - side) / 2f;
        var originY = (PixelSize.Y - inset - side) / 2f + (_hud?.Layout.Dock == "top" ? inset : 0);
        var cell = side / Field;
        _prototypes ??= IoCManager.Resolve<IPrototypeManager>();

        foreach (var actor in _actors)
        {
            if (!actor.Visible)
                continue;
            Texture texture;
            if (GizmoSpriteCatalog.Find(actor.Picture) is { Crew: >= 0 } crew)
                texture = GizmoCrewSprites.Icon(crew);
            else if (GizmoGamePictures.Picture(_prototypes, actor.Picture) is { } picture)
                texture = GetFrame(picture);
            else
                continue;

            var x = originX + actor.X * cell;
            var y = originY + actor.Y * cell;
            var span = Box * cell;
            handle.DrawTextureRect(texture, new UIBox2(x, y, x + span, y + span));
        }

        var font = PdaArcadeArt.Font(12);
        foreach (var label in _labels)
            handle.DrawString(font, new Vector2(originX + label.X * cell, originY + label.Y * cell), label.Text, Color.FromHex("#9cffb0"));

        if (_hud?.Layout.Dock is not ("top" or "bottom"))
            handle.DrawString(font, new Vector2(6, 4), _score.ToString(), Color.White);
        if (_fault.Length > 0)
            handle.DrawString(font, new Vector2(originX + 8, originY + side / 2f), _fault, Color.FromHex("#ff9a9a"));
        else if (_over)
        {
            var banner = Loc.GetString(_won ? "gizmo-game-win" : "gizmo-game-lose");
            handle.DrawRect(new UIBox2(originX, originY + side / 2f - 14, originX + side, originY + side / 2f + 10), Color.FromHex("#12141c"));
            handle.DrawString(font, new Vector2(originX + 8, originY + side / 2f - 10), banner, Color.FromHex("#ffd23c"));
        }
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        if (_vm != null)
            GrabKeyboardFocus();
    }

    private void ReadHeld()
    {
        if (!HasKeyboardFocus())
            return;
        var input = IoCManager.Resolve<IInputManager>();
        _held.Clear();
        if (input.IsKeyDown(Keyboard.Key.Left) || input.IsKeyDown(Keyboard.Key.A))
            _held.Add("left");
        if (input.IsKeyDown(Keyboard.Key.Right) || input.IsKeyDown(Keyboard.Key.D))
            _held.Add("right");
        if (input.IsKeyDown(Keyboard.Key.Up) || input.IsKeyDown(Keyboard.Key.W))
            _held.Add("up");
        if (input.IsKeyDown(Keyboard.Key.Down) || input.IsKeyDown(Keyboard.Key.S))
            _held.Add("down");
        if (input.IsKeyDown(Keyboard.Key.Space) || input.IsKeyDown(Keyboard.Key.E))
            _held.Add("act");
    }

    private static bool TryCommand(BoundKeyFunction function, out string command)
    {
        if (function == ContentKeyFunctions.ArcadeLeft || function == EngineKeyFunctions.MoveLeft || function == EngineKeyFunctions.TextCursorLeft)
            command = "left";
        else if (function == ContentKeyFunctions.ArcadeRight || function == EngineKeyFunctions.MoveRight || function == EngineKeyFunctions.TextCursorRight)
            command = "right";
        else if (function == ContentKeyFunctions.ArcadeUp || function == EngineKeyFunctions.MoveUp || function == EngineKeyFunctions.TextCursorUp)
            command = "up";
        else if (function == ContentKeyFunctions.ArcadeDown || function == EngineKeyFunctions.MoveDown || function == EngineKeyFunctions.TextCursorDown)
            command = "down";
        else if (function == ContentKeyFunctions.Arcade1 || function == EngineKeyFunctions.Use)
            command = "act";
        else
        {
            command = "";
            return false;
        }

        return true;
    }

    private Actor? Find(string name)
    {
        foreach (var actor in _actors)
        {
            if (actor.Name == name)
                return actor;
        }

        return null;
    }

    private static float Num(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return 0;
        return (float) Math.Clamp(value, -40, 200);
    }

    public double Time => _clock;

    public double Random(double min, double max)
    {
        if (max < min)
            (min, max) = (max, min);
        return min + _random.NextDouble() * (max - min);
    }

    public double ReadInput(string part) => 0;

    public void Output(string part, GizmoValue value)
    {
    }

    public void Say(string part, string text)
    {
    }

    public void Show(string part, string text)
    {
    }

    public void Beep(string part)
    {
        if (_beeped)
            return;
        _beeped = true;
        _audio ??= IoCManager.Resolve<IEntityManager>().System<SharedAudioSystem>();
        _audio.PlayGlobal(BeepSound, Filter.Local(), false, AudioParams.Default.WithVolume(-8f));
    }

    private void PlayArcadeSound(GizmoArcadeFrame frame, float delta)
    {
        _soundDelay = MathF.Max(0, _soundDelay - delta);
        if (frame.Tick == _soundTick && frame.Stage == _audioStage)
            return;
        _soundTick = frame.Tick;
        _audioStage = frame.Stage;
        var ended = frame.Status is 1 or 2 or 3;
        var playEnd = ended && !_endSound;
        _endSound = ended;
        if (!HasKeyboardFocus() || !VisibleInTree || !playEnd && _soundDelay > 0)
            return;

        if (frame.Status != 4 && frame.Scenario is { Sound: > 0 } custom)
        {
            PlayEffect(custom.Sound, custom.Volume);
            return;
        }
        SoundSpecifier? sound = playEnd ? frame.Status == 2 ? LoseSound : WinSound
            : ended || frame.Status == 4 ? null
            : (frame.Effect & 1) != 0 ? AttackSound
            : (frame.Effect & 4) != 0 ? PickupSound : null;
        if (sound == null)
            return;
        _soundDelay = ended ? 0.6f : 0.18f;
        _audio ??= IoCManager.Resolve<IEntityManager>().System<SharedAudioSystem>();
        _audio.PlayGlobal(sound, Filter.Local(), false, AudioParams.Default.WithVolume(-12f));
    }

    public void SetTimer(string name, double seconds)
    {
        if (name.Length == 0 || name.Length > 24)
            return;
        for (var i = 0; i < _timers.Count; i++)
        {
            if (_timers[i].Name != name)
                continue;
            _timers[i] = new TimerMark(name, (float) seconds);
            return;
        }

        if (_timers.Count >= 8)
            return;
        _timers.Add(new TimerMark(name, (float) seconds));
    }

    public void Drive(string part, GizmoDriveMode mode)
    {
    }

    public GizmoValue Read(string part, string field) => GizmoValue.Zero;

    public void Send(string part, string text)
    {
    }

    public void Tune(string part, double frequency)
    {
    }

    public void Pulse(string part)
    {
    }

    public void Play(string part, string sound)
    {
    }

    public void Point(string part)
    {
    }

    public void Pull(string part, bool start)
    {
    }

    public void Door(string mode)
    {
    }

    public void Dispense()
    {
    }

    public void Fire()
    {
    }

    public void Target(string mode)
    {
    }

    public void Throw(string part)
    {
    }

    public void Sprite(string name, double x, double y, string picture)
    {
        if (name.Length == 0 || name.Length > 24 || picture.Length > 32 || !_pictures.Contains(picture) && !GizmoSpriteCatalog.Portrait(picture))
            return;
        var actor = Find(name);
        if (actor == null)
        {
            if (_actors.Count >= 16)
                return;
            actor = new Actor { Name = name };
            _actors.Add(actor);
        }

        actor.X = Num(x);
        actor.Y = Num(y);
        actor.Picture = picture;
        actor.Visible = true;
    }

    public void Move(string name, double dx, double dy)
    {
        var actor = Find(name);
        if (actor == null)
            return;
        actor.X = Num(actor.X + dx);
        actor.Y = Num(actor.Y + dy);
    }

    public void Place(string name, double x, double y)
    {
        var actor = Find(name);
        if (actor == null)
            return;
        actor.X = Num(x);
        actor.Y = Num(y);
    }

    public void Shown(string name, bool visible)
    {
        var actor = Find(name);
        if (actor != null)
            actor.Visible = visible;
    }

    public void Label(double x, double y, string text)
    {
        if (_labels.Count >= 6)
            return;
        if (text.Length > 48)
            text = text[..48];
        _labels.Add(new LabelMark(Num(x), Num(y), text));
    }

    public void ClearLabels() => _labels.Clear();

    public void AddScore(int amount) => _score = Math.Clamp(_score + amount, 0, 99999);

    public void Finish(bool won)
    {
        _over = true;
        _won = won;
    }

    public bool Held(string key) => _held.Contains(key);

    public bool Hit(string a, string b)
    {
        var left = Find(a);
        var right = Find(b);
        if (left == null || right == null || !left.Visible || !right.Visible)
            return false;
        return left.X < right.X + Box && left.X + Box > right.X && left.Y < right.Y + Box && left.Y + Box > right.Y;
    }

    public double X(string name) => Find(name)?.X ?? 0;

    public double Y(string name) => Find(name)?.Y ?? 0;

    public int Score => _score;

    private sealed class Actor
    {
        public string Name = "";
        public string Picture = "";
        public float X;
        public float Y;
        public bool Visible = true;
    }

    private readonly record struct LabelMark(float X, float Y, string Text);

    private record struct TimerMark(string Name, float Remaining);
}
