// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.ResourceManagement;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoMapDraft
{
    private readonly List<string> _header = new();
    private readonly List<string> _suffix = new();
    public readonly Dictionary<int, string> Layer = new();
    public readonly Dictionary<int, string> Lamps = new();
    public readonly Dictionary<char, GizmoSpriteCatalog.Entry> Tiles = new();
    public readonly Dictionary<int, GizmoSpriteCatalog.Entry> Pictures = new();
    public readonly List<(int X, int Y, int Width, int Height)> Zones = new();
    public char[][] Rows = [];
    public int Width => Rows[0].Length;
    public int Height => Rows.Length;
    public string Theme = "doom";
    public string Source => string.Join("\n", _header.Concat(Rows.Select(row => new string(row))).Concat(_suffix));

    public static bool TryRead(string source, out GizmoMapDraft draft)
    {
        draft = new GizmoMapDraft();
        if (source.Length > GizmoGameCartridgeComponent.MaxSource)
            return false;
        var lines = source.Trim().Replace("\r", "").Split('\n');
        var map = Array.FindIndex(lines, line => line.Trim() == ":map");
        if (map < 0 || lines.Length > GizmoProject.MaxLines || lines.Any(line => line.Trim() == ":next"))
            return false;
        draft._header.AddRange(lines.Take(map + 1));
        foreach (var line in draft._header)
        {
            var header = line.Trim();
            if (!header.StartsWith("theme ", StringComparison.Ordinal))
                continue;
            var theme = header[6..].Trim();
            if (theme is not ("doom" or "wolf" or "side"))
                return false;
            draft.Theme = theme;
        }
        var rows = new List<char[]>();
        for (var i = map + 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith(':'))
            {
                draft._suffix.AddRange(lines.Skip(i));
                break;
            }
            if (line == "" && rows.Count != 0)
                continue;
            if (line.Length is < 3 or > 64 || rows.Count == 64 || rows.Count != 0 && rows[0].Length != line.Length)
                return false;
            rows.Add(line.ToCharArray());
        }
        if (rows.Count < 3)
            return false;
        draft.Rows = rows.ToArray();
        draft.Refresh();
        return true;
    }

    private void Refresh()
    {
        Tiles.Clear();
        foreach (var (symbol, id) in new (char, string)[]
                 {
                     ('P', "crew_engineer"), ('E', "crew_security"), ('W', "enforcer"), ('B', "toxicbarrel"),
                     ('A', "magazine"), ('+', "medkit"), ('D', "airlock"), ('$', "gold"),
                 })
        {
            if (GizmoSpriteCatalog.Find(id) is { } image)
                Tiles[symbol] = image;
        }
        foreach (var row in _header)
        {
            var words = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words is ["skin", var key, var art] && GizmoSpriteCatalog.Find(art) is { } sprite)
            {
                var cell = key switch
                {
                    "player" => 'P', "guard" => 'E', "barrel" => 'B', "medkit" => '+', "ammo" => 'A', _ => default,
                };
                if (cell != default)
                    Tiles[cell] = sprite;
            }
        }
        Layer.Clear();
        Lamps.Clear();
        Pictures.Clear();
        Zones.Clear();
        var inRules = false;
        foreach (var line in _suffix)
        {
            var p = line.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0)
                continue;
            if (p[0].StartsWith(':'))
                inRules = p[0] == ":rules";
            if (inRules && p.Length >= 4 && p[0] is "put" or "door" or "zone" or "wall" or "lamp" &&
                int.TryParse(p[2], out var x) && int.TryParse(p[3], out var y) &&
                x > 0 && x <= Width && y > 0 && y <= Height)
            {
                var cell = (y - 1) * Width + x - 1;
                if (p[0] == "lamp")
                {
                    Lamps[cell] = p[1];
                    continue;
                }
                Layer[cell] = p[1];
                if (p[0] == "put" && p.Length >= 6 && GizmoSpriteCatalog.Find(p[5].Trim('"')) is { } entry)
                    Pictures[cell] = entry;
                if (p[0] == "zone" && p.Length == 6 && int.TryParse(p[4], out var w) && int.TryParse(p[5], out var h) &&
                    w > 0 && h > 0 && w <= Width - x + 1 && h <= Height - y + 1)
                    Zones.Add((x - 1, y - 1, w, h));
            }
        }
    }

    public void Rule(string text, string? replace = null)
    {
        var index = _suffix.FindIndex(l => l.Trim() == ":rules");
        if (index < 0)
        {
            _suffix.Insert(0, ":rules");
            index = 0;
        }
        var end = index + 1;
        var previous = -1;
        while (end < _suffix.Count && !_suffix[end].TrimStart().StartsWith(':'))
        {
            var args = _suffix[end].Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
            if (replace != null && args.Length >= 2 && args[1] == replace && args[0] is "put" or "door" or "zone" or "wall" or "lamp")
            {
                previous = end;
                _suffix.RemoveAt(end);
                continue;
            }
            end++;
        }
        if (text != "")
            _suffix.Insert(previous < 0 ? end : previous, text);
        Refresh();
    }

    public void Define(string key, string value)
    {
        if (_header.Count == 1)
            _header.Insert(0, ":design");
        _header.RemoveAll(s => s.TrimStart().StartsWith(key + " ", StringComparison.Ordinal));
        _header.Insert(_header.Count - 1, key + " " + value);
    }

    public char Paint(int x, int y, char tile, string tool, int fromX, int fromY)
    {
        var old = Rows[y][x];
        if (tool == "pick")
            return old;
        if (tile == 'P')
        {
            foreach (var row in Rows)
            for (var i = 0; i < row.Length; i++)
            {
                if (row[i] == 'P')
                    row[i] = '.';
            }
            Rows[y][x] = tile;
        }
        else if (tool == "fill" && tile != old)
        {
            var q = new Queue<(int X, int Y)>();
            q.Enqueue((x, y));
            while (q.TryDequeue(out var t))
            {
                if ((uint) t.X >= Width || (uint) t.Y >= Height || Rows[t.Y][t.X] != old)
                    continue;
                Rows[t.Y][t.X] = tile;
                q.Enqueue((t.X + 1, t.Y));
                q.Enqueue((t.X - 1, t.Y));
                q.Enqueue((t.X, t.Y + 1));
                q.Enqueue((t.X, t.Y - 1));
            }
        }
        else if (tool == "rect")
        {
            for (var i = Math.Min(x, fromX); i <= Math.Max(x, fromX); i++)
                Rows[y][i] = Rows[fromY][i] = tile;
            for (var i = Math.Min(y, fromY); i <= Math.Max(y, fromY); i++)
                Rows[i][x] = Rows[i][fromX] = tile;
        }
        else
            Rows[y][x] = tile;
        return tile;
    }

    public static string Blank(int width, int height, string theme)
    {
        var lines = new List<string> { ":design", "theme " + theme, "tile P spawn east", ":map" };
        for (var i = 0; i < height; i++)
        {
            var row = new string(i == 0 || i == height - 1 ? '#' : '.', width).ToCharArray();
            row[0] = '#';
            row[^1] = i == height - 2 ? 'X' : '#';
            if (i == (theme == "side" ? height - 2 : 1))
                row[1] = 'P';
            lines.Add(new string(row));
        }
        return string.Join("\n", lines);
    }
}

internal sealed class GizmoMapCanvas : Control
{
    private static readonly Color Ink = Color.FromHex("#111d28");
    private static readonly Color Green = Color.FromHex("#75edb4");
    private static readonly Color Wall = Color.FromHex("#496378");
    private static readonly Color Alert = Color.FromHex("#ff8a75");
    private static readonly Color Gold = Color.FromHex("#f0bb62");
    private readonly Dictionary<string, Texture?> _icons = new();
    public GizmoMapDraft Map = default!;
    public Action<string>? Applied;
    public Action<int, int, bool>? Place;
    public Action<char>? Picked;
    public Action<int, int>? Point;
    public char Brush = '#';
    public string Tool = "pen";
    public bool Objects;
    public bool Labels;
    internal bool ShowObjects = true;
    internal bool ShowZones = true;
    public readonly List<int> Route = new();
    private int _zoom = 1;
    private Vector2 _pan;
    private Vector2? _drag;
    private (int X, int Y)? _start;
    private (int X, int Y) _cursor = (-1, -1);
    private string? _before;
    private char _tile;
    private int ScalePx => Math.Max(3, (int) MathF.Min(PixelSize.X / (float) Map.Width, PixelSize.Y / (float) Map.Height)) * _zoom;
    private Vector2 Origin => (new Vector2(PixelSize.X, PixelSize.Y) - new Vector2(Map.Width, Map.Height) * ScalePx) / 2 + _pan;

    public GizmoMapCanvas()
    {
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        HorizontalExpand = VerticalExpand = true;
    }

    public void Zoom(int change)
    {
        _zoom = change == 0 ? 1 : Math.Clamp(_zoom + change, 1, 6);
        if (_zoom == 1)
            _pan = Vector2.Zero;
    }

    private (int X, int Y) Cell(Vector2 at)
    {
        var p = (at - Origin) / ScalePx;
        return ((int) MathF.Floor(p.X), (int) MathF.Floor(p.Y));
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        Vector2 mouse = args.RelativePixelPosition;
        var world = (mouse - Origin) / ScalePx;
        Zoom(Math.Sign(args.Delta.Y));
        if (_zoom > 1)
        {
            var reach = new Vector2(Map.Width, Map.Height) * ScalePx / 2;
            _pan = Vector2.Clamp(_pan + mouse - Origin - world * ScalePx, -reach, reach);
        }
        args.Handle();
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;
        args.Handle();
        var p = Cell(args.RelativePixelPosition);
        if (Tool == "pan")
        {
            _drag = args.RelativePixelPosition;
            return;
        }
        if ((uint) p.X >= Map.Width || (uint) p.Y >= Map.Height)
            return;
        var erase = args.Function == EngineKeyFunctions.UIRightClick;
        if (Tool == "test" || Objects)
        {
            Place?.Invoke(p.X + 1, p.Y + 1, erase);
            return;
        }
        if (Tool == "pick")
        {
            Picked?.Invoke(Map.Rows[p.Y][p.X]);
            return;
        }
        _tile = erase ? '.' : Brush;
        _before = Map.Source;
        _start = _cursor = p;
        if (Tool != "rect")
            Map.Paint(p.X, p.Y, _tile, Tool, p.X, p.Y);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        Vector2 mouse = args.RelativePixelPosition;
        if (_drag is { } pos)
        {
            var reach = new Vector2(Map.Width, Map.Height) * ScalePx / 2;
            _pan = Vector2.Clamp(_pan + mouse - pos, -reach, reach);
            _drag = mouse;
            return;
        }
        var p = Cell(mouse);
        if (p == _cursor || (uint) p.X >= Map.Width || (uint) p.Y >= Map.Height)
            return;
        if (_start != null && Tool == "pen")
        {
            var n = Math.Max(Math.Abs(p.X - _cursor.X), Math.Abs(p.Y - _cursor.Y));
            for (var i = 1; i <= n; i++)
                Map.Paint(_cursor.X + (p.X - _cursor.X) * i / n, _cursor.Y + (p.Y - _cursor.Y) * i / n, _tile, Tool, 0, 0);
        }
        _cursor = p;
        Point?.Invoke(p.X, p.Y);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;
        _drag = null;
        if (_start is { } start && _before != null)
        {
            if (Tool == "rect")
                Map.Paint(_cursor.X, _cursor.Y, _tile, Tool, start.X, start.Y);
            _start = null;
            Applied?.Invoke(_before);
            _before = null;
        }
    }

    private Texture? Picture(GizmoSpriteCatalog.Entry entry)
    {
        if (_icons.TryGetValue(entry.Id, out var cached))
            return cached;
        if (entry.Crew >= 0)
            return _icons[entry.Id] = GizmoCrewSprites.Icon(entry);
        var rsi = entry.Picture;
        var resources = IoCManager.Resolve<IResourceCache>();
        return _icons[entry.Id] =
            resources.TryGetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / rsi.RsiPath, out var resource) &&
            resource.RSI.TryGetState(rsi.RsiState, out var state) ? state.Frame0 : null;
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        var size = ScalePx;
        var origin = Origin;
        var font = PdaArcadeArt.Font(size < 18 ? 8 : 12);
        var extent = new Vector2(size - 1);
        h.DrawRect(new UIBox2(0, 0, PixelSize.X, PixelSize.Y), Color.FromHex("#081018"));
        for (var y = 0; y < Map.Height; y++)
        for (var x = 0; x < Map.Width; x++)
        {
            var a = origin + new Vector2(x, y) * size;
            if (a.X < -size || a.Y < -size || a.X >= PixelSize.X || a.Y >= PixelSize.Y)
                continue;
            var ch = Map.Rows[y][x];
            var col = ch switch
            {
                '#' => Wall,
                'D' or 'S' => Gold,
                'E' or 'I' or 'F' or 'K' => Alert,
                'X' or 'P' => Green,
                '~' => Color.Olive,
                '=' => Color.LightSkyBlue,
                '^' => Color.LightGreen,
                '$' => Gold,
                'B' => Alert,
                '.' => Ink,
                _ => Color.SlateGray,
            };
            var box = new UIBox2(a, a + extent);
            h.DrawRect(box, col);
            if (ch == '#' && size >= 12)
            {
                h.DrawLine(a + new Vector2(1, 1), a + new Vector2(size - 2, 1), Color.LightSlateGray);
                h.DrawRect(new UIBox2(a + extent * 0.18f, a + extent * 0.82f), Ink.WithAlpha(0.35f));
            }
            if (!Labels && size >= 14 && Map.Tiles.TryGetValue(ch, out var tile) && Picture(tile) is { } icon)
            {
                h.DrawRect(box, Ink);
                h.DrawTextureRect(icon, new UIBox2(a, a + extent));
                h.DrawRect(new UIBox2(a, a + new Vector2(size - 1, 2)), col);
            }
            else if (!Labels && ch == '=' && size >= 10)
            {
                h.DrawRect(box, Ink);
                h.DrawRect(new UIBox2(a, a + new Vector2(size - 1, 3)), Color.LightSkyBlue);
                for (var j = 0; j < 3; j++)
                {
                    var x0 = a.X + j * size / 3;
                    h.DrawRect(new UIBox2(x0, a.Y + 4, x0 + size / 5, a.Y + 6), Gold);
                }
            }
            else if (size >= 12 && (Labels || ch is not ('.' or '#')))
                h.DrawString(font, a + new Vector2(size / 2f - 4, size / 2f - (size < 18 ? 5 : 8)), ch.ToString(),
                    ch == '.' || ch == '#' ? Color.White : Color.Black);
            if (ShowObjects && size >= 14 && Map.Pictures.TryGetValue(y * Map.Width + x, out var item) && Picture(item) is { } picture)
                h.DrawTextureRect(picture, new UIBox2(a + extent * 0.06f, a + extent * 0.94f));
            if (ShowObjects && Map.Layer.ContainsKey(y * Map.Width + x))
                h.DrawCircle(a + extent * 0.23f, Math.Max(2, size * 0.14f), Color.Cyan);
            if (ShowObjects && Map.Lamps.ContainsKey(y * Map.Width + x))
                h.DrawCircle(a + extent * new Vector2(0.74f, 0.23f), Math.Max(2, size * 0.14f), Gold);
            if (_cursor == (x, y) || ch == Brush && Tool == "pick" && size >= 20)
                h.DrawRect(box, Color.White, false);
        }

        if (ShowZones)
        {
            foreach (var zone in Map.Zones)
            {
                var a = origin + new Vector2(zone.X, zone.Y) * size;
                var b = a + new Vector2(zone.Width, zone.Height) * size;
                h.DrawRect(new UIBox2(a, b), Color.Cyan.WithAlpha(0.08f));
                h.DrawRect(new UIBox2(a, b), Color.Cyan.WithAlpha(0.55f), false);
            }
        }
        if (Tool == "rect" && _start is { } p)
        {
            var a = origin + new Vector2(p.X, p.Y) * size;
            var b = origin + new Vector2(_cursor.X, _cursor.Y) * size;
            h.DrawRect(new UIBox2(Vector2.Min(a, b), Vector2.Max(a, b) + extent), Gold, false);
        }
        Vector2 Mid(int index) => origin + new Vector2(index % Map.Width + 0.5f, index / Map.Width + 0.5f) * size;
        for (var i = 1; i < Route.Count; i++)
            h.DrawLine(Mid(Route[i - 1]), Mid(Route[i]), Green.WithAlpha(0.8f));
    }

    public void TraceRoute(GizmoArcadeLevel level)
    {
        Route.Clear();
        var w = Map.Width;
        var count = w * Map.Height;
        var prev = new int[count];
        Array.Fill(prev, -1);
        var root = (int) (level.Start.X / 64) + (int) (-level.Start.Y / 64) * w;
        var todo = new Queue<int>();
        prev[root] = root;
        todo.Enqueue(root);
        Vector2 Center(int id) => new((id % w + 0.5f) * 64, -(id / w + 0.5f) * 64);
        var sides = new[] { -w, 1, w, -1 };
        while (todo.TryDequeue(out var node))
        {
            var sector = level.Locate(Center(node))!;
            foreach (var delta in sides)
            {
                var j = node + delta;
                if ((uint) j >= count || prev[j] >= 0)
                    continue;
                if (sector.Door < 0 && Map.Rows[j / w][j % w] == 'X')
                {
                    Route.Add(j);
                    while (node != root)
                    {
                        Route.Add(node);
                        node = prev[node];
                    }
                    Route.Add(root);
                    return;
                }
                if (level.Locate(Center(j)) is not { } next || next.Floor - sector.Floor > 24)
                    continue;
                prev[j] = node;
                todo.Enqueue(j);
            }
        }
    }
}
