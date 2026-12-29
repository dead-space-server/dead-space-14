// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.ContentPack;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeLevel
{
    public static IReadOnlyList<string> WallMaterials { get; } =
    [
        "STARTAN3", "TEKWALL1", "COMPTALL", "BIGDOOR2", "SLADWALL", "BROWN1", "BROWN96", "BROWN144",
        "BROWNGRN", "STARTAN1", "STARGR1", "STARG3", "COMPTILE", "COMPUTE2", "TEKWALL4", "STEP1", "STEP6",
        "LITE3", "SUPPORT2", "NUKE24", "DOOR3", "BIGDOOR4", "DOORTRAK", "DOORSTOP", "SW1STRTN", "EXITSIGN",
        "EXITDOOR", "PLANET1", "COMPSPAN",
    ];

    public const string RoomExample = """
        :design
        theme doom
        :rooms
        room normal 0 144 205 STARTAN3 0,0 256,0 320,-64 320,-256 256,-320 0,-320
        room door 0 112 210 BIGDOOR2 320,-112 368,-112 368,-208 320,-208
        room normal 16 160 160 TEKWALL1 368,-48 640,-48 704,-112 !704,-208 640,-272 368,-272
        room acid 0 128 175 SLADWALL 448,-272 576,-272 576,-400 448,-400
        room normal 16 144 228 COMPTALL 64,-320 224,-320 224,-496 64,-496
        :objects
        start 80 -160 0
        medkit 96 -64
        decor 192 -224 crew_doctor
        shotgun 160 -368
        shells 112 -448
        barrel 560 -96
        guard 600 -200
        """;

    public readonly Dictionary<Edge, int> OuterSides = new();

    public static GizmoArcadeLevel PreviewRooms(string design, IResourceManager resources)
    {
        if (design.Length > GizmoProject.MaxSource || !design.EndsWith("\n:objects", StringComparison.Ordinal))
            throw new GizmoScriptException(1, Loc.GetString("gizmo-map-error-format"));
        var result = new GizmoArcadeLevel();
        new Builder(result).Read(design, resources, true);
        return result;
    }

    private sealed partial class Builder
    {
        private sealed record Polygon(Sector Sector, string Texture, Vector2[] Points, int Exit, int Line);
        private readonly record struct SidePart(Vector2 A, Vector2 B, Polygon Polygon, int Side);
        private readonly List<Polygon> _rooms = new();
        private int _roomPoints;
        private int _roomDoors;

        private static long CrossRoom(Vector2 a, Vector2 b) =>
            (long) a.X * (long) b.Y - (long) a.Y * (long) b.X;

        private void ReadRoom(string[] args)
        {
            if (args.Length is < 9 or > 22 || args[0] != "room" ||
                args[1] is not ("normal" or "door" or "secret" or "acid") || !Wall(args[5]))
                throw Invalid("format");
            var count = args.Length - 6;
            var hidden = args[1] == "secret";
            var door = hidden || args[1] == "door";
            var acid = args[1] == "acid";
            if (_rooms.Count >= 48 || (_roomPoints += count) > 192 || door && _roomDoors >= 32)
                throw Invalid("budget");
            var floor = (short) Number(args[2], -256, 256);
            var ceiling = (short) Number(args[3], -200, 512);
            if (ceiling - floor < 56)
                throw Invalid("geometry");
            var points = new Vector2[count];
            var exit = -1;
            for (var i = 0; i < count; i++)
            {
                var point = args[i + 6];
                if (point.StartsWith('!'))
                {
                    if (exit >= 0 || door)
                        throw Invalid("exit");
                    point = point[1..];
                    exit = i;
                }
                var coords = point.Split(',');
                if (coords.Length != 2)
                    throw Invalid("format");
                points[i] = new Vector2(Number(coords[0], -4096, 4096), Number(coords[1], -4096, 4096));
            }
            if (points.Distinct().Count() != count)
                throw Invalid("geometry");
            var sector = new Sector(_rooms.Count, floor, door ? floor : ceiling, acid ? "NUKAGE3" : "FLOOR4_8", "CEIL3_5",
                (short) Number(args[4], 0, 255), acid ? (short) 5 : hidden ? (short) 9 : (short) 0,
                door ? (short) _roomDoors++ : (short) -1, ceiling, hidden);
            _rooms.Add(new Polygon(sector, args[5], points, exit, _line));
        }

        private static bool Inside(Polygon poly, Vector2 point)
        {
            var inside = false;
            for (var i = 0; i < poly.Points.Length; i++)
            {
                var a = poly.Points[i];
                var b = poly.Points[(i + 1) % poly.Points.Length];
                if ((a.Y > point.Y) != (b.Y > point.Y) &&
                    point.X < a.X + (double) (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y))
                    inside = !inside;
            }
            return inside;
        }

        private void JoinRooms()
        {
            if (_rooms.Count == 0)
                throw Invalid("rooms");
            var points = _rooms.SelectMany(room => room.Points).Distinct().ToArray();
            var parts = new List<SidePart>();
            var split = new List<Vector2>();
            foreach (var room in _rooms)
            {
                _line = room.Line;
                var loop = room.Points;
                long area = 0;
                for (var i = 0; i < loop.Length; i++)
                    area += CrossRoom(loop[i], loop[(i + 1) % loop.Length]);
                if (Math.Abs(area) < 512)
                    throw Invalid("geometry");
                for (var i = 0; i < loop.Length; i++)
                {
                    var a = loop[i];
                    var b = loop[(i + 1) % loop.Length];
                    if (area > 0)
                        (a, b) = (b, a);
                    split.Clear();
                    split.Add(a);
                    split.Add(b);
                    foreach (var p in points)
                    {
                        if (p == a || p == b || CrossRoom(b - a, p - a) != 0 || Vector2.Dot(p - a, p - b) >= 0)
                            continue;
                        if (Array.IndexOf(loop, p) >= 0)
                            throw Invalid("geometry");
                        split.Add(p);
                    }
                    split.Sort((p, q) => Vector2.DistanceSquared(p, a).CompareTo(Vector2.DistanceSquared(q, a)));
                    for (var j = 1; j < split.Count; j++)
                    {
                        if (parts.Count >= 384 || Vector2.DistanceSquared(split[j], split[j - 1]) < 16)
                            throw Invalid("geometry");
                        parts.Add(new SidePart(split[j - 1], split[j], room, i));
                    }
                }
            }

            var sides = new Dictionary<(Vector2, Vector2), SidePart>();
            foreach (var seg in parts)
            {
                _line = seg.Polygon.Line;
                if (!sides.TryAdd((seg.A, seg.B), seg))
                    throw Invalid("overlap");
                foreach (var other in parts)
                {
                    if (seg.A == other.A || seg.B == other.B || seg.A == other.B || seg.B == other.A)
                        continue;
                    var d = seg.B - seg.A;
                    var e = other.B - other.A;
                    if (CrossRoom(d, other.A - seg.A) * CrossRoom(d, other.B - seg.A) < 0 &&
                        CrossRoom(e, seg.A - other.A) * CrossRoom(e, seg.B - other.A) < 0)
                        throw Invalid("overlap");
                }
            }

            var edges = new List<Edge>();
            foreach (var side in parts)
            {
                _line = side.Polygon.Line;
                var a = side.Polygon.Sector;
                var paired = sides.TryGetValue((side.B, side.A), out var other);
                var b = paired ? other.Polygon.Sector : null;
                if (b != null && (a == b || a.Door >= 0 && b.Door >= 0))
                    throw Invalid("geometry");
                foreach (var poly in _rooms)
                {
                    if (poly.Sector != a && poly.Sector != b && Inside(poly, (side.A + side.B) * 0.5f))
                        throw Invalid("overlap");
                }
                if (b != null && (a.Door >= 0 || b.Door < 0 && a.Id > b.Id))
                    continue;
                var exit = !paired && side.Side == side.Polygon.Exit;
                var texture = b is { Door: >= 0 } ? other.Polygon.Texture : exit ? "SW1STRTN" : side.Polygon.Texture;
                var front = new Surface(0, 0, texture, texture, texture);
                var rear = b is { Door: < 0 } ? new Surface(0, 0, other.Polygon.Texture, other.Polygon.Texture, other.Polygon.Texture) : front;
                var edge = new Edge(side.A, side.B, a, b, 0, b is { Door: >= 0 } ? (short) 1 : exit ? (short) 11 : (short) 0,
                    b?.Hidden == true, front, rear);
                if (!paired)
                    level.OuterSides.Add(edge, side.Side);
                edges.Add(edge);
            }
            level.Edges = edges.ToArray();
            level.Sectors = _rooms.Select(r => r.Sector).ToArray();
            level.Index();
        }

        private void RoomRoute()
        {
            if (level.Scenario?.CustomGoal == true)
                return;
            var seen = new HashSet<int>();
            var queue = new Queue<Sector>();
            queue.Enqueue(level.Locate(level.Start)!);
            while (queue.TryDequeue(out var here))
            {
                if (!seen.Add(here.Id))
                    continue;
                foreach (var e in level.Edges)
                {
                    if (e.A != here && e.B != here)
                        continue;
                    if (e.Action == 11)
                        return;
                    var next = e.A == here ? e.B : e.A;
                    if (next != null && e.Length > 24 && next.Floor - here.Floor <= 24 &&
                        Math.Min(here.Top, next.Top) - Math.Max(here.Floor, next.Floor) >= 54)
                        queue.Enqueue(next);
                }
            }
            throw Invalid("exit");
        }
    }
}
