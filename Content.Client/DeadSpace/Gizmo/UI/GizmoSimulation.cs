// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Script;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class QuietHost
{
    public bool Simulating;
    private readonly Dictionary<int, string> _objects = new();
    private const int Width = 12;
    private const int Height = 7;
    private const int Home = 2 * Width + 2;
    private int _robot = Home;
    private int _selected = -1;
    private bool _inHand;
    private bool _stored;
    private GizmoDriveMode _drive;
    private int _uses;
    public void ResetScene()
    {
        _objects.Clear();
        _robot = Home;
        _selected = -1;
        _inHand = _stored = false;
        _drive = GizmoDriveMode.Stop;
        _uses = 0;
        Time = 0;
        Trace.Clear();
        Fields.Clear();
    }

    private static int Cell(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height ? y * Width + x : -1;
    private int Distance(int i) => Math.Abs(i % Width - _robot % Width) + Math.Abs(i / Width - _robot / Width);
    private int Nearest(string? type = null) => _objects.Where(p => p.Value != "wall" && (type == null || p.Value == type))
        .Select(p => p.Key).OrderBy(Distance).FirstOrDefault(-1);

    public void Place(string line)
    {
        Trace.Clear();
        var args = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length >= 4 && int.TryParse(args[^2], out var x) && int.TryParse(args[^1], out var y) &&
            Cell(x, y) is var i and >= 0 && i != _robot)
        {
            if (args[1] == "remove")
            {
                _objects.Remove(i);
                if (_selected == i)
                    _selected = -1;
                return;
            }
            if (args.Length == 5 && args[2] is "target" or "item" or "wall")
            {
                _objects[i] = args[2];
                if (args[2] != "wall")
                    _selected = i;
                return;
            }
        }
        Log(":sim add item|wall|target X Y     :sim remove X Y");
    }

    public IEnumerable<string> Scene()
    {
        yield return $"SIM   t={Time}  @ robot   # wall   * item   T target    x 0..11   y 0..6";
        yield return "   0 1 2 3 4 5 6 7 8 9 A B";
        for (var y = 0; y < Height; y++)
        {
            var line = y + "  ";
            for (var x = 0; x < Width; x++)
            {
                var cell = Cell(x, y);
                line += cell == _robot ? "@ " : _objects.GetValueOrDefault(cell) switch
                {
                    "wall" => "# ", "item" => "* ", "target" => "T ", _ => ". ",
                };
            }
            yield return line;
        }
        yield return $"hand={_inHand}   cargo={_stored}   uses={_uses}   drive={_drive}";
        foreach (var t in Trace)
            yield return t;
    }

    private bool Walk(int goal, bool flee = false)
    {
        if (goal < 0 || !flee && Distance(goal) <= (_objects.ContainsKey(goal) ? 1 : 0))
            return false;
        var x = _robot % Width;
        var y = _robot / Width;
        var steps = new[] { Cell(x + 1, y), Cell(x, y + 1), Cell(x - 1, y), Cell(x, y - 1) };
        var best = Distance(goal);
        var next = _robot;
        foreach (var cell in steps)
        {
            if (cell < 0 || _objects.ContainsKey(cell))
                continue;
            var distance = Math.Abs(cell % Width - goal % Width) + Math.Abs(cell / Width - goal / Width);
            if (flee ? distance <= best : distance >= best)
                continue;
            best = distance;
            next = cell;
        }
        if (next == _robot)
            return false;
        _robot = next;
        return true;
    }

    public void Advance()
    {
        Time++;
        if (_drive != GizmoDriveMode.Stop)
            Walk(_drive == GizmoDriveMode.Home ? Home : _selected, _drive == GizmoDriveMode.Flee);
    }

    private void Hand(string action)
    {
        var item = Nearest("item");
        var target = Nearest("target");
        var x = _robot % Width;
        var y = _robot / Width;
        switch (action)
        {
            case "grab" when !_inHand && item >= 0 && Distance(item) == 1:
                _objects.Remove(item);
                _inHand = true;
                if (_selected == item)
                    _selected = Nearest();
                break;
            case "take" when !_inHand && _stored:
                _inHand = true;
                _stored = false;
                break;
            case "store" when _inHand && !_stored:
                _inHand = false;
                _stored = true;
                break;
            case "drop" or "throw" when _inHand:
                var dest = -1;
                for (var i = 1; i <= (action == "drop" ? 1 : 4); i++)
                {
                    var cell = Cell(x + i, y);
                    if (cell < 0 || _objects.ContainsKey(cell))
                        break;
                    dest = cell;
                }
                if (dest < 0)
                    goto default;
                _objects[dest] = "item";
                _inHand = false;
                break;
            case "apply" or "use" or "activate" when target >= 0 && Distance(target) == 1 && (action != "apply" || _inHand):
                _uses++;
                break;
            default:
                Log(action + " blocked");
                return;
        }
        Log(action + " ok");
    }

    private V Sensor(string field) => field switch
    {
        "x" => new V(_robot % Width),
        "y" => new V(_robot / Width),
        "holding" => _inHand ? V.One : V.Zero,
        "count" => new V(_objects.Count),
        "distance" => new V(_selected >= 0 ? Distance(_selected) : -1),
        "target" when _selected >= 0 => new V(new EntityUid(_selected + 1)),
        _ => V.Zero,
    };

    public bool Exists(EntityUid id) => Simulating && _objects.ContainsKey((int) id - 1);
    public V Execute(string command, V[] args)
    {
        if (!Simulating)
            return V.Zero;
        switch (command)
        {
            case "scan":
                var list = new GizmoArray(Math.Min(_objects.Count, GizmoArray.MaxCells), 0, 1);
                var index = 0;
                foreach (var id in _objects.Keys.OrderBy(Distance).Take(list.Cells.Length))
                    list.Cells[index++] = new V(new EntityUid(id + 1));
                return new V(list);
            case "select":
                _selected = args.Length > 0 && args[0].Object is { } uid && Exists(uid) ? (int) uid - 1 : Nearest();
                return Sensor("target");
            case "move" when args.Length >= 2:
                return Walk(Cell((int) args[0].AsNumber(), (int) args[1].AsNumber())) ? V.One : V.Zero;
            case "distance":
                return Sensor("distance");
            default:
                Log(command + " (simulation)");
                return V.Zero;
        }
    }
}
