// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeLevel
{
    private sealed partial class Builder
    {
        private Tile Symbol(char c)
        {
            if (level.SideView && c is '=' or '^' or '$')
                return c == '$' ? new Tile("coin") : new Tile("floor");
            if (_tiles.TryGetValue(c, out var tile))
                return tile;
            var wall = Wolf ? "W1" : "STARTAN3";
            return c switch
            {
                '#' => new("wall", wall),
                '.' => new("floor"),
                'P' => new("spawn", "", 90),
                'X' => new("exit", Wolf ? "panel" : "SW1STRTN"),
                'D' => new("door", Wolf ? "iron" : "BIGDOOR2"),
                'S' => new("secret", wall),
                'E' => new("enemy", "guard"),
                'W' => new("item", Wolf ? "gun" : "shotgun"),
                'A' => new("item", "ammo"),
                '+' => new("item", Wolf ? "food" : "medkit"),
                'I' when !Wolf => new("enemy", "imp"),
                'B' when !Wolf => new("item", "barrel"),
                '~' when !Wolf => new("acid"),
                _ when Wolf => CastleTile(c),
                _ => throw Invalid("symbol"),
            };
        }

        private static readonly string[] CastleWalls = ["W2", "W3", "W4", "W5", "W6", "W7", "W8", "W9"];

        private Tile CastleTile(char c)
        {
            return c switch
            {
                >= '2' and <= '9' => new("wall", CastleWalls[c - '2']),
                'a' => new("wall", "W10"),
                'b' => new("wall", "W11"),
                'c' => new("wall", "W12"),
                'L' => new("door", "lift"),
                'Z' => new("secret", "W4"),
                'Y' => new("secret", "W10"),
                '!' => new("hiddenExit"),
                'R' => new("prop", "V95"),
                'F' => new("enemy", "elite"),
                'K' => new("enemy", "dog"),
                'H' => new("item", "medkit"),
                '$' => new("item", "gold"),
                '%' => new("pick", "V32", 53),
                '&' => new("pick", "V33", 54),
                '*' => new("pick", "V35", 56),
                'd' => new("prop", "V2"),
                'e' => new("prop", "V3"),
                'f' => new("prop", "V4"),
                'g' => new("prop", "V5"),
                'h' => new("prop", "V6"),
                'i' => new("prop", "V8"),
                'j' => new("prop", "V10"),
                'k' => new("prop", "V11"),
                'l' => new("prop", "V13"),
                'm' => new("prop", "V14"),
                'n' => new("prop", "V15"),
                'o' => new("prop", "V16"),
                'p' => new("prop", "V18"),
                'q' => new("prop", "V21"),
                'r' => new("prop", "V25"),
                's' => new("prop", "V37"),
                't' => new("prop", "V38"),
                'u' => new("prop", "V39"),
                'v' => new("prop", "V41"),
                _ => throw Invalid("symbol"),
            };
        }

        private Prop Castle(Tile tile, Vector2 p, int sector)
        {
            if (tile.Kind == "enemy")
                return new Prop(p, sector, tile.Name == "dog" ? 27 : 54, "enemy", tile.Name, 0, "", tile.Value);
            if (tile.Kind == "item")
            {
                var id = tile.Name switch
                {
                    "food" => 47, "medkit" => 48, "ammo" => 49, "gun" => 50, "gold" => 52,
                    _ => throw Invalid("symbol"),
                };
                return new Prop(p, sector, 64, "pick", "V" + (id - 21), id, "");
            }
            return new Prop(p, sector, 64, tile.Kind, tile.Name, tile.Value, "");
        }

        private static readonly (int Dx, int Dy, int X1, int Y1, int X2, int Y2)[] Sides =
        [
            (0, -1, 0, 0, 1, 0), (1, 0, 1, 0, 1, -1), (0, 1, 1, -1, 0, -1), (-1, 0, 0, -1, 0, 0),
        ];

        private bool Reachable(Sector?[,] grid, Tile[,] tiles)
        {
            var start = ((int) level.Start.X / 64, -(int) level.Start.Y / 64);
            var visits = new Queue<(int X, int Y)>();
            var seen = new bool[grid.GetLength(0), grid.GetLength(1)];
            visits.Enqueue(start);
            seen[start.Item1, start.Item2] = true;
            while (visits.TryDequeue(out var cell))
            {
                var current = grid[cell.X, cell.Y]!;
                foreach (var side in Sides)
                {
                    var x = cell.X + side.Dx;
                    var y = cell.Y + side.Dy;
                    if (tiles[x, y].Kind == "exit" && current.Door < 0)
                        return true;
                    if (seen[x, y] || grid[x, y] is not { } next || next.Floor - current.Floor > 24)
                        continue;
                    seen[x, y] = true;
                    visits.Enqueue((x, y));
                }
            }
            return false;
        }

        private void Grid(List<string> rows, int first)
        {
            level.Cells = rows.ToArray();
            var width = rows[0].Length;
            var height = rows.Count;
            var tiles = new Tile[width, height];
            var grid = level._grid = new Sector?[width, height];
            var sectors = new List<Sector>();
            var edges = new List<Edge>();
            var floors = new Dictionary<(int, bool), Sector>();
            var doors = 0;
            var exit = false;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                _line = y + first;
                var tile = tiles[x, y] = Symbol(rows[y][x]);
                if (tile.Kind is "wall" or "exit")
                    continue;
                if (y == 0 || x == 0 || y == height - 1 || x == width - 1)
                    throw Invalid("border");
                var door = tile.Kind is "door" or "secret";
                var acid = tile.Kind == "acid";
                var z = tile.Kind == "floor" ? tile.Value : tile.Z;
                if (!door && floors.TryGetValue((z, acid), out var old))
                {
                    grid[x, y] = old;
                    continue;
                }
                if (Wolf && z != 0)
                    throw Invalid("format");
                if (sectors.Count == 128 || door && doors == 32)
                    throw Invalid("budget");
                short ceiling = Wolf ? (short) 64 : (short) 128;
                var sector = new Sector(sectors.Count, (short) z, door ? (short) 0 : ceiling,
                    Wolf ? "slabs" : acid ? "NUKAGE3" : "FLOOR4_8", Wolf ? "brickroof" : "CEIL3_5",
                    Wolf ? (short) 212 : (short) 180, acid ? (short) 5 : tile.Kind == "secret" ? (short) 9 : (short) 0,
                    door ? (short) doors++ : (short) -1, door ? ceiling : (short) 0, tile.Kind == "secret");
                grid[x, y] = sector;
                sectors.Add(sector);
                if (!door)
                    floors.Add((z, acid), sector);
            }

            for (var y = 1; y < height - 1; y++)
            for (var x = 1; x < width - 1; x++)
            {
                if (grid[x, y] is not { } current)
                    continue;
                _line = y + first;
                var cell = tiles[x, y];
                var pos = new Vector2(64 * x + 32, -64 * y - 32);
                if (cell.Kind == "spawn")
                    Spawn(pos, cell.Value);
                else if (cell.Kind == "coin")
                    Add(new Prop(pos, current.Id, 18, "pick", "", 0, "", Art: "gold"), "");
                else if (cell.Kind == "decor")
                    Add(new Prop(pos, current.Id, cell.Value, "decor", "", 0, "", Art: cell.Name), "");
                else if (cell.Kind is "prop" or "item" or "pick" or "enemy")
                    Add(Wolf ? Castle(cell, pos, current.Id) : Doom(cell.Name, pos, current.Id, cell.Value), cell.Name);

                foreach (var (dx, dy, x1, y1, x2, y2) in Sides)
                {
                    var next = grid[x + dx, y + dy];
                    if (next is { Door: >= 0 } && current.Door >= 0)
                        throw Invalid("door");
                    if (next == current || next != null && current.Door >= 0)
                        continue;
                    if (next is { Door: < 0 } && (dy < 0 || dx < 0))
                        continue;
                    var other = tiles[x + dx, y + dy];
                    var texture = next is { Door: < 0 } ? (Wolf ? "W1" : "STEP1") : other.Name;
                    if (Wolf && current is { Door: >= 0, Hidden: false } && next == null)
                        texture = "jamb";
                    var wall = new Surface(0, 0, texture, texture, texture);
                    var action = next is { Door: >= 0 } ? 1 : other.Kind == "exit" ? 11 : 0;
                    exit |= action == 11 && current.Door < 0;
                    if (edges.Count >= 1024)
                        throw Invalid("budget");
                    edges.Add(new Edge(new Vector2(64 * (x + x1), 64 * (y1 - y)),
                        new Vector2(64 * (x + x2), 64 * (y2 - y)), current, next, 0, (short) action,
                        cell.Kind == "hiddenExit" && action == 11, wall, wall));
                }
            }
            if (!_spawn)
                throw Invalid("start");
            if (level.Scenario?.CustomGoal != true && (!exit || !Reachable(grid, tiles)))
                throw Invalid("exit");
            level.Edges = edges.ToArray();
            level.Sectors = sectors.ToArray();
            level.Index();
        }
    }
}
