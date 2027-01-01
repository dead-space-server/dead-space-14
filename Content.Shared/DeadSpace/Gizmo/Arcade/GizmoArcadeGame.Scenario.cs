// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame : IGizmoHost
{
    private GizmoArcadeGame? _next;
    private GizmoInterpreter? _vm;
    private readonly List<string> _bag = new();
    private readonly Dictionary<string, int> _timers = new();
    private readonly Dictionary<int, string> _ids = new();
    private uint _heldKeys;
    private int _selected;

    internal bool Held(string key)
    {
        var index = Array.IndexOf(ScriptKeys, key);
        return index >= 0 && (_heldKeys & (1u << index)) != 0;
    }
    private int _budget;
    private int _zones;
    private int _interacted = -1;
    private int _lastInteraction;
    private uint _locked;
    private byte _light = 100;
    private byte[] _lights = [];
    private byte[]? _lamps;
    private bool _torch;
    private string _message = "";
    private int _until;
    private byte _sound;
    private byte _volume = 80;
    private string _lastEvent = "";
    private string _fault = "";
    private const int Budget = 1200;

    private void StartScenario(bool restoring)
    {
        if (Level.Scenario is not { } s)
            return;
        _budget = Budget;
        if (s.Lamps.Count > 0)
            _lamps = s.Lamps.Select(l => l.Power).ToArray();
        _lights = new byte[s.Zones.Count];
        Array.Fill(_lights, (byte) 100);
        foreach (var (id, index) in s.Objects)
            _ids.Add(index, id);
        foreach (var id in s.Hidden)
            Remove(id);
        foreach (var t in _enemies)
        {
            if (s.Bodies.TryGetValue(t.Id, out var body))
            {
                t.Role = body.Role;
                t.Scale = (ushort) body.Scale;
            }
            if (s.Enemies.TryGetValue(t.Id, out var e))
            {
                t.Health = e.Health;
                t.Rule = e;
            }
            if (_ids.TryGetValue(t.Id, out var name))
                t.Think = "think." + name;
        }
        foreach (var (slot, weapon) in s.Weapons)
        {
            _owned[slot] = true;
            _ammo[slot] = weapon.Ammo;
        }
        if (s.Script != null)
            _vm = new GizmoInterpreter(s.Script, this) { Capacity = Budget };
        Inherit();
        if (!restoring)
            Dispatch("", GizmoEventKind.Start);
    }

    private string? _clicked;
    public bool Click(byte stage, string id, string value)
    {
        if (_next != null)
            return _next.Click(stage, id, value);
        if (Level.Stage != stage || Ended || _state == 4 || _clicked != null || Level.Scenario?.Hud is not { } hud ||
            !hud.Input(_vm, id, value, Snapshot().Scenario!.Readings))
            return false;
        _clicked = id;
        _started = true;
        return true;
    }

    private void BeforeTick(IReadOnlySet<string> keys)
    {
        _budget = Budget;
        _sound = 0;
        if (_vm != null)
        {
            var previous = _heldKeys;
            _heldKeys = 0;
            foreach (var key in keys)
            {
                var index = Array.IndexOf(ScriptKeys, key);
                if (index >= 0)
                    _heldKeys |= 1u << index;
            }
            var pressed = _heldKeys & ~previous;
            while (pressed != 0)
            {
                var index = BitOperations.TrailingZeroCount(pressed);
                Dispatch(ScriptKeys[index], GizmoEventKind.Press);
                pressed &= pressed - 1;
            }
        }
        if (_clicked != null)
        {
            Dispatch(_clicked, GizmoEventKind.Click);
            _clicked = null;
        }
        if (keys.Contains("torch"))
            _torch = !_torch;
        if (_bag.Count > 0 && keys.Contains("inventory"))
            _selected = (_selected + 1) % _bag.Count;
        if (_bag.Count > 0 && keys.Contains("consume"))
        {
            var id = _bag[_selected];
            var kind = _carriedKinds.GetValueOrDefault(id, "item");
            if (kind == "potion")
                _health = Math.Min(200, _health + 25);
            else if (kind == "shield")
                _armor = Math.Min(200, _armor + 50);
            if (kind is "potion" or "shield")
                Take(id);
            Dispatch("use." + id);
        }
        if (_vm == null)
            return;
        if (_timers.Count != 0)
        {
            foreach (var name in _timers.Keys.ToArray())
            {
                if (_timers[name] > _time)
                    continue;
                _timers.Remove(name);
                Dispatch(name, GizmoEventKind.Timer);
            }
        }
        Dispatch("", GizmoEventKind.Tick);
    }

    private void AfterMove()
    {
        var scene = Level.Scenario!;
        for (var i = 0; i < scene.Zones.Count; i++)
        {
            var z = scene.Zones[i];
            var bit = 1 << i;
            var inside = z.Contains(_position);
            if (inside == ((_zones & bit) != 0))
                continue;
            _zones ^= bit;
            Dispatch((inside ? "enter." : "leave.") + z.Id);
        }

        foreach (var (id, index) in scene.Objects)
        {
            var prop = Level.Props[index];
            if (prop.Kind is not ("key" or "potion" or "shield" or "item") || Removed(index) || _bag.Count == 8 ||
                Vector2.DistanceSquared(prop.Point, _position) >= 1521 || !Visible(_position, prop.Point))
                continue;
            Give(id);
            _effect |= 4;
            Dispatch("pickup." + id);
        }
    }

    private bool Interact()
    {
        if (Level.Scenario is not { } s)
            return false;
        var best = 84f;
        var hit = -1;
        foreach (var index in s.Objects.Values)
        {
            var p = Level.Props[index];
            if (Removed(index) || p.Kind is not ("button" or "npc") &&
                (p.Kind != "decor" || !Listens("interact", index)))
                continue;
            var diff = p.Point - _position;
            var length = diff.Length();
            if (length >= best || (length > 30 && Vector2.Dot(diff, _direction) < length * 0.6f) ||
                !Visible(_position, p.Point))
                continue;
            best = length;
            hit = index;
        }
        if (hit < 0)
            return false;
        _interacted = hit;
        _lastInteraction = _time;
        ObjectEvent("interact", hit);
        return true;
    }

    private void ObjectEvent(string name, int index)
    {
        if (_ids.TryGetValue(index, out var id))
            Dispatch(name + "." + id);
    }

    private void Give(string id)
    {
        if (_bag.Count >= 8 || _bag.Contains(id))
            return;
        var index = Level.Scenario!.Objects[id];
        if (Level.Props[index].Kind is not ("key" or "potion" or "shield" or "item"))
            return;
        _bag.Add(id);
        _carriedKinds[id] = Level.Props[index].Kind;
        Remove(index);
    }

    private void Take(string id)
    {
        _bag.Remove(id);
        _carriedKinds.Remove(id);
        _selected = Math.Min(_selected, Math.Max(0, _bag.Count - 1));
    }

    private void Dispatch(string name, GizmoEventKind kind = GizmoEventKind.Event)
    {
        if (_vm == null || _fault.Length > 0 || Ended || !_vm.Has(kind, name))
            return;
        _lastEvent = name.Length == 0 ? kind.ToString() : name;
        BoardVariables();
        var vars = _vm.Variables;
        vars["health"] = new GizmoValue(_health);
        vars["armor"] = new GizmoValue(_armor);
        vars["ammo"] = new GizmoValue(_ammo[AmmoIndex]);
        vars["kills"] = new GizmoValue(_kills);
        vars["points"] = new GizmoValue(Score);
        vars["ticks"] = new GizmoValue(_time);
        vars["cellx"] = new GizmoValue((int) (_position.X / 64) + 1);
        vars["celly"] = new GizmoValue((int) (-_position.Y / 64) + 1);
        vars["bag"] = new GizmoValue(string.Join(",", _bag));
        vars["selected"] = new GizmoValue(_bag.Count == 0 ? "" : _bag[_selected]);
        var failure = _vm.Fire(kind, name, Math.Max(0, _budget));
        _budget = Budget - _vm.Spent;
        if (failure == null)
            return;
        _fault = failure.ToString();
        Tell(_fault);
        _state = 2;
    }

    private static string Clean(string text, int limit)
    {
        if (text.Length > limit)
            text = text[..limit];
        if (text.Contains("  ", StringComparison.Ordinal))
            text = string.Join(" ", text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return GizmoLayout.PlainText(text) ? text : "";
    }

    private void Tell(string text)
    {
        _message = Clean(text, 80);
        _until = _time + 45;
    }

    internal void Action(string verb, string id, GizmoValue value)
    {
        var s = Level.Scenario!;
        var amount = (int) Math.Clamp(value.AsNumber(), 0, 100000);
        switch (verb)
        {
            case "jump" or "shield" or "scale" or "summon" or "destroy":
                BodyCommand(s.Objects[id], verb, amount);
                break;
            case "behave" or "speed" or "power" or "reach" or "delay":
                ConfigureEnemy(s.Objects[id], verb, value);
                break;
            case "travel":
                _route = Level.Destination(id);
                _state = 1;
                break;
            case "ending":
                _ending = Clean(value.ToString(), 80);
                _final = true;
                _state = 1;
                break;
            case "checkpoint":
                if (_time >= _nextSave)
                    _checkpointRequested = true;
                break;
            case "sound":
                _sound = GizmoAudioCatalog.Find(id);
                _volume = (byte) Math.Min(100, amount);
                break;
            case "message": Tell(value.ToString()); break;
            case "score": Score = Math.Clamp(Score + (int) Math.Clamp(value.AsNumber(), -10000, 10000), 0, 999999); break;
            case "win": _state = 1; break;
            case "lose": _state = 2; break;
            case "damage": Hurt(amount); break;
            case "heal": _health = Math.Min(200, _health + amount); break;
            case "ammo": _ammo[AmmoIndex] = Math.Min(999, _ammo[AmmoIndex] + amount); break;
            case "armor": _armor = Math.Min(200, _armor + amount); break;
            case "give": Give(id); break;
            case "take": Take(id); break;
            case "spawn":
                var i = s.Objects[id];
                if (!_bag.Contains(id))
                    _removed[i / 8] &= (byte) ~(1 << (i % 8));
                break;
            case "hide": Remove(s.Objects[id]); break;
            case "light":
                var level = (byte) Math.Min(100, amount);
                var lamp = s.Lamps.FindIndex(l => l.Id == id);
                if (lamp >= 0)
                    _lamps![lamp] = level;
                else if (id == "all")
                    _light = level;
                else
                    _lights[s.Zones.FindIndex(z => z.Id == id)] = level;
                break;
            case "lock" or "unlock" or "open" or "close":
                var door = s.Doors[id];
                var bit = 1u << door;
                if (verb is "lock" or "close")
                {
                    if (verb == "lock")
                        _locked |= bit;
                    if (_sector.Door != door && !_enemies.Any(t => !Removed(t.Id) && t.Health > 0 && t.Sector.Door == door) &&
                        !_buttons.Any(e => e.B?.Door == door && Vector2.DistanceSquared(_position, e.Nearest(_position)) < (Level.SideView ? 1024 : 144)))
                        _doors &= ~bit;
                }
                else
                {
                    _locked &= ~bit;
                    if (verb == "open")
                        _doors |= bit;
                }
                foreach (var sec in Level.Sectors)
                {
                    if (sec.Door == door)
                        sec.Ceiling = (_doors & bit) == 0 ? sec.Floor : sec.Top;
                }
                break;
        }
    }

    private GizmoScenarioView? ScenarioView()
    {
        if (Level.Scenario is not { } s)
            return null;
        var data = s.Hud?.Values(_vm, Score, name => name switch
        {
            "health" => _health.ToString(), "armor" => _armor.ToString(), "ammo" => _ammo[AmmoIndex].ToString(),
            "kills" => _kills.ToString(), "ticks" => _time.ToString(), "level" => (Level.Stage + 1).ToString(),
            "secrets" => _secrets.Count.ToString(), "gun" => (_weapon + 1).ToString(),
            "cash" when _board != null => _board.Funds.ToString(),
            "buildings" when _board != null => _board.Count.ToString(),
            "delivered" when _board != null => _board.Delivered.ToString(),
            "tool" when _board != null => Level.Top!.Parts[_board.Tool - 1].Name,
            "squadsize" when _board != null => _board.Selected.ToString(),
            "price" when _board != null => Level.Top!.Parts[_board.Tool - 1].Cost.ToString(),
            "rotation" when _board != null => _board.Direction.ToString(),
            "message" => _time < _until ? _message : "",
            "selected" => _bag.Count > 0 ? _bag[_selected] : "",
            _ => null,
        }) ?? [];
        var bag = _bag.Count == 0 ? "" : $"{_selected + 1}/{_bag.Count} {_bag[_selected]}";
        return new GizmoScenarioView(_time < _until ? _message : "", bag, _sound, _light, (byte[]) _lights.Clone(),
            data, _time, _torch, _time - _lastInteraction < 8 ? _interacted : -1, _lamps == null ? null : (byte[]) _lamps.Clone(), _volume);
    }

    public bool TestAt(int x, int y)
    {
        if (Level.Cells.Length != 0 &&
            (x < 1 || y < 1 || y > Level.Cells.Length || x > Level.Cells[0].Length))
            return false;
        var p = Level.Cells.Length == 0 ? new Vector2(x, y) : new Vector2(x * 64 - 32, 32 - y * 64);
        if (Level.Locate(p) is not { Door: < 0 } sec || sec.Ceiling - sec.Floor < 54 ||
            Level.Nearby(p.Y).Any(edge => Blocked(edge, sec) && Vector2.DistanceSquared(p, edge.Nearest(p)) < 144))
            return false;
        _position = p;
        _sector = sec;
        _floor = sec.Floor;
        _frame = null;
        return true;
    }

    public string Inspect()
    {
        if (_next != null)
            return _next.Inspect();
        var summary = $"L{Level.Stage + 1}  t={_time}  hp={_health}  {_lastEvent}\n{_fault}";
        if (_vm != null)
            summary += string.Join("\n", _vm.Variables.Take(20).Select(v => v.Key + "=" + Clean(v.Value.ToString(), 20)));
        if (Level.Scenario is { } s)
        {
            foreach (var (id, i) in s.Objects.Take(12))
            {
                var enemy = _enemies.Find(t => t.Id == i);
                summary += "\n" + id + " " + (Removed(i) ? "-" : enemy != null ? enemy.Health.ToString() : Level.Props[i].Kind);
            }
            summary += "\n" + string.Join(", ", _bag);
        }
        return summary;
    }

    double IGizmoHost.Time => _time * 0.1;
    double IGizmoHost.Random(double min, double max) => min + (max - min) * System.Random.Shared.NextDouble();
    void IGizmoHost.SetTimer(string name, double seconds)
    {
        if (_timers.Count < 8 || _timers.ContainsKey(name))
            _timers[name] = _time + (int) Math.Clamp(seconds * 10, 1, 36000);
    }

    double IGizmoHost.ReadInput(string part) => 0;
    GizmoValue IGizmoHost.Read(string part, string field) => GizmoValue.Zero;
    void IGizmoHost.Beep(string part) => _sound = 6;
    void IGizmoHost.Output(string part, GizmoValue value) { }
    void IGizmoHost.Say(string part, string text) { }
    void IGizmoHost.Show(string part, string text) { }
    void IGizmoHost.Drive(string part, GizmoDriveMode mode) { }
    void IGizmoHost.Send(string part, string text) { }
    void IGizmoHost.Tune(string part, double frequency) { }
    void IGizmoHost.Pulse(string part) { }
    void IGizmoHost.Play(string part, string sound) { }
    void IGizmoHost.Point(string part) { }
    void IGizmoHost.Pull(string part, bool start) { }
    void IGizmoHost.Door(string mode) { }
    void IGizmoHost.Dispense() { }
    void IGizmoHost.Fire() { }
    void IGizmoHost.Target(string mode) { }
    void IGizmoHost.Throw(string part) { }
}
