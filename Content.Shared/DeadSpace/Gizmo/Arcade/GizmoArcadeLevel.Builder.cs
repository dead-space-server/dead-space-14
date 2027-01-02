// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.ContentPack;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeLevel
{
    public static readonly string Example = """
        :design
        theme doom
        tile # wall STARTAN3
        tile P spawn east
        tile I enemy imp 60
        tile 1 floor 16
        :map
        ###############
        #P..W.#..+....X
        #.....D...I...#
        #..B..#..111..#
        ###S###..~~~..#
        #..A..#....E..#
        ###############
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    private sealed partial class Builder(GizmoArcadeLevel level)
    {
        private readonly record struct Tile(string Kind, string Name = "", int Value = 0, int Z = 0);
        private readonly List<Prop> _props = new();
        private readonly Dictionary<char, Tile> _tiles = new();
        private readonly Dictionary<string, string> _paint = new();
        private bool _hangar;
        private bool _spawn;
        private int _line = 1;
        private bool Wolf => level.Map == GizmoArcadeMap.Castle;

        private GizmoScriptException Invalid(string reason) =>
            new(_line, Loc.GetString("gizmo-map-error-" + reason));

        private int Number(string word, int min, int max)
        {
            if (!int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ||
                value < min || value > max)
                throw Invalid("number");
            return value;
        }

        public void Read(string source, IResourceManager? resources, bool preview = false)
        {
            if (source.Length > GizmoGameCartridgeComponent.MaxSource)
                throw Invalid("size");
            foreach (var ch in source)
            {
                if (ch is not ('\t' or '\r' or '\n') && ch is < ' ' or > '~')
                    throw Invalid("symbol");
            }
            var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            if (lines.Length > GizmoProject.MaxLines)
                throw Invalid("size");
            if (lines.Any(l => l.Trim() == "theme top"))
            {
                var top = GizmoTopPlan.Read(lines);
                level.Top = top;
                level.Map = GizmoArcadeMap.Top;
                level.Start = new Vector2(top.StartX * 64 - 32, 32 - top.StartY * 64);
                level.Low = new Vector2(0, -top.Height * 64);
                level.High = new Vector2(top.Width * 64, 0);
                level.Sectors = [new Sector(0, 0, 128, "", "", 255, 0, -1, 128, false)];
                return;
            }
            var mode = "";
            var theme = false;
            var rows = new List<string>();
            var first = 0;
            level.Map = GizmoArcadeMap.Hangar;
            for (var i = 0; i < lines.Length; i++)
            {
                _line = i + 1;
                var text = lines[i].Trim();
                if (text.Length > 200)
                    throw Invalid("size");
                if (text.Length == 0)
                    continue;
                if (mode == "map")
                {
                    if (text.Length is < 3 or > 64 || rows.Count == 64 || rows.Count > 0 && rows[0].Length != text.Length)
                        throw Invalid("size");
                    if (rows.Count == 0)
                        first = _line;
                    if (_line != first + rows.Count)
                        throw Invalid("size");
                    rows.Add(text);
                    continue;
                }
                var args = text.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
                if (mode == "rooms")
                {
                    if (text == ":objects")
                    {
                        JoinRooms();
                        mode = "objects";
                    }
                    else
                        ReadRoom(args);
                    continue;
                }
                if (mode == "objects")
                {
                    Place(args);
                    continue;
                }
                if (text == ":design" && mode == "")
                    mode = "design";
                else if (text == ":map" && !_hangar)
                    mode = "map";
                else if (mode != "design")
                    throw Invalid("format");
                else if (args is ["theme", "doom" or "wolf" or "side"] && !theme && _tiles.Count == 0 && !_hangar)
                {
                    theme = true;
                    level.SideView = args[1] == "side";
                    if (args[1] == "wolf")
                        level.Map = GizmoArcadeMap.Castle;
                }
                else if (text == ":rooms" && !level.SideView && !Wolf && !_hangar && _tiles.Count == 0)
                    mode = "rooms";
                else if (text == "base E1M1" && !level.SideView && !Wolf && !_hangar && _tiles.Count == 0)
                    _hangar = true;
                else if (level.SideView && args is ["skin", "player", var player] && level.PlayerArt == "")
                    level.PlayerArt = Art(player);
                else if (args is ["skin", var kind, var id] && _skins.Count < 16 && SkinKind(kind) &&
                         _skins.TryAdd(kind, Art(id)))
                    continue;
                else if (_hangar && EditGeometry(args))
                    continue;
                else if (_hangar && args is ["paint", var old, var replacement] && Wall(old) && Wall(replacement) &&
                         _paint.TryAdd(old, replacement))
                    continue;
                else if (text == ":objects" && _hangar)
                {
                    Geometry(resources ?? IoCManager.Resolve<IResourceManager>());
                    mode = "objects";
                }
                else if (!_hangar && args.Length is >= 3 and <= 6 && args[0] == "tile" && _tiles.Count < 48)
                {
                    var symbol = args[1].Trim('"');
                    if (symbol.Length != 1 || symbol[0] is ':' or '"' || !_tiles.TryAdd(symbol[0], Define(args)))
                        throw Invalid("symbol");
                }
                else
                    throw Invalid("format");
            }
            if (mode == "map" && rows.Count >= 3)
                Grid(rows, first);
            else if (mode != "objects")
                throw Invalid("format");
            if (preview)
                return;
            if (!_spawn)
                throw Invalid("start");
            if (_rooms.Count > 0)
                RoomRoute();
            level.Props = _props.ToArray();
        }

        private bool Wall(string name) => Wolf
            ? name is "W1" or "W2" or "W3" or "W4" or "W5" or "W6" or "W7" or "W8" or "W9" or "W10" or "W11" or "W12" or "panel" or "iron" or "lift" or "jamb"
            : WallMaterials.Contains(name);

        private Tile Define(string[] a)
        {
            var name = a.Length >= 4 ? a[3].Trim('"') : "";
            return a[2] switch
            {
                "wall" or "door" or "secret" or "exit" when a.Length == 4 && Wall(name) => new(a[2], name),
                "spawn" when a.Length == 4 => new("spawn", "", name switch
                {
                    "north" => 90, "south" => -90, "west" => 180, "east" => 0, _ => throw Invalid("format"),
                }),
                "floor" when a.Length == 4 => new("floor", "", Number(name, -64, 64)),
                "decor" when a.Length is 4 or 5 => new("decor", Art(a[3]), a.Length == 5 ? Number(a[4], 4, 64) : FigureHeight(name, 32)),
                "enemy" when (a.Length is 4 or 5 || !Wolf && a.Length == 6) && (name == "guard" || (Wolf ? name is "elite" or "dog" : name == "imp")) =>
                    new("enemy", name, a.Length >= 5 ? Number(a[4], 1, 500) : 0, a.Length == 6 ? Number(a[5], -64, 64) : 0),
                "item" when a.Length == 4 && (Wolf ? name is "medkit" or "food" or "ammo" or "gun" or "gold" :
                    name is "medkit" or "armor" or "ammo" or "shells" or "shotgun" or "barrel" or "chaingun" or "rocket") =>
                    new("item", name),
                "acid" when !Wolf && a.Length == 3 => new("acid"),
                _ => throw Invalid("format"),
            };
        }

        private void Spawn(Vector2 pos, int angle)
        {
            if (_spawn)
                throw Invalid("start");
            _spawn = true;
            level.Start = pos;
            level.Angle = angle * (MathF.PI / 180);
        }

        private static int FigureHeight(string art, int fallback) =>
            GizmoSpriteCatalog.Find(art) is { Crew: >= 0 } ? 54 : fallback;

        private void Add(Prop prop, string kind)
        {
            if (_props.Count >= 192 || prop.Kind == "enemy" && ++level.Enemies > 24)
                throw Invalid("budget");
            if (_skins.TryGetValue(kind, out var art))
                prop = prop with { Art = art };
            _props.Add(prop);
        }

        private Prop Doom(string kind, Vector2 p, int sector, int hp = 0) => kind switch
        {
            "guard" or "imp" => new(p, sector, 54, "enemy", kind == "guard" ? "troop" : kind, 0, "", hp),
            "chaingun" => new(p, sector, 20, "pick", "MGUNA0", 2002, ""),
            "rocket" => new(p, sector, 20, "pick", "LAUNA0", 2003, ""),
            "column" => new(p, sector, 128, "prop", "ELECA0", 48, ""),
            "lamp" => new(p, sector, 48, "prop", "COLUA0", 2028, ""),
            "bluearmor" => new(p, sector, 17, "pick", "ARM2A0", 2019, ""),
            "medkit" => new(p, sector, 19, "pick", "MEDIA0", 2012, ""),
            "clip" => new(p, sector, 11, "pick", "CLIPA0", 2007, ""),
            "healthbonus" => new(p, sector, 18, "pick", "BON1A0", 2014, ""),
            "armorbonus" => new(p, sector, 15, "pick", "BON2A0", 2015, ""),
            "barrel" => new(p, sector, 32, "barrel", "BAR1A0", 2035, ""),
            "shells" => new(p, sector, 7, "pick", "SHELA0", 2008, ""),
            "candle" => new(p, sector, 15, "prop", "CANDA0", 35, ""),
            "stim" => new(p, sector, 15, "pick", "STIMA0", 2011, ""),
            "shellbox" => new(p, sector, 12, "pick", "SBOXA0", 2049, ""),
            "ammo" => new(p, sector, 16, "pick", "AMMOA0", 2048, ""),
            "armor" => new(p, sector, 17, "pick", "ARM1A0", 2018, ""),
            "shotgun" => new(p, sector, 12, "pick", "SHOTA0", 2001, ""),
            "gibs" => new(p, sector, 22, "prop", "PLAYW0", 10, ""),
            "corpse" => new(p, sector, 14, "prop", "PLAYN0", 15, ""),
            "blood" => new(p, sector, 10, "prop", "POL5A0", 24, ""),
            "deadguard" => new(p, sector, 17, "prop", "POSSL0", 12, ""),
            _ => throw Invalid("symbol"),
        };

        private void Place(string[] words)
        {
            if (words.Length is < 3 or > 4)
                throw Invalid("format");
            var p = new Vector2(Number(words[1], -8192, 8192), Number(words[2], -8192, 8192));
            if (level.Locate(p) is not { } sector || sector.Door >= 0)
                throw Invalid("position");
            if (words[0] == "start" && words.Length == 4)
            {
                if (sector.Ceiling - sector.Floor < 54)
                    throw Invalid("position");
                foreach (var edge in level.Nearby(p.Y))
                {
                    if ((edge.B == null || (edge.Flags & 1) != 0) && Vector2.DistanceSquared(p, edge.Nearest(p)) < 144)
                        throw Invalid("position");
                }
                Spawn(p, Number(words[3], -360, 360));
                return;
            }
            if (words.Length == 4 && words[0] == "decor")
            {
                var art = Art(words[3]);
                Add(new Prop(p, sector.Id, FigureHeight(art, 32), "decor", "", 0, "", Art: art), "");
                return;
            }
            if (words.Length == 4 && words[0] is not ("guard" or "imp"))
                throw Invalid("format");
            Add(Doom(words[0], p, sector.Id, words.Length == 4 ? Number(words[3], 1, 500) : 0), words[0]);
        }

        private void Geometry(IResourceManager resources)
        {
            using var reader = new StreamReader(resources.ContentFileRead("/GizmoArcade/hangar.txt"));
            string[] Read(int count)
            {
                var row = reader.ReadLine()?.Split(' ');
                return row?.Length == count ? row : throw new InvalidDataException();
            }
            static short N(string word) => short.Parse(word, CultureInfo.InvariantCulture);
            string Texture(string word) => _paint.GetValueOrDefault(word, word);
            Surface Side(string[] a, int i) => new(N(a[i]), N(a[i + 1]), Texture(a[i + 2]), Texture(a[i + 3]), Texture(a[i + 4]));
            var sectors = level.Sectors = new Sector[Number(Read(2)[1], 71, 128)];
            for (var i = 0; i < sectors.Length; i++)
            {
                var a = Read(9);
                if (_sectors.TryGetValue(i, out var edit))
                {
                    if (N(a[6]) >= 0 || i is 59 or 70)
                        throw Invalid("geometry");
                    sectors[i] = new Sector(i, edit.Floor, edit.Ceiling, a[2], a[3], edit.Light, N(a[5]), -1, 0, a[8] == "1");
                }
                else
                    sectors[i] = new Sector(i, N(a[0]), N(a[1]), a[2], a[3], N(a[4]), N(a[5]), N(a[6]), N(a[7]), a[8] == "1");
            }
            level.Lift = sectors[70];
            level.Trap = sectors[59];
            var edges = level.Edges = new Edge[Number(Read(2)[1], 1, 1024)];
            for (var i = 0; i < edges.Length; i++)
            {
                var a = Read(19);
                edges[i] = new Edge(new Vector2(N(a[0]), N(a[1])), new Vector2(N(a[2]), N(a[3])),
                    sectors[N(a[4])], a[5] == "-1" ? null : sectors[N(a[5])], N(a[6]), N(a[7]),
                    a[8] == "1", Side(a, 9), Side(a, 14));
            }
            MoveVertices(edges);
            level.Index();
        }
    }
}
