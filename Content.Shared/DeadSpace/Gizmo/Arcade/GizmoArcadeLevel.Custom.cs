// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeLevel
{
    private sealed partial class Builder
    {
        private readonly Dictionary<string, string> _skins = new();
        private readonly HashSet<string> _art = new();
        private readonly Dictionary<int, (short Floor, short Ceiling, short Light)> _sectors = new();
        private readonly Dictionary<Vector2, Vector2> _vertices = new();

        private string Art(string key)
        {
            if (key.Length >= 2 && key[0] == '"' && key[^1] == '"')
                key = key[1..^1];
            if (GizmoSpriteCatalog.Find(key) is not { } entry)
                throw Invalid("picture");
            _art.Add(entry.Id);
            if (_art.Count > 16)
                throw Invalid("budget");
            return entry.Id;
        }

        private bool SkinKind(string kind) => kind is "guard" or "medkit" or "ammo" ||
            (Wolf ? kind is "dog" or "elite" or "food" or "gun" or "gold" :
                kind is "imp" or "barrel" or "armor" or "shells" or "shotgun" or "chaingun" or "rocket" or "lamp" or "column");

        private bool EditGeometry(string[] args)
        {
            if (args is ["sector", var index, var low, var high, var light])
            {
                var id = Number(index, 0, 84);
                var floor = (short) Number(low, -256, 256);
                var ceiling = (short) Number(high, -256, 512);
                if (ceiling - floor < 56 || !_sectors.TryAdd(id, (floor, ceiling, (short) Number(light, 0, 255))))
                    throw Invalid("geometry");
                return true;
            }
            if (args is ["vertex", var x, var y, var newX, var newY])
            {
                var old = new Vector2(Number(x, -8192, 8192), Number(y, -8192, 8192));
                var point = new Vector2(Number(newX, -8192, 8192), Number(newY, -8192, 8192));
                if (_vertices.Count >= 16 || Vector2.DistanceSquared(old, point) > 256 * 256 ||
                    !_vertices.TryAdd(old, point))
                    throw Invalid("geometry");
                return true;
            }
            return false;
        }

        private void MoveVertices(Edge[] edges)
        {
            if (_vertices.Count == 0)
                return;
            var changed = new List<Edge>();
            var found = new HashSet<Vector2>();
            for (var i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                var a = _vertices.GetValueOrDefault(edge.Start, edge.Start);
                var b = _vertices.GetValueOrDefault(edge.End, edge.End);
                if (a == edge.Start && b == edge.End)
                    continue;
                if (a != edge.Start)
                    found.Add(edge.Start);
                if (b != edge.End)
                    found.Add(edge.End);
                if (changed.Count >= 64 || Vector2.DistanceSquared(a, b) < 16 || Vector2.Dot(b - a, edge.Delta) <= 0)
                    throw Invalid("geometry");
                edges[i] = new Edge(a, b, edge.A, edge.B, (short) edge.Flags, (short) edge.Action,
                    edge.Hidden, edge.Front, edge.Back);
                changed.Add(edges[i]);
            }
            if (found.Count != _vertices.Count)
                throw Invalid("geometry");
            foreach (var edge in changed)
            foreach (var other in edges)
            {
                if (edge == other || edge.High.X < other.Low.X || edge.Low.X > other.High.X ||
                    edge.High.Y < other.Low.Y || edge.Low.Y > other.High.Y)
                    continue;
                if (edge.Start == other.Start || edge.Start == other.End || edge.End == other.Start || edge.End == other.End)
                {
                    var joint = edge.Start == other.Start || edge.Start == other.End ? edge.Start : edge.End;
                    var left = (edge.Start == joint ? edge.End : edge.Start) - joint;
                    var right = (other.Start == joint ? other.End : other.Start) - joint;
                    if (left.X * right.Y == left.Y * right.X && Vector2.Dot(left, right) > 0)
                        throw Invalid("geometry");
                    continue;
                }
                if (!Separated(edge, other) && !Separated(other, edge))
                    throw Invalid("geometry");
            }
        }

        private static bool Separated(Edge edge, Edge other)
        {
            var a = other.Start - edge.Start;
            var b = other.End - edge.Start;
            return (edge.Delta.X * a.Y - edge.Delta.Y * a.X) * (edge.Delta.X * b.Y - edge.Delta.Y * b.X) > 0;
        }
    }
}
