// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Arcade;
using System.Linq;
using Robust.Shared.ContentPack;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class GizmoMatch : IGizmoHost, IGizmoGameHost
{
    private const float Box = 18f;

    private static readonly Dictionary<string, GizmoPartRole> NoParts = new();
    private static readonly Dictionary<string, bool> NoHarm = new();

    private readonly List<Actor> _actors = new();
    private readonly List<LabelMark> _labels = new();
    private readonly List<TimerMark> _timers = new();
    private readonly HashSet<string> _held = new();
    private readonly Random _random = new();

    private HashSet<string> _pictures = new();
    private GizmoInterpreter? _vm;
    private GizmoArcadeGame? _arcade;
    private readonly IResourceManager? _resources;
    private TimeSpan _restartAt;
    public GizmoArcadeGame.Checkpoint? Progress { get; private set; }
    private readonly HashSet<string> _pressed = new();
    private readonly GizmoGameHud? _hud;
    private string[]? _hudValues;
    public bool Arcade => _arcade != null;
    public bool SinglePlayer => Arcade || _hud != null;
    public string PanelSource => _hud?.Text ?? Source;
    public GizmoWallFace? HudFace(int width, int height)
    {
        if (_hud == null || _hud.Layout.Dock != "full" || _hudValues == null)
            return null;
        string Read(string key) => Array.IndexOf(_hud.Fields, key) is var i && i >= 0 ? _hudValues[i] : "";
        var face = GizmoWallFace.Read(_hud.Layout, "", Read);
        if (!_hud.Layout.PublicWall || _hud.Layout.Mode != "shared")
            return null;
        GizmoWallGrid? grid = null;
        if (_hud.Grid is { } cells && cells.VisibleFor(Read))
        {
            var data = Read(cells.Binding);
            var length = Math.Min(data.Length, cells.Rows * cells.Columns);
            var selected = int.TryParse(Read(cells.Selection), out var index) ? index : -1;
            grid = new GizmoWallGrid(cells.Columns, cells.Rows, cells.Group, cells.Tiles, data[..length], selected);
        }
        if (face == null && grid != null)
            face = new GizmoWallFace(_hud.Layout.Theme, "", true, false, "", "", "", "", "", "", -1, false, width, height);
        return face == null ? null : face with { Width = width, Height = height, Grid = grid };
    }
    public bool CustomMap { get; }
    private string _fault = "";
    private bool _over;
    private bool _won;
    private int _score;
    private float _clock;
    private int _sequence;
    private byte _sound;
    private byte _volume;

    public void Sound(byte sound, byte volume)
    {
        _sound = sound;
        _volume = volume;
        _sequence = unchecked(_sequence + 1);
    }

    public readonly EntityUid Cartridge;
    public readonly string Source;
    public readonly int Revision;
    public readonly Dictionary<EntityUid, int> Seats = new();
    public readonly Dictionary<EntityUid, TimeSpan> NextInput = new();
    public bool Failed => _fault != "";
    public bool Ended => _over;

    public GizmoMatch(EntityUid cart, string source, IPrototypeManager prototypes, int revision, IResourceManager? resources = null, GizmoArcadeGame.Checkpoint? save = null)
    {
        _resources = resources;
        Progress = save;
        Cartridge = cart;
        Source = source;
        Revision = revision;
        if (source.Length > GizmoGameCartridgeComponent.MaxSource)
        {
            _fault = "size";
            return;
        }
        if (GizmoArcadeLevel.Editable(source))
        {
            try
            {
                _arcade = new GizmoArcadeGame(GizmoArcadeLevel.Compile(source, resources), revision);
                CustomMap = true;
            }
            catch (GizmoScriptException e)
            {
                _fault = e.Message;
            }
            return;
        }
        var map = GizmoArcadeLevel.Identify(source);
        if (map != GizmoArcadeMap.None)
        {
            _arcade = new GizmoArcadeGame(map, resources ?? IoCManager.Resolve<IResourceManager>());
            return;
        }
        _pictures = GizmoGamePictures.Collect(prototypes);
        var program = GizmoParser.Parse(source, NoParts, NoHarm, out var errors, true, _pictures);
        if (errors.Count != 0)
        {
            _fault = errors[0].ToString();
            return;
        }
        _hud = program.Hud;
        CustomMap = _hud != null;
        _vm = new GizmoInterpreter(program, this);
        _fault = _vm.Fire(GizmoEventKind.Start)?.ToString() ?? "";
        _hudValues = _hud?.Values(_vm, Score);
    }

    public GizmoMatchView Snapshot(int seat, int best) =>
        new(Revision, seat, Score, best, _over, _won,
            _actors.Where(a => a.Visible).Select(a => new GizmoFigure(a.X, a.Y, a.Picture)).ToArray(),
            _labels.Select(l => new GizmoFigure(l.X, l.Y, l.Text)).ToArray(), _arcade?.Snapshot(), _hudValues, _sequence, _sound, _volume,
            _arcade != null && CustomMap ? (Progress?.Stage + 1 ?? 0) : -1);

    public void Leave(EntityUid viewer)
    {
        if (Seats.Remove(viewer, out var seat) && seat != 0)
            _held.RemoveWhere(k => k.StartsWith("p2", StringComparison.Ordinal) == (seat == 2));
        if (Arcade && seat == 1)
        {
            _pressed.Clear();
            _held.Clear();
        }
        NextInput.Remove(viewer);
    }

    public bool Input(EntityUid user, string id, string value, TimeSpan now)
    {
        if (id is "!new" or "!resume")
        {
            if (_arcade == null || Failed || !CustomMap || Seats.GetValueOrDefault(user) != 1 ||
                now < _restartAt || value.Length != 0 || id == "!resume" && Progress == null)
                return false;
            _restartAt = now + TimeSpan.FromSeconds(2);
            var root = GizmoArcadeLevel.Compile(Source, _resources);
            _arcade = id == "!new" ? new GizmoArcadeGame(root, Revision) : Progress!.Resume(root, Revision);
            _score = _arcade.Score;
            _won = _over = false;
            _pressed.Clear();
            _held.Clear();
            return true;
        }
        if (_over || Failed || Seats.GetValueOrDefault(user) != 1 || now < NextInput.GetValueOrDefault(user) ||
            id.Length is < 3 or > 26 || id[0] != '@' || !"0123456789abcdef".Contains(id[1]) || value.Length > 80)
            return false;
        NextInput[user] = now + TimeSpan.FromSeconds(0.06);
        var key = id[2..];
        if (_arcade != null)
        {
            var stage = (byte) "0123456789abcdef".IndexOf(id[1]);
            return key.StartsWith('#')
                ? _arcade.BoardInput(stage, key[1..], value)
                : _arcade.Click(stage, key, value);
        }
        if (id[1] != '0' || _vm == null || _hud == null || !_hud.Input(_vm, key, value, _hudValues!))
            return false;
        _fault = _vm.Fire(GizmoEventKind.Click, key, 1200)?.ToString() ?? "";
        _hudValues = _hud.Values(_vm, Score);
        return !Failed;
    }

    public void Key(EntityUid user, string command, bool down, TimeSpan now)
    {
        if (Arcade)
        {
            if (_over || Seats.GetValueOrDefault(user) != 1 || !GizmoArcadeGame.Command(command))
                return;
            if (down)
            {
                if (_held.Add(command))
                    _pressed.Add(command);
            }
            else
                _held.Remove(command);
            return;
        }
        if (_vm == null || _over || Failed || !Seats.TryGetValue(user, out var seat) || seat == 0 ||
            command is not ("left" or "right" or "up" or "down" or "act"))
            return;
        var key = seat == 1 ? command : "p2" + command;
        if (!down)
        {
            _held.Remove(key);
            return;
        }
        if (now < NextInput.GetValueOrDefault(user) || !_held.Add(key))
            return;
        NextInput[user] = now + TimeSpan.FromSeconds(0.06);
        _fault = _vm.Fire(GizmoEventKind.Press, key, 700)?.ToString() ?? "";
    }

    public void Advance()
    {
        if (_arcade != null)
        {
            if (!_over && Seats.ContainsValue(1))
            {
                foreach (var key in _held)
                {
                    if (key is not ("pause" or "use" or "letters" or "torch" or "inventory" or "consume"))
                        _pressed.Add(key);
                }
                _arcade.Advance(_pressed);
                Progress = _arcade.Save ?? Progress;
                _pressed.Clear();
                _over = _arcade.Ended;
                _won = _arcade.Won;
                _score = _arcade.Score;
            }
            return;
        }
        if (_vm == null || Failed || _over)
            return;
        _clock += 0.1f;
        for (var i = _timers.Count - 1; i >= 0; i--)
        {
            var timer = _timers[i];
            timer.Remaining -= 0.1f;
            if (timer.Remaining > 0)
            {
                _timers[i] = timer;
                continue;
            }

            var name = timer.Name;
            _timers.RemoveAt(i);
            var failed = _vm.Fire(GizmoEventKind.Timer, name, 400);
            if (failed != null)
            {
                _fault = failed.ToString();
                return;
            }
        }


        _labels.Clear();
        _fault = _vm.Fire(GizmoEventKind.Tick, budget: 1800)?.ToString() ?? "";
        if (_hud != null)
            _hudValues = _hud.Values(_vm, Score);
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

    public void Beep(string part) { }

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
            if (_actors.Count >= 20)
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
        if (_labels.Count >= 8)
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
