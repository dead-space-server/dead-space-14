// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using System.Numerics;
using Robust.Shared.ContentPack;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public enum GizmoArcadeMap : byte
{
    None, Hangar, Castle, Top
}

[Serializable, NetSerializable]
public readonly record struct GizmoArcadePawn(byte Id, short X, short Y, short Z, byte State, ushort Scale = 100, bool Shield = false);

[Serializable, NetSerializable]
public readonly record struct GizmoStrike(byte Kind, short X, short Y, short Dx, short Dy, short Range, byte Damage, int Born);

[Serializable, NetSerializable]
public sealed record GizmoArcadeFrame(
    GizmoArcadeMap Map, int Tick, float X, float Y, float Angle, float Z, int Sector,
    int Health, int Armor, int Weapon, int Ammo, int Kills, int Secrets, int Score,
    uint Doors, short Lift, short Trap, byte Status, byte Effect,
    byte Hint, byte[] Removed, GizmoArcadePawn[] Pawns, int Revision = 0, bool Letters = false, byte Stage = 0, GizmoScenarioView? Scenario = null,
    GizmoBurst[]? Bursts = null, string Ending = "", GizmoStrike[]? Strikes = null, int Riding = -1,
    GizmoTopView? Top = null);

[Serializable, NetSerializable]
public readonly record struct GizmoBurst(short X, short Y, byte Kind, int Born);

public sealed partial class GizmoArcadeLevel
{
    public sealed class Sector(int id, short floor, short ceiling, string flat, string roof,
        short light, short special, short door, short top, bool hidden)
    {
        public readonly int Id = id;
        public float Floor = floor;
        public float Ceiling = ceiling;
        public readonly string Flat = flat;
        public readonly string Roof = roof;
        public readonly int Light = light;
        public readonly int Special = special;
        public readonly int Door = door;
        public readonly int Top = top;
        public readonly bool Hidden = hidden;
    }

    public readonly record struct Surface(int X, int Y, string Upper, string Lower, string Middle);

    public sealed class Edge(Vector2 start, Vector2 end, Sector a, Sector? b, short flags, short action,
        bool hidden, Surface front, Surface back)
    {
        public readonly Vector2 Start = start;
        public readonly Vector2 End = end;
        public readonly Vector2 Delta = end - start;
        public readonly float Length = Vector2.Distance(start, end);
        public readonly Sector A = a;
        public readonly Sector? B = b;
        public readonly int Flags = flags;
        public readonly int Action = action;
        public readonly bool Hidden = hidden;
        public readonly Surface Front = front;
        public readonly Surface Back = back;
        public readonly Vector2 Low = Vector2.Min(start, end);
        public readonly Vector2 High = Vector2.Max(start, end);

        public Vector2 Nearest(Vector2 p) =>
            Start + Delta * Math.Clamp(Vector2.Dot(p - Start, Delta) / (Length * Length), 0f, 1f);
    }

    public sealed record Prop(Vector2 Point, int Sector, int Height, string Kind, string Texture, int Type, string Task, int Health = 0, string Art = "");

    public GizmoArcadeMap Map { get; private set; }
    public GizmoTopPlan? Top { get; private set; }
    public bool SideView { get; private set; }
    public string PlayerArt { get; private set; } = "";
    public Vector2 Start { get; private set; }
    public float Angle { get; private set; }
    public Sector[] Sectors { get; private set; } = [];
    public Edge[] Edges { get; private set; } = [];
    public Prop[] Props { get; private set; } = [];
    public int Enemies { get; private set; }
    public int Secrets { get; private set; }
    public Vector2 Low { get; private set; }
    public Vector2 High { get; private set; }
    public Sector? Lift { get; private set; }
    public Sector? Trap { get; private set; }
    private Edge[][] _rows = [];
    private Sector?[,]? _grid;

    public static GizmoArcadeMap Identify(string source) => source.Length > 64
        ? GizmoArcadeMap.None
        : source.Trim() switch
        {
            "loadmap \"E1M1\"" => GizmoArcadeMap.Hangar,
            "loadmap \"WL6\"" => GizmoArcadeMap.Castle,
            _ => GizmoArcadeMap.None,
        };

    public static bool Editable(string source)
    {
        var trimmed = source.AsSpan().TrimStart();
        return trimmed.StartsWith(":design", StringComparison.Ordinal) || trimmed.StartsWith(":map", StringComparison.Ordinal) ||
               (trimmed.StartsWith("loadmap \"E1M1\"", StringComparison.Ordinal) || trimmed.StartsWith("loadmap \"WL6\"", StringComparison.Ordinal)) &&
               (source.Contains("\n:hud", StringComparison.Ordinal) || source.Contains("\n:script", StringComparison.Ordinal) ||
                source.Contains("\n:rules", StringComparison.Ordinal) || source.Contains("\n:next", StringComparison.Ordinal));
    }

    public static string Template(GizmoArcadeMap map, IResourceManager resources)
    {
        var path = map switch
        {
            GizmoArcadeMap.Hangar => "/GizmoArcade/hangar.game.txt",
            GizmoArcadeMap.Castle => "/GizmoArcade/castle.game.txt",
            _ => throw new ArgumentOutOfRangeException(nameof(map)),
        };
        using var reader = new StreamReader(resources.ContentFileRead(path));
        var chars = new char[GizmoGameCartridgeComponent.MaxSource + 1];
        var size = reader.ReadBlock(chars, 0, chars.Length);
        if (size == chars.Length)
            throw new InvalidDataException(path);
        return new string(chars, 0, size).Replace("\r", "").TrimEnd();
    }

    public GizmoArcadeLevel(GizmoArcadeMap map, IResourceManager resources)
    {
        Map = map;
        new Builder(this).Read(Template(map, resources), resources);
    }

    public string[] Cells { get; private set; } = [];
    public GizmoScenario? Scenario { get; private set; }
    public string StageId { get; private set; } = "";
    public string Title { get; private set; } = "";
    public byte Stage { get; private set; }
    public GizmoArcadeLevel? Next { get; private set; }

    public GizmoArcadeLevel? At(byte stage)
    {
        var item = this;
        while (item != null && item.Stage < stage)
            item = item.Next;
        return item?.Stage == stage ? item : null;
    }

    private GizmoArcadeLevel()
    {
    }

    public static GizmoArcadeLevel Compile(string text, IResourceManager? resources = null)
    {
        return CompileStages(text, resources);
    }

    private void Index()
    {
        Low = High = Edges[0].Start;
        foreach (var e in Edges)
        {
            Low = Vector2.Min(Low, e.Low);
            High = Vector2.Max(High, e.High);
        }
        _rows = new Edge[(int) (High.Y - Low.Y) / 64 + 1][];
        var nearby = new List<Edge>();
        for (var i = 0; i < _rows.Length; i++)
        {
            var y = Low.Y + i * 64;
            nearby.Clear();
            foreach (var e in Edges)
            {
                if (e.High.Y >= y - 12 && e.Low.Y <= y + 76)
                    nearby.Add(e);
            }
            _rows[i] = nearby.ToArray();
        }
        foreach (var sector in Sectors)
        {
            if (sector.Special == 9 || sector.Hidden)
                Secrets++;
        }
    }

    internal Edge[] Nearby(float y)
    {
        var index = (int) MathF.Floor((y - Low.Y) / 64);
        return (uint) index < _rows.Length ? _rows[index] : Edges;
    }

    public Sector? Locate(Vector2 p)
    {
        if (Top != null)
            return p.X >= 0 && p.X < High.X && p.Y <= 0 && p.Y > Low.Y ? Sectors[0] : null;
        if (_grid != null)
        {
            var x = (int) MathF.Floor(p.X / 64);
            var y = (int) MathF.Floor(-p.Y / 64);
            return (uint) x < _grid.GetLength(0) && (uint) y < _grid.GetLength(1) ? _grid[x, y] : null;
        }
        var near = float.MaxValue;
        Sector? sector = null;
        foreach (var e in Nearby(p.Y))
        {
            if ((e.Start.Y > p.Y) == (e.End.Y > p.Y))
                continue;
            var x = e.Start.X + (p.Y - e.Start.Y) * e.Delta.X / e.Delta.Y;
            if (x < p.X || x >= near)
                continue;
            near = x;
            sector = e.Delta.Y < 0 ? e.A : e.B;
        }
        return sector;
    }

    public void Apply(GizmoArcadeFrame frame)
    {
        foreach (var s in Sectors)
        {
            if (s.Door >= 0)
                s.Ceiling = (frame.Doors & (1u << s.Door)) == 0 ? s.Floor : s.Top;
        }
        if (Trap != null)
            Trap.Floor = frame.Trap;
        if (Lift != null)
            Lift.Floor = frame.Lift;
    }
}
