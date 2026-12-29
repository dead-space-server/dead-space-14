// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeGame
{
    private sealed class Navigation(int size)
    {
        public readonly int[] Frontier = new int[size];
        public readonly int[] Distance = new int[size];
        public readonly int[] Goals = new int[GizmoTopPlan.Limit];
        public readonly bool[] Pending = new bool[size];
    }

    private readonly record struct SquadInput(int Left, int Top, int Right, int Bottom, string Action);
    private SquadInput? _squadInput;

    private void RefreshSight()
    {
        if (_board is not { Sight: { } sight, VisionDirty: true } b || Level.Top is not { } p)
            return;
        b.VisionDirty = false;
        for (var i = 0; i < sight.Length; i++)
            if (sight[i] >= 7)
                sight[i] -= 6;
        var radius = p.Fog;
        for (var i = 0; i < b.Cells.Length; i++)
        {
            var id = b.Cells[i].Kind;
            if (id == 0 || !p.Parts[id - 1].Scout)
                continue;
            var cx = p.X(i);
            var cy = p.Y(i);
            for (var y = Math.Max(1, cy - radius); y <= Math.Min(p.Height, cy + radius); y++)
            for (var x = Math.Max(1, cx - radius); x <= Math.Min(p.Width, cx + radius); x++)
            {
                var at = p.At(x, y);
                var dx = x - cx;
                var dy = y - cy;
                if (sight[at] >= 7 || dx * dx + dy * dy > radius * radius)
                    continue;
                var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
                var blocked = false;
                for (var j = 1; j < steps; j++)
                {
                    var sx = cx + (dx * j + Math.Sign(dx) * (steps / 2)) / steps;
                    var sy = cy + (dy * j + Math.Sign(dy) * (steps / 2)) / steps;
                    if (b.Cells[p.At(sx, sy)].Floor != 3)
                        continue;
                    blocked = true;
                    break;
                }
                if (!blocked)
                    sight[at] = (byte) (7 + b.Cells[at].Floor);
            }
        }
    }

    private bool ReadSquadInput(string action, string value, GizmoTopPlan p)
    {
        if (!p.Squad || _squadInput.HasValue || _tap.HasValue)
            return false;
        var fields = value.Split(',');
        if (fields.Length != (action == "go" ? 2 : 4))
            return false;
        var view = Snapshot().Top!;
        var x = 0;
        var y = 0;
        for (var i = 0; i < fields.Length; i += 2)
        {
            if (fields[i].Length is < 1 or > 2 || fields[i + 1].Length is < 1 or > 2 ||
                !int.TryParse(fields[i], out var ax) || !int.TryParse(fields[i + 1], out var ay) ||
                p.At(ax, ay) < 0 || !view.Contains(ax, ay))
                return false;
            if (i == 0)
            {
                x = ax;
                y = ay;
                if (action == "go")
                    _squadInput = new(x, y, x, y, action);
            }
            else
                _squadInput = new(Math.Min(x, ax), Math.Min(y, ay), Math.Max(x, ax), Math.Max(y, ay), action);
        }
        return true;
    }

    private void ApplySquadInput(Board b, GizmoTopPlan p, SquadInput input)
    {
        _squadInput = null;
        if (input.Action == "go")
        {
            OrderGroup(b, p, p.At(input.Left, input.Top));
            return;
        }
        b.Selected = 0;
        b.Target = 0;
        foreach (var at in b.Active)
        {
            ref var c = ref b.Cells[at];
            if (!p.Parts[c.Kind - 1].Controllable)
                continue;
            var x = p.X(at);
            var y = p.Y(at);
            var inside = x >= input.Left && x <= input.Right && y >= input.Top && y <= input.Bottom;
            c.Selected = inside || input.Action == "plus" && c.Selected;
            if (c.Selected)
                b.Selected++;
        }
        Dispatch("select");
    }

    private void OrderGroup(Board b, GizmoTopPlan p, int goal)
    {
        if (b.Selected == 0)
            return;
        b.Target = goal + 1;
        foreach (var at in b.Active)
        {
            ref var c = ref b.Cells[at];
            if (c.Selected)
                SetDestination(ref c, goal, at);
        }
        if (_vm != null)
        {
            _vm.Variables["orderx"] = new Script.GizmoValue(p.X(goal));
            _vm.Variables["ordery"] = new Script.GizmoValue(p.Y(goal));
            Dispatch("order");
        }
    }

    private static void SetDestination(ref GizmoTopPlan.Cell c, int goal, int at)
    {
        c.Goal = goal == at ? -goal - 1 : goal + 1;
        c.Blocked = false;
    }

    private void WalkOrders()
    {
        var b = _board!;
        var p = Level.Top!;
        var count = 0;
        var nav = b.Navigation;
        foreach (var at in b.Active)
        {
            var c = b.Cells[at];
            if (c.Goal <= 0 || c.MoveAt > _time || c.Version == _time)
                continue;
            nav ??= b.Navigation = new Navigation(b.Cells.Length);
            if (nav.Pending[c.Goal - 1])
                continue;
            nav.Pending[c.Goal - 1] = true;
            nav.Goals[count++] = c.Goal - 1;
        }
        if (nav == null || count == 0)
        {
            ClearFinishedTarget(b);
            return;
        }
        Array.Sort(nav.Goals, 0, count);
        var start = 0;
        while (start < count && nav.Goals[start] <= b.LastGoal)
            start++;
        for (var i = 0; i < count; i++)
        {
            var goal = nav.Goals[(start + i) % count];
            nav.Pending[goal] = false;
            if (i >= 3)
                continue;
            b.LastGoal = goal;
            RouteGroup(b, p, nav, goal);
        }
        ClearFinishedTarget(b);
    }

    private static void ClearFinishedTarget(Board b)
    {
        if (b.Target != 0)
        {
            foreach (var at in b.Active)
                if (b.Cells[at].Selected && b.Cells[at].Goal > 0)
                    return;
            b.Target = 0;
        }
    }

    private void RouteGroup(Board b, GizmoTopPlan p, Navigation nav, int goal)
    {
        var id = goal + 1;
        var cost = nav.Distance;
        var queue = nav.Frontier;
        var size = 0;
        Array.Fill(cost, -1);
        if (b.Cells[goal].Floor is not (2 or 3))
        {
            queue[size++] = goal;
            cost[goal] = 0;
        }
        for (var i = 0; i < size; i++)
        {
            for (var dir = 0; dir < 4; dir++)
            {
                var n = Neighbor(queue[i], dir);
                if (n < 0 || cost[n] >= 0 || b.Cells[n].Goal != -id)
                    continue;
                queue[size++] = n;
                cost[n] = 0;
            }
        }
        for (var i = 0; i < size; i++)
        {
            var at = queue[i];
            for (var dir = 0; dir < 4; dir++)
            {
                var n = Neighbor(at, dir);
                if (n < 0 || cost[n] >= 0)
                    continue;
                var c = b.Cells[n];
                if (c.Floor is 2 or 3 || c.Goal != id && (c.Kind != 0 || c.Cargo != 0))
                    continue;
                cost[n] = cost[at] + 1;
                queue[size++] = n;
            }
        }
        for (var i = 0; i < size; i++)
        {
            var at = queue[i];
            ref var cell = ref b.Cells[at];
            if (cell.Goal != id || cell.MoveAt > _time || cell.Version == _time)
                continue;
            cell.MoveAt = _time + p.Parts[cell.Kind - 1].Period;
            for (var dir = 0; dir < 4; dir++)
            {
                var n = Neighbor(at, dir);
                if (n < 0 || cost[n] < 0 || cost[n] >= cost[at])
                    continue;
                if (b.Cells[n].Kind != 0 || b.Cells[n].Cargo != 0)
                {
                    if (cost[n] == 0)
                    {
                        cell.Goal = -id;
                        break;
                    }
                    continue;
                }
                if (n == goal)
                    cell.Goal = -id;
                MoveBoardCell(b, at, n, (byte) dir);
                break;
            }
        }
        var blocked = false;
        foreach (var at in b.Active)
        {
            ref var cell = ref b.Cells[at];
            if (cell.Goal != id || cost[at] >= 0 || cell.MoveAt > _time || cell.Version == _time)
                continue;
            cell.Blocked = true;
            cell.Goal = 0;
            blocked |= cell.Selected;
        }
        if (blocked)
            Tell(Loc.GetString("gizmo-top-no-path"));
    }

    private void MoveBoardCell(Board b, int at, int dest, byte dir)
    {
        ref var cell = ref b.Cells[at];
        var ground = b.Cells[dest].Floor;
        b.Cells[dest] = cell;
        b.Cells[dest].Floor = ground;
        b.Cells[dest].Turn = dir;
        b.Cells[dest].Version = _time;
        cell = new GizmoTopPlan.Cell { Floor = cell.Floor };
        if (b.Active.Remove(at))
            b.Active.Add(dest);
        b.Dirty = true;
        b.VisionDirty |= Level.Top!.Parts[b.Cells[dest].Kind - 1].Scout;
    }
}
