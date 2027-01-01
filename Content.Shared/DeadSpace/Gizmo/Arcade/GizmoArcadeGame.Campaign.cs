// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeLevel
{
    internal GizmoArcadeLevel? Destination(string id)
    {
        for (var stage = Next; stage != null; stage = stage.Next)
            if (stage.StageId == id || (stage.Stage + 1).ToString() == id)
                return stage;
        return null;
    }

    private static void ValidateCampaign(GizmoArcadeLevel root)
    {
        var ids = new HashSet<string>();
        var globals = new HashSet<string>();
        var edges = 0;
        var objects = 0;
        for (var level = root; level != null; level = level.Next)
        {
            edges += level.Edges.Length;
            objects += level.Props.Length;
            if (edges > 8192 || objects > 1024)
                throw new GizmoScriptException(1, Loc.GetString("gizmo-map-error-budget"));
            if (level.StageId.Length != 0 && (!ids.Add(level.StageId) || char.IsDigit(level.StageId[0])))
                throw new GizmoScriptException(1, Loc.GetString("gizmo-map-error-symbol"));
            if (level.Scenario is not { } s)
                continue;
            globals.UnionWith(s.Globals);
            if (globals.Count > 24)
                throw new GizmoScriptException(1, Loc.GetString("gizmo-map-error-budget"));
            foreach (var (id, line) in s.Routes)
                if (level.Destination(id) == null)
                    throw new GizmoScriptException(line, Loc.GetString("gizmo-campaign-route"));
        }
    }
}

public sealed partial class GizmoArcadeGame
{
    private bool _checkpointRequested;
    private int _nextSave;
    private bool _final;
    private string _ending = "";
    private GizmoArcadeLevel? _route;
    private readonly Dictionary<string, string> _carriedKinds = new();
    private readonly Dictionary<string, GizmoValue> _globals = new();
    private readonly Transfer? _carry;
    private Checkpoint? _save;
    public Checkpoint? Save => _next == null ? _save : _next.Save;
    public GizmoArcadeGame Current => _next?.Current ?? this;

    private sealed record Transfer(int Health, int Armor, int Weapon, int[] Ammo, bool[] Owned,
        string[] Items, Dictionary<string, string> Kinds, Dictionary<string, GizmoValue> Globals, int Selected);

    private Transfer Export()
    {
        var globals = new Dictionary<string, GizmoValue>(_globals);
        if (Level.Scenario is { } scene)
            foreach (var id in scene.Globals)
                globals.TryAdd(id, GizmoValue.Zero);
        if (_vm != null)
            foreach (var id in globals.Keys.ToArray())
                if (_vm.Variables.TryGetValue(id, out var value) && value.Group == null && value.List == null && value.Object == null)
                    globals[id] = value;
        return new(_health, _armor, _weapon, (int[]) _ammo.Clone(), (bool[]) _owned.Clone(),
            _bag.ToArray(), new(_carriedKinds), globals, _selected);
    }

    private void Inherit()
    {
        if (_carry is not { } data)
            return;
        _health = data.Health;
        _armor = data.Armor;
        _weapon = data.Weapon;
        for (var i = 0; i < _owned.Length; i++)
        {
            if (!data.Owned[i])
                continue;
            _owned[i] = true;
            _ammo[i] = data.Ammo[i];
        }
        foreach (var id in data.Items)
        {
            _bag.Add(id);
            _carriedKinds[id] = data.Kinds[id];
            if (Level.Scenario != null && Level.Scenario.Objects.TryGetValue(id, out var slot) &&
                Level.Props[slot].Kind is "item" or "key" or "potion" or "shield")
                Remove(slot);
        }
        _selected = data.Selected;
        foreach (var (id, value) in data.Globals)
        {
            _globals[id] = value;
            if (_vm != null)
                _vm.Variables[id] = value;
        }
    }

    private void CommitCheckpoint()
    {
        _checkpointRequested = false;
        _nextSave = _time + 10;
        if (!Ended)
            _save = new Checkpoint(this);
    }

    public sealed class Checkpoint
    {
        public readonly byte Stage;
        public readonly string Title;
        private readonly Transfer _data;
        private readonly GizmoArcadeFrame _frame;
        private readonly Dictionary<string, GizmoValue> _vars = new();
        private readonly Dictionary<string, int> _timers;
        private readonly HashSet<int> _secrets;
        private readonly int _zones;
        private readonly int _lift;
        private readonly bool _lower;
        private readonly uint _locked;
        private readonly Enemy[] _actors;
        private readonly Vector2 _position;
        private readonly float _vertical;
        private readonly Dynamics _dynamics;
        private readonly Board? _top;
        private readonly int _cooldown;
        private readonly int _nextUse;
        private readonly int _immune;
        private readonly int _drop;
        private readonly int _grace;
        private readonly bool _standing;
        private readonly string _message;
        private readonly int _until;
        private readonly GizmoInterpreter.ArcadeState? _logic;

        internal Checkpoint(GizmoArcadeGame game)
        {
            Stage = game.Level.Stage;
            Title = game.Level.Title;
            _data = game.Export();
            _frame = game.Snapshot();
            _position = game._position;
            _vertical = game._vertical;
            _cooldown = game._cooldown;
            _nextUse = game._nextUse;
            _immune = game._immune;
            _drop = game._drop;
            _grace = game._grace;
            _standing = game._standing;
            _message = game._message;
            _until = game._until;
            _logic = game._vm?.SaveArcadeState();
            _timers = new(game._timers);
            _secrets = new(game._secrets);
            _zones = game._zones;
            _locked = game._locked;
            _lift = game._lift;
            _lower = game._lower;
            _actors = game._enemies.Select(e => e.Copy(game.Level.Props[e.Id])).ToArray();
            _dynamics = game._dynamics.Copy();
            _top = game._board?.Copy(game.Level.Top!);
            if (game._vm != null)
                foreach (var (key, value) in game._vm.Variables)
                    _vars[key] = CopyValue(value);
        }

        private static GizmoValue CopyValue(GizmoValue value)
        {
            if (value.List is { } list)
            {
                var copy = new GizmoArray(list.Rows, list.Cols, list.Rank);
                for (var i = 0; i < list.Cells.Length; i++)
                    copy.Cells[i] = Scalar(list.Cells[i]);
                return new GizmoValue(copy);
            }
            if (value.Group is { } group)
                return new GizmoValue(group.ToDictionary(p => p.Key, p => Scalar(p.Value)));
            return Scalar(value);
        }

        private static GizmoValue Scalar(GizmoValue v) =>
            v.Group == null && v.List == null && v.Object == null ? v : GizmoValue.Zero;

        public GizmoArcadeGame Resume(GizmoArcadeLevel root, int revision = 0)
        {
            var level = root.At(Stage) ?? throw new InvalidOperationException();
            var game = new GizmoArcadeGame(level, revision, _frame.Score, _data, true);
            level.Apply(_frame);
            game._position = _position;
            game._sector = level.Sectors[_frame.Sector];
            game._vertical = _vertical;
            game._cooldown = _cooldown;
            game._nextUse = _nextUse;
            game._immune = _immune;
            game._drop = _drop;
            game._grace = _grace;
            game._standing = _standing;
            game._message = _message;
            game._until = _until;
            if (_logic != null)
                game._vm?.RestoreArcadeState(_logic);
            game._floor = _frame.Z;
            game._angle = _frame.Angle;
            game._direction = new Vector2(MathF.Cos(game._angle), MathF.Sin(game._angle));
            game._time = _frame.Tick;
            game._nextSave = _frame.Tick + 10;
            game._lift = _lift;
            game._lower = _lower;
            game._locked = _locked;
            game._doors = _frame.Doors;
            game._zones = _zones;
            game._kills = _frame.Kills;
            game._letters = _frame.Letters;
            game._secrets.UnionWith(_secrets);
            _frame.Removed.CopyTo(game._removed, 0);
            game._enemies.Clear();
            foreach (var actor in _actors)
            {
                var copy = actor.Copy(level.Props[actor.Id]);
                copy.Sector = level.Sectors[actor.Sector.Id];
                game._enemies.Add(copy);
            }
            game._dynamics = _dynamics.Copy();
            game._board = _top?.Copy(level.Top!);
            if (game._board is { } board && board.Active.Any(i => board.Cells[i].Goal > 0))
                game._started = true;
            if (_frame.Scenario is { } scene)
            {
                game._light = scene.Light;
                game._torch = scene.Torch;
                game._lights = (byte[]) scene.Zones.Clone();
                game._lamps = scene.Lamps == null ? null : (byte[]) scene.Lamps.Clone();
            }
            foreach (var (key, time) in _timers)
                game._timers[key] = time;
            if (game._vm != null)
                foreach (var (key, value) in _vars)
                    game._vm.Variables[key] = CopyValue(value);
            game._save = this;
            return game;
        }
    }
}
