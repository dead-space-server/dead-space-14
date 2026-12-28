// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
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
    private string _fault = "";
    private bool _over;
    private bool _won;
    private int _score;
    private float _clock;

    public readonly EntityUid Cartridge;
    public readonly string Source;
    public readonly int Revision;
    public readonly Dictionary<EntityUid, int> Seats = new();
    public readonly Dictionary<EntityUid, TimeSpan> NextInput = new();
    public bool Failed => _fault != "";
    public bool Ended => _over;

    public GizmoMatch(EntityUid cart, string source, IPrototypeManager prototypes, int revision)
    {
        Cartridge = cart;
        Source = source;
        Revision = revision;
        _pictures = GizmoGamePictures.Collect(prototypes);
        if (source.Length > GizmoGameCartridgeComponent.MaxSource)
        {
            _fault = "size";
            return;
        }
        var program = GizmoParser.Parse(source, NoParts, NoHarm, out var errors, true, _pictures);
        if (errors.Count != 0)
        {
            _fault = errors[0].ToString();
            return;
        }
        _vm = new GizmoInterpreter(program, this);
        _fault = _vm.Fire(GizmoEventKind.Start)?.ToString() ?? "";
    }

    public GizmoMatchView Snapshot(int seat, int best) =>
        new(Revision, seat, Score, best, _over, _won,
            _actors.Where(a => a.Visible).Select(a => new GizmoFigure(a.X, a.Y, a.Picture)).ToArray(),
            _labels.Select(l => new GizmoFigure(l.X, l.Y, l.Text)).ToArray());

    public void Leave(EntityUid viewer)
    {
        if (Seats.Remove(viewer, out var seat) && seat != 0)
            _held.RemoveWhere(k => k.StartsWith("p2", StringComparison.Ordinal) == (seat == 2));
        NextInput.Remove(viewer);
    }

    public void Key(EntityUid user, string command, bool down, TimeSpan now)
    {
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
        if (name.Length == 0 || name.Length > 24 || picture.Length > 32 || !_pictures.Contains(picture))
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
