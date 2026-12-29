// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Shared.ContentPack;
using static Content.Shared.DeadSpace.Gizmo.Arcade.GizmoArcadeLevel;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private sealed class Enemy(byte id, Prop prop, Sector sector)
    {
        public Enemy Copy(Prop original) => new(Id, original, Sector)
        {
            Position = Position, Health = Health, Role = Role, Scale = Scale, ProtectedUntil = ProtectedUntil,
            Dash = Dash, DashSpeed = DashSpeed, PowerUp = PowerUp, NextAttack = NextAttack, Touching = Touching,
            Step = Step, Rule = Rule, Destination = Destination, Think = Think, Cooldown = Cooldown,
            Hit = Hit, Attack = Attack, Alert = Alert,
        };
        public readonly byte Id = id;
        public readonly string Name = prop.Texture;
        public Vector2 Position = prop.Point;
        public Sector Sector = sector;
        public int Health = prop.Health > 0 ? prop.Health : prop.Texture switch { "imp" or "elite" => 65, "dog" => 21, _ => 38 };
        public string Role = "";
        public ushort Scale = 100;
        public int ProtectedUntil;
        public int Dash;
        public int DashSpeed;
        public int PowerUp;
        public int NextAttack;
        public bool Touching;
        public bool Friendly => Role is "platform" or "pet" or "vehicle" or "trap" or "actor";
        public int Step = -1;
        public GizmoScenario.Enemy? Rule;
        public Vector2? Destination;
        public string Think = "";
        public int Cooldown = 11 + id % 6;
        public int Hit;
        public int Attack;
        public bool Alert;
    }

    private readonly List<Enemy> _enemies = new();
    private readonly List<Edge> _buttons = new();
    private readonly List<int> _items = new();
    private readonly HashSet<int> _secrets = new();
    private readonly byte[] _removed;
    private readonly int[] _ammo = [0, 50, 0, 0, 0, 0];
    private readonly bool[] _owned = [true, true, false, false, false, false];
    private readonly GizmoArcadeMap _map;
    public readonly GizmoArcadeLevel Level;
    private bool Hangar => _map == GizmoArcadeMap.Hangar;
    private Vector2 _position;
    private Vector2 _direction;
    private Sector _sector = default!;
    private float _angle;
    private float _floor;
    private int _time;
    private int _health = 100;
    private int _armor;
    private int _weapon = 1;
    private int _cooldown;
    private int _kills;
    private uint _doors;
    private int _lift;
    private bool _lower;
    private byte _effect;
    private byte _hint;
    private int _notice;
    private int _nextUse;
    private byte _state;
    private bool _started;
    private bool _letters;
    private GizmoArcadeFrame? _frame;
    public bool Ended => _next?.Ended ?? (_state is 1 or 2 or 3);
    public bool Won => _next?.Won ?? (_state is 1 or 3);
    private int _score;
    public int Score { get => _next?.Score ?? _score; private set => _score = value; }

    private readonly int _revision;

    public GizmoArcadeGame(GizmoArcadeMap map, IResourceManager resources)
        : this(new GizmoArcadeLevel(map, resources))
    {
    }

    public GizmoArcadeGame(GizmoArcadeLevel level, int revision = 0, int score = 0)
        : this(level, revision, score, null)
    {
    }

    private GizmoArcadeGame(GizmoArcadeLevel level, int revision, int score, Transfer? carry, bool restoring = false)
    {
        Level = level;
        Score = score;
        _revision = revision;
        _map = level.Map;
        _removed = new byte[(Level.Props.Length + 7) / 8];
        _angle = Level.SideView ? 0 : Level.Angle;
        _position = Level.Start;
        _direction = new Vector2(MathF.Cos(_angle), MathF.Sin(_angle));
        _sector = Level.Locate(_position) ?? throw new InvalidOperationException();
        _floor = _sector.Floor;
        if (_map == GizmoArcadeMap.Castle)
            _ammo[1] = 32;
        foreach (var e in Level.Edges)
        {
            if (e.Action is 1 or 11)
                _buttons.Add(e);
        }
        for (var i = 0; i < Level.Props.Length; i++)
        {
            var p = Level.Props[i];
            if (p.Kind == "enemy")
                _enemies.Add(new Enemy((byte) i, p, Level.Sectors[p.Sector]));
            else if (p.Kind is "pick" or "target" or "barrel")
                _items.Add(i);
        }
        if (level.Top != null)
            InitBoard(level.Top);
        _carry = carry;
        StartScenario(restoring);
        RefreshSight();
        if (Level.Scenario == null)
            Inherit();
    }

    internal static readonly string[] ScriptKeys =
    [
        "left", "right", "up", "down", "sl", "sr", "run", "act", "use", "gun1", "gun2", "gun3", "gun4", "gun5",
        "torch", "inventory", "consume", "rotate",
    ];

    public static bool Command(string key) => key is "pause" or "letters" || Array.IndexOf(ScriptKeys, key) >= 0;

    private bool Removed(int id) => (_removed[id / 8] & (1 << (id % 8))) != 0;
    private void Remove(int id) => _removed[id / 8] |= (byte) (1 << (id % 8));
    private int AmmoIndex => Hangar && _weapon == 3 && Level.Scenario?.Weapons.ContainsKey(3) != true ? 1 : _weapon;

    public GizmoArcadeFrame Snapshot()
    {
        if (_next != null)
            return _next.Snapshot();
        if (_frame != null)
            return _frame;
        var pawns = new GizmoArcadePawn[_enemies.Count];
        for (var i = 0; i < _enemies.Count; i++)
        {
            var t = _enemies[i];
            var pose = t.Health <= 0 ? 4 : t.Hit > 0 ? 3 : !t.Alert ? 0 : t.Attack > 0 ? 2 : 1;
            pawns[i] = new GizmoArcadePawn(t.Id, (short) t.Position.X, (short) t.Position.Y, (short) t.Sector.Floor, (byte) pose, t.Scale, t.ProtectedUntil > _time);
        }

        return _frame = new GizmoArcadeFrame(_map, _time, _position.X, _position.Y, _angle, _floor, _sector.Id,
            _health, _armor, _weapon, _ammo[AmmoIndex], _kills, _secrets.Count, Score, _doors,
            (short) (Level.Lift?.Floor ?? 0), (short) (Level.Trap?.Floor ?? 0),
            _state, _effect, _hint, (byte[]) _removed.Clone(), pawns, Revision: _revision, Letters: _letters, Stage: Level.Stage, Scenario: ScenarioView(), Ending: _ending,
            Top: TopView(), Riding: _dynamics.Riding, Strikes: _dynamics.Strikes.Count > 0 ? _dynamics.Strikes.ToArray() : null,
            Bursts: _bursts is { Count: > 0 } ? _bursts.ToArray() : null);
    }

    private bool Blocked(Edge e, Sector sector)
    {
        if (e.B is not { } b || (e.Flags & 1) != 0)
            return true;
        var floor = MathF.Max(e.A.Floor, b.Floor);
        return floor - sector.Floor > 24 || MathF.Min(e.A.Ceiling, b.Ceiling) - floor < (Hangar ? 54 : 44);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private bool Visible(Vector2 a, Vector2 b, Edge? ignore = null, bool shot = false)
    {
        var dir = b - a;
        var low = Vector2.Min(a, b);
        var high = Vector2.Max(a, b);
        foreach (var e in Level.Edges)
        {
            if (e.High.X < low.X || e.Low.X > high.X || e.High.Y < low.Y || e.Low.Y > high.Y ||
                e == ignore || e.B is { } back && (e.Flags & 1) == 0 &&
                MathF.Min(e.A.Ceiling, back.Ceiling) > MathF.Max(e.A.Floor, back.Floor) &&
                (shot || MathF.Min(e.A.Ceiling, back.Ceiling) - MathF.Max(e.A.Floor, back.Floor) > 36 &&
                    MathF.Abs(e.A.Floor - back.Floor) <= 32))
                continue;
            var det = Cross(dir, e.Delta);
            if (MathF.Abs(det) < 0.0001f)
                continue;
            var near = e.Start - a;
            var t = Cross(near, e.Delta) / det;
            if (t <= 0.001f || t >= 0.999f)
                continue;
            var u = Cross(near, dir) / det;
            if (u >= 0 && u <= 1)
                return false;
        }
        return true;
    }

    private void Move(ref Vector2 pos, ref Sector sector, Vector2 delta, bool player)
    {
        if (delta.LengthSquared() < 0.000001f)
            return;
        var p = pos + delta;
        const float radius = 12f;
        foreach (var e in Level.Nearby(p.Y))
        {
            if (p.X < e.Low.X - radius || p.X > e.High.X + radius ||
                p.Y < e.Low.Y - radius || p.Y > e.High.Y + radius || !Blocked(e, sector))
                continue;
            var d = Vector2.DistanceSquared(p, e.Nearest(p));
            if (d < radius * radius && (sector != Level.Lift || d < Vector2.DistanceSquared(pos, e.Nearest(pos))))
                return;
        }
        if (Level.Locate(p) is not { } to || to.Floor > sector.Floor + 24 || to.Ceiling - to.Floor < 44)
            return;
        if (player && Hangar && sector != to)
        {
            foreach (var e in Level.Nearby(p.Y))
            {
                if (e.Action is not (36 or 88) || e.A != sector && e.B != sector ||
                    Vector2.DistanceSquared(p, e.Nearest(p)) > 144)
                    continue;
                if (e.Action == 36)
                    _lower = true;
                else if (_lift == 0)
                    _lift = 155;
            }
            if (to.Special == 9 && _secrets.Add(to.Id))
            {
                Score += 100;
                Hint(4);
            }
        }
        pos = p;
        sector = to;
    }

    private void Mechanisms()
    {
        if (_lower && Level.Trap is { } trap)
            trap.Floor = MathF.Max(-40, trap.Floor - 10);
        if (_lift <= 0 || Level.Lift is not { } s)
            return;
        if (_lift > 16)
        {
            s.Floor = MathF.Max(-48, s.Floor - 10);
            if (s == _sector && _lift is > 27 and < 125)
                _lift = 27;
        }
        else
            s.Floor = MathF.Min(104, s.Floor + 10);
        _lift--;
    }

    private void Hint(byte text)
    {
        _hint = text;
        _notice = 16;
    }

    private void Use()
    {
        if (_time < _nextUse)
            return;
        _nextUse = _time + 3;
        if (Level.SideView && UseBody() || Interact())
            return;
        if (_sector == Level.Lift && _lift == 0)
        {
            _lift = 155;
            return;
        }
        var best = float.MaxValue;
        Edge? chosen = null;
        foreach (var e in _buttons)
        {
            if (e.Action == 1 && (e.B is not { Door: >= 0 } b || (_doors & (1u << b.Door)) != 0))
                continue;
            var p = e.Nearest(_position);
            var delta = p - _position;
            var range = delta.Length();
            var facing = Vector2.Dot(delta, _direction);
            if (range > 84 || facing < 0.05f * range || range >= best || !Visible(_position, p, e))
                continue;
            best = range;
            chosen = e;
        }

        if (chosen == null)
        {
            Hint(1);
            return;
        }
        if (chosen.Action == 11)
        {
            if (Level.Scenario?.CustomGoal == true)
            {
                Dispatch("exit");
                return;
            }
            Score += 500;
            _state = chosen.Hidden ? (byte) 3 : (byte) 1;
            return;
        }
        if (chosen.B is not { } door)
            return;
        if (Level.Scenario?.Walls.TryGetValue(door.Door, out var panel) == true)
        {
            Dispatch("interact." + panel);
            return;
        }
        if ((_locked & (1u << door.Door)) != 0 ||
            Level.Scenario != null && Level.Scenario.Keys.TryGetValue(door.Door, out var key) && !_bag.Contains(key))
        {
            Tell(Loc.GetString("gizmo-studio-locked"));
            return;
        }
        _doors |= 1u << door.Door;
        door.Ceiling = door.Top;
        _effect |= 8;
        if (!Hangar && door.Hidden && _secrets.Add(door.Id))
        {
            Score += 100;
            Hint(4);
        }
    }

    public void Advance(IReadOnlySet<string> keys)
    {
        if (_next != null)
        {
            _next.Advance(keys);
            return;
        }
        AdvanceStage(keys);
        if (_checkpointRequested && !Ended)
            CommitCheckpoint();
        if (Won && !_final && (_route ?? Level.Next) is { } next)
        {
            _next = new GizmoArcadeGame(next, _revision, Score, Export()) { _letters = _letters };
            _save = null;
            _next.CommitCheckpoint();
        }
    }

    private void AdvanceStage(IReadOnlySet<string> keys)
    {
        if (Ended)
            return;
        if (keys.Contains("letters"))
        {
            _letters = !_letters;
            _frame = null;
            if (keys.Count == 1 && !_started)
                return;
        }
        if (keys.Contains("pause"))
        {
            _state = _state == 4 ? (byte) 0 : (byte) 4;
            _frame = null;
            return;
        }
        if (_state == 4 || !_started && keys.Count == 0)
            return;
        _started = true;
        _frame = null;
        _time++;
        _effect = 0;
        if (--_notice <= 0)
            _hint = 0;
        if (_bursts != null)
        {
            for (var i = _bursts.Count - 1; i >= 0; i--)
            {
                if (_time - _bursts[i].Born >= 6)
                    _bursts.RemoveAt(i);
            }
        }
        if (_board != null)
        {
            BoardControls(keys);
            BeforeTick(keys);
            if (!Ended)
                TopTick();
            if (!Ended)
                WalkOrders();
            RefreshSight();
            return;
        }
        if (Level.Scenario != null)
            BeforeTick(keys);
        if (Ended)
            return;
        _cooldown--;
        if (Level.SideView)
        {
            PlatformTick(keys);
            return;
        }
        Mechanisms();
        int Axis(string key) => keys.Contains(key) ? 1 : 0;
        _angle = MathF.IEEERemainder(_angle + (Axis("left") - Axis("right")) * 0.20f, 2 * MathF.PI);
        _direction = new Vector2(MathF.Cos(_angle), MathF.Sin(_angle));
        var forward = Axis("up") - Axis("down");
        var strafe = Axis("sr") - Axis("sl");
        if (forward != 0 || strafe != 0)
        {
            var dir = _direction * forward + new Vector2(_direction.Y, -_direction.X) * strafe;
            var delta = Vector2.Normalize(dir) * ((Hangar ? 15.7f : 11.5f) * (keys.Contains("run") ? 1.5f : 1f) / 3);
            for (var i = 0; i < 3; i++)
            {
                Move(ref _position, ref _sector, new Vector2(delta.X, 0), true);
                Move(ref _position, ref _sector, new Vector2(0, delta.Y), true);
            }
        }
        _floor += (_sector.Floor - _floor) * 0.8f;
        var eye = Hangar ? 41 : 32;
        _floor = Math.Clamp(_floor, _sector.Floor - eye + 1, MathF.Max(_sector.Floor - eye + 1, _sector.Ceiling - eye - 1));
        if (Level.Scenario != null)
            AfterMove();
        if (keys.Contains("use") && !Ended)
            Use();
        if (Ended)
            return;
        if (Hangar && _sector.Special is 5 or 7 or 16 && _time % 10 == 0)
            Hurt(5);
        if (!Ended)
            Combat(keys);
    }
}
