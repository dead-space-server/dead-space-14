// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Text;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

[Serializable, NetSerializable]
public sealed record GizmoTopView(int Left, int Top, byte Size, ushort[] Tiles,
    int Funds, byte Tool, byte Direction, int Count, int Selected, int TargetX, int TargetY)
{
    public const ushort Hidden = 65534;
    public const ushort Memory = 65520;
    public const ushort Chosen = 32768;
    public int Columns => 320 / Size;
    public int Rows => 180 / Size;
    public int OffsetX => (320 - Columns * Size) / 2;
    public int OffsetY => (180 - Rows * Size) / 2;
    public bool Contains(int x, int y) => x >= Left && y >= Top && x < Left + Columns && y < Top + Rows;

    public bool Pick(float u, float v, out int x, out int y)
    {
        x = Left + (int) MathF.Floor((u * 320 - OffsetX) / Size);
        y = Top + (int) MathF.Floor((v * 180 - OffsetY) / Size);
        return Contains(x, y);
    }
}

public sealed class GizmoTopPlan
{
    public const string Terrain = ".o~#g+";
    public const int Limit = 256;
    public sealed record Part(string Name, string Role, string Art, int Cost, int Period, int Input, int Output)
    {
        public bool Controllable;
        public bool Scout;
        public readonly string Event = "work." + Name;
    }

    public struct Cell
    {
        public byte Floor;
        public byte Kind;
        public byte Turn;
        public byte Cargo;
        public int Value;
        internal int Wait;
        internal int Arrived;
        internal int Version;
        internal int Goal;
        internal int MoveAt;
        internal bool Selected;
        internal bool Blocked;
    }

    public readonly List<Part> Parts = new();
    public readonly Dictionary<string, byte> Names = new();
    public readonly List<string> Goods = new();
    public readonly string[] Floors = new string[Terrain.Length];
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int StartX { get; private set; }
    public int StartY { get; private set; }
    public int Zoom { get; private set; } = 1;
    public int Funds { get; private set; }
    public int Fog { get; private set; }
    public bool Squad { get; private set; }
    public bool Construction { get; private set; }
    public Cell[] Cells { get; private set; } = [];
    public int At(int x, int y) => x < 1 || y < 1 || x > Width || y > Height ? -1 : (y - 1) * Width + x - 1;
    public int X(int index) => index % Width + 1;
    public int Y(int index) => index / Width + 1;
    public bool Allowed(int floor, int kind) => floor is not (2 or 3) && (Parts[kind - 1].Role != "miner" || floor == 1);

    public static bool Supports(string text) => text.Split('\n').Any(line => line.Trim() == "theme top");

    public static GizmoTopPlan Read(string[] lines)
    {
        var plan = new GizmoTopPlan();
        var rows = new List<string>();
        var section = 0;
        var line = 0;
        var buildings = 0;
        var cargo = 0;
        GizmoScriptException Error(string id = "format") => new(Math.Max(1, line), Loc.GetString("gizmo-map-error-" + id));
        static bool ValidId(string name) => name.Length is > 0 and <= 20 && name[0] is >= 'a' and <= 'z' &&
            name.All(ch => ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '_');
        int Number(string s, int low, int high) =>
            int.TryParse(s, out var n) && n >= low && n <= high ? n : throw Error("number");
        string Art(string name) => GizmoSpriteCatalog.Find(name)?.Id ?? throw Error("picture");
        foreach (var raw in lines)
        {
            line++;
            var text = raw.Trim();
            if (text == "")
                continue;
            if (text.Length > 200)
                throw Error("size");
            if (section == 0 && text == ":design" || section == 1 && text == "theme top" ||
                section == 2 && text == ":map")
            {
                section++;
                continue;
            }
            if (section == 3 && text == ":units")
            {
                if (rows.Count < 3 || plan.Parts.Count == 0 || plan.Goods.Count == 0)
                    throw Error();
                plan.Width = rows[0].Length;
                plan.Height = rows.Count;
                if (plan.StartX == 0)
                {
                    plan.StartX = (plan.Width + 1) / 2;
                    plan.StartY = (plan.Height + 1) / 2;
                }
                if (plan.At(plan.StartX, plan.StartY) < 0)
                    throw Error("position");
                plan.Cells = new Cell[plan.Width * plan.Height];
                for (var i = 0; i < plan.Cells.Length; i++)
                    plan.Cells[i].Floor = (byte) Terrain.IndexOf(rows[i / plan.Width][i % plan.Width]);
                section = 4;
                continue;
            }
            if (section == 3)
            {
                if (text.Length is < 3 or > 64 || rows.Count >= 64 || rows.Count > 0 && text.Length != rows[0].Length ||
                    text.Any(c => !Terrain.Contains(c)))
                    throw Error("symbol");
                rows.Add(text);
                continue;
            }
            var a = text.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
            if (section == 4)
            {
                if (a.Length != 4)
                    throw Error();
                var at = plan.At(Number(a[1], 1, plan.Width), Number(a[2], 1, plan.Height));
                ref var cell = ref plan.Cells[at];
                if (a[0] == "cargo" && cell.Cargo == 0)
                {
                    if (++cargo > Limit)
                        throw Error("budget");
                    cell.Cargo = (byte) Number(a[3], 1, plan.Goods.Count);
                }
                else if (plan.Names.TryGetValue(a[0], out var kind) && cell.Kind == 0 && plan.Allowed(cell.Floor, kind))
                {
                    if (++buildings > Limit)
                        throw Error("budget");
                    cell.Kind = kind;
                    cell.Turn = (byte) Number(a[3], 0, 3);
                }
                else
                    throw Error("position");
                continue;
            }
            if (section != 2)
                throw Error();
            switch (a[0])
            {
                case "fog" when a.Length == 2 && plan.Fog == 0:
                    plan.Fog = Number(a[1], 1, 8);
                    break;
                case "squad" or "vision" when a.Length is >= 2 and <= 25:
                    var squad = a[0] == "squad";
                    foreach (var name in a.Skip(1))
                    {
                        if (!plan.Names.TryGetValue(name, out var type))
                            throw Error("symbol");
                        var part = plan.Parts[type - 1];
                        if (squad && part.Role != "actor")
                            throw Error("symbol");
                        part.Controllable |= squad;
                        part.Scout = true;
                    }
                    plan.Squad |= squad;
                    break;
                case "construction" when a.Length == 2 && a[1] == "on":
                    plan.Construction = true;
                    break;
                case "cash" when a.Length == 2:
                    plan.Funds = Number(a[1], 0, 999999);
                    break;
                case "camera" when a.Length == 4:
                    plan.StartX = Number(a[1], 1, 64);
                    plan.StartY = Number(a[2], 1, 64);
                    plan.Zoom = Number(a[3], 0, 2);
                    break;
                case "goods" when a.Length is >= 2 and <= 9 && plan.Goods.Count == 0:
                    foreach (var name in a.Skip(1))
                        plan.Goods.Add(Art(name));
                    break;
                case "floor" when a.Length == 3:
                    plan.Floors[Number(a[1], 0, Terrain.Length - 1)] = Art(a[2]);
                    break;
                case "part" when a.Length is 6 or 8 && plan.Parts.Count < 24 && ValidId(a[1]) && a[1] != "cargo":
                    var role = a[2];
                    if (role is not ("miner" or "belt" or "split" or "processor" or "depot" or "source" or "actor" or "decor") ||
                        !plan.Names.TryAdd(a[1], (byte) (plan.Parts.Count + 1)))
                        throw Error("symbol");
                    var input = a.Length == 8 ? Number(a[6], 0, plan.Goods.Count) : 0;
                    var output = a.Length == 8 ? Number(a[7], 0, plan.Goods.Count) : 0;
                    if (role is "miner" or "source" or "processor" && output == 0 || role == "processor" && input == 0)
                        throw Error();
                    plan.Parts.Add(new(a[1], role, Art(a[3]), Number(a[4], 0, 9999), Number(a[5], 1, 600), input, output));
                    break;
                default:
                    throw Error();
            }
        }
        if (section != 4 || plan.Fog > 0 && !plan.Parts.Any(p => p.Scout))
            throw Error();
        return plan;
    }

    public string Write(Cell[] cells, int width, int startX, int startY, int zoom)
    {
        var b = new StringBuilder(":design\ntheme top\n");
        b.Append($"cash {Funds}\ncamera {startX} {startY} {zoom}\n");
        b.Append("goods ").AppendJoin(' ', Goods).Append('\n');
        for (var i = 0; i < Floors.Length; i++)
            if (!string.IsNullOrEmpty(Floors[i]))
                b.Append($"floor {i} {Floors[i]}\n");
        foreach (var p in Parts)
            b.Append($"part {p.Name} {p.Role} {p.Art} {p.Cost} {p.Period} {p.Input} {p.Output}\n");
        if (Squad)
            b.Append("squad ").AppendJoin(' ', Parts.Where(p => p.Controllable).Select(p => p.Name)).Append('\n');
        if (Parts.Any(p => p.Scout && !p.Controllable))
            b.Append("vision ").AppendJoin(' ', Parts.Where(p => p.Scout && !p.Controllable).Select(p => p.Name)).Append('\n');
        if (Construction)
            b.Append("construction on\n");
        if (Fog > 0)
            b.Append($"fog {Fog}\n");
        b.Append(":map");
        for (var i = 0; i < cells.Length; i++)
        {
            if (i % width == 0)
                b.Append('\n');
            b.Append(Terrain[cells[i].Floor]);
        }
        b.Append("\n:units");
        for (var i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            if (c.Kind != 0)
                b.Append($"\n{Parts[c.Kind - 1].Name} {i % width + 1} {i / width + 1} {c.Turn}");
            if (c.Cargo != 0)
                b.Append($"\ncargo {i % width + 1} {i / width + 1} {c.Cargo}");
        }
        return b.ToString();
    }

    public static GizmoTopView View(Cell[] cells, int width, int height, int x, int y, int zoom,
        int funds = 0, byte tool = 1, byte direction = 0, int count = 0, byte[]? sight = null,
        int selected = 0, int targetX = 0, int targetY = 0)
    {
        byte size = zoom switch { 0 => 16, 1 => 20, _ => 32 };
        var cols = 320 / size;
        var rows = 180 / size;
        static int Origin(int center, int span, int length) => span > length ? 1 - (span - length) / 2 :
            Math.Clamp(center - span / 2, 1, length - span + 1);
        var left = Origin(x, cols, width);
        var top = Origin(y, rows, height);
        var tiles = new ushort[cols * rows];
        var k = 0;
        for (var j = top; j < top + rows; j++)
        for (var i = left; i < left + cols; i++, k++)
        {
            if (i < 1 || i > width || j < 1 || j > height)
            {
                tiles[k] = ushort.MaxValue;
                continue;
            }
            var at = (j - 1) * width + i - 1;
            if (sight != null && sight[at] < 7)
            {
                tiles[k] = sight[at] == 0 ? GizmoTopView.Hidden : (ushort) (GizmoTopView.Memory + sight[at] - 1);
                continue;
            }
            var c = cells[at];
            tiles[k] = (ushort) (c.Floor | c.Kind << 3 | c.Turn << 8 | c.Cargo << 10 | (c.Wait > 0 ? 1 << 14 : 0) |
                (c.Selected ? GizmoTopView.Chosen : 0));
        }
        return new(left, top, size, tiles, funds, tool, direction, count, selected, targetX, targetY);
    }
}
