// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.ContentPack;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoSectorDraft
{
    internal const string Blank = ":design\ntheme doom\n:rooms\n:objects";
    internal sealed record Thing(int Line, string Kind, Vector2 Point, string Extra, bool Rule);
    internal readonly List<Thing> Things = new();
    private readonly Dictionary<Vector2, (Vector2 From, int Line)> _moves = new();
    private readonly Dictionary<int, int> _changes = new();
    private readonly List<int> _rooms = new();
    private readonly int _objects;
    private readonly int _end;
    private readonly string[] _lines;
    internal readonly bool Hangar;
    internal readonly GizmoArcadeLevel? Level;
    internal string Source { get; }

    internal static bool Supports(string source) =>
        source.Split('\n').Any(s => s.Trim() is "base E1M1" or ":rooms");

    internal static string Expand(string source, IResourceManager resources)
    {
        var lines = source.Trim().Replace("\r", "").Split('\n');
        if (lines.Length == 0 || GizmoArcadeLevel.Identify(lines[0]) is not (GizmoArcadeMap.Hangar or GizmoArcadeMap.Castle))
            return source;
        lines[0] = GizmoArcadeLevel.Template(GizmoArcadeLevel.Identify(lines[0]), resources);
        return string.Join("\n", lines);
    }

    private static GizmoScriptException Invalid(int line = 1) =>
        new(line, Loc.GetString("gizmo-map-error-format"));
    private static string[] Words(string line) => line.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
    private static string Pair(Vector2 v) => $"{(int) v.X} {(int) v.Y}";
    private static string Point(Vector2 v) => $"{(int) v.X},{(int) v.Y}";

    internal GizmoSectorDraft(string source, IResourceManager resources)
    {
        if (source.Length > GizmoProject.MaxSource)
            throw Invalid();
        _lines = source.Trim().Replace("\r", "").Split('\n');
        Source = string.Join("\n", _lines);
        if (_lines.Length > GizmoProject.MaxLines || _lines.Any(l => l.Length > 200 || l.Trim() == ":next"))
            throw Invalid();
        _objects = Array.FindIndex(_lines, l => l.Trim() == ":objects");
        if (_objects < 1)
            throw Invalid();
        Hangar = _lines.Any(l => l.Trim() == "base E1M1");
        _end = _lines.Length;
        var section = "";
        for (var i = 0; i < _lines.Length; i++)
        {
            var a = Words(_lines[i]);
            if (a.Length == 0)
                continue;
            if (a[0].StartsWith(':'))
            {
                section = a[0];
                if (i > _objects && _end == _lines.Length)
                    _end = i;
                continue;
            }
            if (section == ":rooms" && a[0] == "room")
                _rooms.Add(i);
            if (section == ":design" && a[0] == "vertex" && a.Length == 5 &&
                int.TryParse(a[1], out var x0) && int.TryParse(a[2], out var y0) &&
                int.TryParse(a[3], out var x1) && int.TryParse(a[4], out var y1))
                _moves[new Vector2(x1, y1)] = (new Vector2(x0, y0), i);
            if (section == ":design" && a[0] == "sector" && a.Length == 5 && int.TryParse(a[1], out var id))
                _changes[id] = i;
            var rule = section == ":rules" && a[0] == "put" && a.Length >= 6;
            if (!rule && section != ":objects")
                continue;
            var n = rule ? 2 : 1;
            if (a.Length <= n + 1 || !int.TryParse(a[n], out var px) || !int.TryParse(a[n + 1], out var py) ||
                px is < -8192 or > 8192 || py is < -8192 or > 8192)
                throw Invalid(i + 1);
            Things.Add(new Thing(i, rule ? a[4] : a[0], new Vector2(px, py), a.Length > n + 2 ? a[rule ? 5 : 3] : "", rule));
        }
        if (!Hangar && _rooms.Count == 0 && _lines.Take(_objects).Select(l => l.Trim()).SequenceEqual(
                new[] { ":design", "theme doom", ":rooms" }))
            return;
        Level = GizmoArcadeLevel.PreviewRooms(string.Join("\n", _lines, 0, _objects) + "\n:objects", resources);
        if (!Hangar && _rooms.Count != Level.Sectors.Length)
            throw Invalid();
    }

    private string Replace(int line, string text, int insert)
    {
        var result = _lines.ToList();
        if (line < 0)
            result.Insert(insert, text);
        else if (text == "")
            result.RemoveAt(line);
        else
            result[line] = text;
        return string.Join("\n", result);
    }

    internal string AddRoom(string attributes, List<Vector2> points) =>
        Replace(-1, "room " + attributes + " " + string.Join(" ", points.Select(Point)), _objects);

    internal string Attributes(int index) =>
        string.Join(" ", Words(_lines[_rooms[index]]), 1, 5);

    internal string Apply(int index, string attributes)
    {
        if (Hangar)
        {
            var values = Words(attributes);
            var line = _changes.GetValueOrDefault(index, -1);
            return Replace(line, $"sector {index} {values[1]} {values[2]} {values[3]}", _objects);
        }
        var i = _rooms[index];
        return Replace(i, "room " + attributes + " " + string.Join(" ", Words(_lines[i]).Skip(6)), 0);
    }

    internal string Delete(int index) => Hangar
        ? _changes.TryGetValue(index, out var line) ? Replace(line, "", 0) : Source
        : Replace(_rooms[index], "", 0);

    internal string Move(Vector2 from, Vector2 to)
    {
        if (from == to)
            return Source;
        if (Hangar)
        {
            var (original, i) = _moves.GetValueOrDefault(from, (from, -1));
            return Replace(i, original == to ? "" : "vertex " + Pair(original) + " " + Pair(to), _objects);
        }
        var result = _lines.ToArray();
        foreach (var i in _rooms)
            result[i] = EditBoundary(i, from, to, null);
        return string.Join("\n", result);
    }

    internal string Exit(GizmoArcadeLevel.Edge edge)
    {
        var i = _rooms[edge.A.Id];
        return Replace(i, EditBoundary(i, null, default, edge), 0);
    }

    private string EditBoundary(int line, Vector2? from, Vector2 to, GizmoArcadeLevel.Edge? exit)
    {
        static Vector2 Read(string word)
        {
            var xy = word.TrimStart('!').Split(',');
            return new Vector2(int.Parse(xy[0]), int.Parse(xy[1]));
        }
        static bool OnLine(Vector2 a, Vector2 b, Vector2 p) =>
            (double) (b.X - a.X) * (p.Y - a.Y) == (double) (b.Y - a.Y) * (p.X - a.X);

        var words = Words(_lines[line]);
        var points = words.Skip(6).Select(Read).ToArray();
        var result = words.Take(6).ToList();
        var wall = exit == null ? -1 : Level!.OuterSides[exit];
        var changed = false;
        for (var k = 0; k < points.Length; k++)
        {
            var a = points[k];
            var b = points[(k + 1) % points.Length];
            var split = k == wall || from is { } v && OnLine(a, b, v) && Vector2.Dot(v - a, v - b) <= 0 &&
                !OnLine(a, b, to);
            if (!split && from != a && exit == null)
            {
                result.Add(words[k + 6]);
                continue;
            }

            changed = true;
            var parts = new List<Vector2> { a };
            if (split)
            {
                foreach (var edge in Level!.Edges)
                {
                    Add(edge.Start);
                    Add(edge.End);
                }
                parts.Sort((p, q) => Vector2.DistanceSquared(p, a).CompareTo(Vector2.DistanceSquared(q, a)));
                void Add(Vector2 p)
                {
                    if (OnLine(a, b, p) && Vector2.Dot(p - a, p - b) < 0 && !parts.Contains(p))
                        parts.Add(p);
                }
            }
            var marked = words[k + 6].StartsWith('!');
            foreach (var point in parts)
            {
                var place = exit == null ? marked && point == a :
                    exit.Action != 11 && k == wall && (point == exit.Start || point == exit.End) &&
                    Vector2.DistanceSquared(point, a) == MathF.Min(Vector2.DistanceSquared(exit.Start, a),
                        Vector2.DistanceSquared(exit.End, a));
                result.Add((place ? "!" : "") + Point(point == from ? to : point));
            }
        }
        return changed ? string.Join(" ", result) : _lines[line];
    }

    internal string Remove(Thing thing) => Replace(thing.Line, "", 0);

    internal string Shift(Thing thing, Vector2 position)
    {
        var words = Words(_lines[thing.Line]);
        var i = thing.Rule ? 2 : 1;
        words[i] = ((int) position.X).ToString();
        words[i + 1] = ((int) position.Y).ToString();
        return Replace(thing.Line, string.Join(" ", words), 0);
    }

    internal string Place(string kind, Vector2 position, string value)
    {
        var line = kind == "start" ? Things.FirstOrDefault(t => t.Kind == "start")?.Line ?? -1 : -1;
        return Replace(line, (kind + " " + Pair(position) + " " + value).TrimEnd(), _end);
    }
}
