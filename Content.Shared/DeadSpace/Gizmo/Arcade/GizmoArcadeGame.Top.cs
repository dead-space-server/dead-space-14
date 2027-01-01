// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private sealed class Board(GizmoTopPlan plan)
    {
        public readonly GizmoTopPlan.Cell[] Cells = (GizmoTopPlan.Cell[]) plan.Cells.Clone();
        public readonly HashSet<int> Active = new();
        public readonly int[] Order = new int[GizmoTopPlan.Limit];
        public readonly byte[]? Sight = plan.Fog > 0 ? new byte[plan.Cells.Length] : null;
        public Navigation? Navigation;
        public int LastGoal = -1;
        public int Selected;
        public int Target;
        public bool VisionDirty = true;
        public int Count;
        public int Cursor;
        public int X = plan.StartX;
        public int Y = plan.StartY;
        public int Zoom = plan.Zoom;
        public int Funds = plan.Funds;
        public byte Tool = 1;
        public byte Direction;
        public int Delivered;
        public int Sale;
        public bool Dirty = true;

        public Board Copy(GizmoTopPlan source)
        {
            var copy = new Board(source)
            {
                LastGoal = LastGoal, Selected = Selected, Target = Target,
                Count = Count, Cursor = Cursor, X = X, Y = Y, Zoom = Zoom, Funds = Funds,
                Tool = Tool, Direction = Direction, Delivered = Delivered, Sale = Sale,
            };
            Cells.CopyTo(copy.Cells, 0);
            Sight?.CopyTo(copy.Sight!, 0);
            copy.Active.UnionWith(Active);
            return copy;
        }
    }

    private Board? _board;
    private (int X, int Y, bool Remove)? _tap;
    private int _zoomBy;
    private uint _topKeys;
    private static readonly int[] StepX = [1, 0, -1, 0];
    private static readonly int[] StepY = [0, 1, 0, -1];

    private void InitBoard(GizmoTopPlan plan)
    {
        _board = new Board(plan);
        for (var i = 0; i < _board.Cells.Length; i++)
        {
            var c = _board.Cells[i];
            if (c.Kind == 0)
                continue;
            _board.Count++;
            if (plan.Parts[c.Kind - 1].Role != "decor")
                _board.Active.Add(i);
        }
        RefreshSight();
    }

    private GizmoTopView? TopView() => _board is { } b && Level.Top is { } p
        ? GizmoTopPlan.View(b.Cells, p.Width, p.Height, b.X, b.Y, b.Zoom, b.Funds, b.Tool, b.Direction, b.Count,
            b.Sight, b.Selected, b.Target == 0 ? 0 : p.X(b.Target - 1), b.Target == 0 ? 0 : p.Y(b.Target - 1))
        : null;

    public bool BoardInput(byte stage, string action, string value)
    {
        if (_next != null)
            return _next.BoardInput(stage, action, value);
        if (Level.Stage != stage || Ended || _state == 4 || _board == null || Level.Top is not { } p || value.Length > 11)
            return false;
        if (action is "box" or "plus" or "go")
        {
            if (!ReadSquadInput(action, value, p))
                return false;
        }
        else if (action is "in" or "out" && value.Length == 0)
            _zoomBy = action == "in" ? 1 : -1;
        else
        {
            var comma = value.IndexOf(',');
            if (_squadInput.HasValue || p.Squad && !p.Construction || _tap.HasValue || action is not ("add" or "del") || comma is < 1 or > 2 ||
                !int.TryParse(value[..comma], out var x) || !int.TryParse(value[(comma + 1)..], out var y) ||
                p.At(x, y) < 0 || !Snapshot().Top!.Contains(x, y) ||
                _board.Sight != null && _board.Sight[p.At(x, y)] < 7)
                return false;
            _tap = (x, y, action == "del");
        }
        _started = true;
        return true;
    }

    private void BoardControls(IReadOnlySet<string> keys)
    {
        var b = _board!;
        var plan = Level.Top!;
        var speed = keys.Contains("run") ? 3 : 1;
        var dx = (keys.Contains("right") || keys.Contains("sr") ? 1 : 0) - (keys.Contains("left") || keys.Contains("sl") ? 1 : 0);
        var dy = (keys.Contains("down") ? 1 : 0) - (keys.Contains("up") ? 1 : 0);
        b.X = Math.Clamp(b.X + dx * speed, 1, plan.Width);
        b.Y = Math.Clamp(b.Y + dy * speed, 1, plan.Height);
        uint held = 0;
        foreach (var key in keys)
        {
            var index = Array.IndexOf(ScriptKeys, key);
            if (index >= 0)
                held |= 1u << index;
        }
        var pressed = held & ~_topKeys;
        _topKeys = held;
        while (pressed != 0)
        {
            var key = ScriptKeys[BitOperations.TrailingZeroCount(pressed)];
            pressed &= pressed - 1;
            if (key == "rotate")
                b.Direction = (byte) ((b.Direction + 1) % 4);
            if (key is "use" or "inventory")
                b.Tool = (byte) ((b.Tool - 1 + (key == "use" ? 1 : plan.Parts.Count - 1)) % plan.Parts.Count + 1);
            if (key.StartsWith("gun", StringComparison.Ordinal) && key[3] - '0' <= plan.Parts.Count)
                b.Tool = (byte) (key[3] - '0');
        }
        b.Zoom = Math.Clamp(b.Zoom + _zoomBy, 0, 2);
        _zoomBy = 0;
        var size = b.Zoom == 0 ? 16 : b.Zoom == 1 ? 20 : 32;
        var cols = 320 / size;
        var rows = 180 / size;
        if (plan.Width >= cols)
            b.X = Math.Clamp(b.X, 1 + cols / 2, plan.Width - cols + 1 + cols / 2);
        if (plan.Height >= rows)
            b.Y = Math.Clamp(b.Y, 1 + rows / 2, plan.Height - rows + 1 + rows / 2);
        _position = new Vector2(b.X * 64 - 32, 32 - b.Y * 64);
    }

    private void BoardVariables()
    {
        if (_board is not { } b || _vm == null)
            return;
        var v = _vm.Variables;
        v["squadsize"] = new GizmoValue(b.Selected);
        v["cash"] = new GizmoValue(b.Funds);
        v["delivered"] = new GizmoValue(b.Delivered);
        v["buildings"] = new GizmoValue(b.Count);
        v["tool"] = new GizmoValue(Level.Top!.Parts[b.Tool - 1].Name);
        v["rotation"] = new GizmoValue(b.Direction);
    }

    private void BoardEvent(string name, int at, GizmoTopPlan.Cell c)
    {
        if (_vm == null || !_vm.Has(GizmoEventKind.Event, name))
            return;
        var plan = Level.Top!;
        var vars = _vm.Variables;
        vars["selfx"] = new GizmoValue(plan.X(at));
        vars["selfy"] = new GizmoValue(plan.Y(at));
        vars["selfdir"] = new GizmoValue(c.Turn);
        vars["selfvalue"] = new GizmoValue(c.Value);
        vars["load"] = new GizmoValue(c.Cargo);
        vars["kind"] = new GizmoValue(c.Kind > 0 ? plan.Parts[c.Kind - 1].Name : "");
        Dispatch(name);
    }

    private void EditBoard(int at, byte kind, byte direction, bool notify)
    {
        var b = _board!;
        var p = Level.Top!;
        ref var c = ref b.Cells[at];
        if (kind == 0)
        {
            if (c.Kind == 0)
                return;
            var old = c;
            var part = p.Parts[c.Kind - 1];
            b.Funds = Math.Min(999999, b.Funds + part.Cost);
            c = new GizmoTopPlan.Cell { Floor = c.Floor, Cargo = c.Cargo, Arrived = c.Arrived };
            b.Count--;
            if (old.Selected && --b.Selected == 0)
                b.Target = 0;
            b.VisionDirty |= part.Scout;
            b.Dirty |= b.Active.Remove(at);
            if (notify)
                BoardEvent("sold", at, old);
            return;
        }
        if (c.Kind == kind)
        {
            c.Turn = direction;
            return;
        }
        var item = p.Parts[kind - 1];
        if (c.Kind != 0 || !p.Allowed(c.Floor, kind) || b.Count >= GizmoTopPlan.Limit || b.Funds < item.Cost)
        {
            if (notify)
                Tell(Loc.GetString(b.Funds < item.Cost ? "gizmo-top-poor" : "gizmo-top-blocked"));
            return;
        }
        b.Funds -= item.Cost;
        b.Count++;
        b.VisionDirty |= item.Scout;
        c.Kind = kind;
        c.Turn = direction;
        c.Version = _time;
        if (item.Role != "decor")
            b.Dirty |= b.Active.Add(at);
        if (notify)
            BoardEvent("built", at, c);
    }

    private int Neighbor(int at, int direction)
    {
        var p = Level.Top!;
        return p.At(p.X(at) + StepX[direction], p.Y(at) + StepY[direction]);
    }

    private bool SendCargo(int at, int dir, byte cargo)
    {
        var b = _board!;
        var next = Neighbor(at, dir);
        if (next < 0)
            return false;
        ref var target = ref b.Cells[next];
        if (target.Kind == 0 || target.Cargo != 0)
            return false;
        var part = Level.Top!.Parts[target.Kind - 1];
        if (part.Role is "source" or "miner" or "decor" || part.Input > 0 && part.Input != cargo)
            return false;
        target.Cargo = cargo;
        target.Arrived = _time;
        target.Wait = part.Period - 1;
        return true;
    }

    private void TopTick()
    {
        var b = _board!;
        var plan = Level.Top!;
        if (_squadInput is { } input)
        {
            ApplySquadInput(b, plan, input);
            if (Ended)
                return;
        }
        if (_tap is { } command)
        {
            _tap = null;
            var at = plan.At(command.X, command.Y);
            var evt = command.Remove ? "untap" : "tap";
            if (_vm?.Has(GizmoEventKind.Event, evt) == true)
                BoardEvent(evt, at, b.Cells[at]);
            else
                EditBoard(at, command.Remove ? (byte) 0 : b.Tool, b.Direction, true);
            if (Ended)
                return;
        }

        if (b.Dirty)
        {
            b.Active.CopyTo(b.Order);
            Array.Sort(b.Order, 0, b.Active.Count);
            b.Dirty = false;
        }
        var count = b.Active.Count;
        if (count == 0)
            return;
        var start = b.Cursor % count;
        var callbacks = 0;
        var next = -1;
        var sold = 0;
        for (var n = 0; n < count && !Ended; n++)
        {
            var slot = (start + n) % count;
            var at = b.Order[slot];
            ref var c = ref b.Cells[at];
            if (c.Kind == 0 || c.Arrived == _time || c.Version == _time)
                continue;
            if (c.Wait > 0)
            {
                c.Wait--;
                continue;
            }
            var part = plan.Parts[c.Kind - 1];
            if (_vm?.Has(GizmoEventKind.Event, part.Event) == true)
            {
                if (callbacks >= 8 || _budget < 100)
                {
                    if (next < 0)
                        next = slot;
                    continue;
                }
                callbacks++;
                c.Wait = part.Period - 1;
                BoardEvent(part.Event, at, c);
                continue;
            }
            switch (part.Role)
            {
                case "miner" or "source":
                    if (SendCargo(at, c.Turn, (byte) part.Output))
                        c.Wait = part.Period - 1;
                    break;
                case "belt" or "processor" or "split" when c.Cargo > 0:
                    if (part.Input != 0 && c.Cargo != part.Input)
                        break;
                    var output = part.Role == "processor" ? (byte) part.Output : c.Cargo;
                    if (part.Role == "split")
                    {
                        var side = c.Value % 2 == 0 ? 1 : 3;
                        if (!SendCargo(at, (c.Turn + side) % 4, output) && !SendCargo(at, (c.Turn + 4 - side) % 4, output))
                            break;
                        c.Value ^= 1;
                    }
                    else if (!SendCargo(at, c.Turn, output))
                        break;
                    c.Cargo = 0;
                    break;
                case "depot" when c.Cargo > 0 && (part.Input == 0 || c.Cargo == part.Input):
                    b.Sale = c.Cargo;
                    sold++;
                    c.Cargo = 0;
                    break;
            }
        }
        b.Cursor = next >= 0 ? next : 0;
        if (sold == 0 || Ended)
            return;
        b.Delivered = Math.Min(999999, b.Delivered + sold);
        b.Funds = Math.Min(999999, b.Funds + sold);
        if (_vm != null)
        {
            _vm.Variables["batch"] = new GizmoValue(sold);
            _vm.Variables["product"] = new GizmoValue(b.Sale);
            Dispatch("delivery");
        }
    }

    internal GizmoValue BoardRead(string name, double x, double y)
    {
        var p = Level.Top;
        var at = p?.At((int) x, (int) y) ?? -1;
        if (p == null || _board == null || at < 0)
            return new GizmoValue(-1);
        var c = _board.Cells[at];
        return name switch
        {
            "visibleat" => new GizmoValue(_board.Sight == null || _board.Sight[at] >= 7 ? 1 : 0),
            "seenat" => new GizmoValue(_board.Sight == null || _board.Sight[at] != 0 ? 1 : 0),
            "selectedat" => new GizmoValue(c.Selected ? 1 : 0),
            "pathstate" => new GizmoValue(c.Blocked ? -1 : c.Goal > 0 ? 1 : c.Goal < 0 ? 2 : 0),
            "partat" => new GizmoValue(c.Kind == 0 ? "" : p.Parts[c.Kind - 1].Name),
            "floorat" => new GizmoValue(c.Floor),
            "cargoat" => new GizmoValue(c.Cargo),
            "turnat" => new GizmoValue(c.Turn),
            _ => new GizmoValue(c.Value),
        };
    }

    internal void BoardAction(string verb, string id, double x, double y, double value, double last)
    {
        if (Level.Top is not { } p || _board is not { } b)
            return;
        if (verb == "funds")
        {
            b.Funds = Math.Clamp(b.Funds + (int) Math.Clamp(x, -999999, 999999), 0, 999999);
            return;
        }
        if (verb == "choose")
        {
            b.Tool = p.Names[id];
            return;
        }
        var at = p.At((int) x, (int) y);
        if (at < 0)
            return;
        var dir = (byte) Math.Clamp(value, 0, 3);
        ref var cell = ref b.Cells[at];
        switch (verb)
        {
            case "pathto":
                var goal = p.At((int) value, (int) last);
                if (goal >= 0 && cell.Kind != 0 && p.Parts[cell.Kind - 1].Role == "actor")
                    SetDestination(ref cell, goal, at);
                break;
            case "halt":
                cell.Goal = 0;
                cell.Blocked = false;
                break;
            case "construct": EditBoard(at, p.Names[id], dir, false); break;
            case "demolish": EditBoard(at, 0, 0, false); break;
            case "turn": cell.Turn = dir; break;
            case "setvalue": cell.Value = (int) Math.Clamp(value, -999999, 999999); break;
            case "putcargo":
                cell.Cargo = (byte) Math.Clamp(value, 0, p.Goods.Count);
                cell.Arrived = _time;
                break;
            case "sendcargo":
                if (cell.Cargo > 0 && SendCargo(at, dir, cell.Cargo))
                    cell.Cargo = 0;
                break;
            case "terrain":
                var floor = (byte) Math.Clamp(value, 0, GizmoTopPlan.Terrain.Length - 1);
                if (cell.Kind == 0 || p.Allowed(floor, cell.Kind))
                {
                    cell.Floor = floor;
                    b.VisionDirty = true;
                }
                break;
            case "focus":
                b.X = (int) x;
                b.Y = (int) y;
                break;
            case "moveunit":
                var dest = Neighbor(at, dir);
                if (cell.Kind == 0 || dest < 0 || b.Cells[dest].Kind != 0 || b.Cells[dest].Cargo != 0 ||
                    !p.Allowed(b.Cells[dest].Floor, cell.Kind))
                    break;
                cell.Goal = 0;
                cell.Blocked = false;
                MoveBoardCell(b, at, dest, dir);
                break;
        }
    }
}
