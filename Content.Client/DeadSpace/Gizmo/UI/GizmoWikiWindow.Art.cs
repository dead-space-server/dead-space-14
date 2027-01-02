// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiWindow
{
    private sealed class Symbol : Control
    {
        private readonly string[] _rows;
        private readonly Color _ink;

        public Symbol(string name, Color ink, int size = 18)
        {
            _ink = ink;
            SetSize = new Vector2(size);
            VerticalAlignment = VAlignment.Center;
            MouseFilter = MouseFilterMode.Ignore;
            _rows = (name switch
            {
                "home" => "....#..../...###.../..##.##../.##...##./##.....##/.#.....#./.#.###.#./.#.#.#.#./.###.###.",
                "hardware" => "........./.#..#..#./#########/#.......#/#.##.##.#/#.......#/#########/.#..#..#./.........",
                "terminal" => "#########/#.......#/#.#.....#/#..#....#/#...#...#/#..#....#/#.#..##.#/#.......#/#########",
                "vim" => ".......#./......#.#/.....#.#./....#.#../...#.#.../..#.#..../.#.#....#/.##....#./......###",
                "script" => ".....#.../.....#.../..#..#.#./.#..#...#/#...#...#/.#..#..#./..#.#.#../...#...../...#.....",
                "ui" => "#########/#.......#/#########/#..#....#/#..#....#/#..#....#/#..#....#/#########/.........",
                "network" => "..#####../.#.....#./#.......#/...###.../..#...#../.#.....#./....#..../...###.../....#....",
                "robots" => "....#..../....#..../.#######./.#.....#./##.#.#.##/##.....##/.#.###.#./.#######./..#...#..",
                "games" => "........./........./.#######./#.......#/#.#...#.#/####...##/#.#.###.#/#..#...##/.##......",
                "hub" => "....#..../...###.../..#####../.#..#..#./#..###..#/#.#...#.#/.#..#..#./..##.##../....#....",
                "parts" => "..#.#.#../.#######./##.....##/.#.###.#./##.#.#.##/.#.###.#./##.....##/.#######./..#.#.#..",
                "widgets" => "####.####/#..#.#..#/#..#.#..#/####.####/........./####.####/#..#.#..#/#..#.#..#/####.####",
                "functions" => "....###../...#...../...#...../.#####.../...#...#./..#...#.#/..#....#./..#...#.#/##.......",
                "samples" => ".#######./.#.....#./.#####.#./.#.....#./.####..#./.#.....#./.#####.#./.#.....#./.#######.",
                "lessons" => "........./###...###/#..#.#..#/#...#...#/#...#...#/#...#...#/#...#...#/###.#.###/...###...",
                "search" => "..###..../.#...#.../#.....#../#.....#../#.....#../.#...#.../..###.#../.......#./........#",
                "back" => "....#..../...#...../..#....../.#......./#########/.#......./..#....../...#...../....#....",
                "next" => "....#..../.....#.../......#../.......#./#########/.......#./......#../.....#.../....#....",
                "open" => "...######/.......##/......#.#/.....#..#/#...#...#/#..#....#/#......../#......../######...",
                "more" => "........./...#...../....#..../.....#.../......#../.....#.../....#..../...#...../.........",
                "clear" => "........./.#.....#./..#...#../...#.#.../....#..../...#.#.../..#...#../.#.....#./.........",
                "copy" => "..#######/..#.....#/#####...#/#...#...#/#...#...#/#...#####/#...#..../#...#..../#####....",
                "saved" => ".#######./.#######./.#######./.#######./.#######./.#######./.###.###./.##...##./.#.....#.",
                "save" => ".#######./.#.....#./.#.....#./.#.....#./.#.....#./.#..#..#./.#.#.#.#./.##...##./.#.....#.",
                "check" => "........./........./........#/.......#./#.....#../.#...#.../..#.#..../...#...../.........",
                _ => "........./........./........./........./........./........./........./........./.........",
            }).Split('/');
        }

        protected override void Draw(DrawingHandleScreen h)
        {
            var step = PixelSize.X / 9f;
            for (var y = 0; y < 9; y++)
            for (var x = 0; x < 9; x++)
            {
                if (_rows[y][x] == '#')
                    h.DrawRect(new UIBox2(MathF.Round(x * step), MathF.Round(y * step),
                        MathF.Round((x + 1) * step), MathF.Round((y + 1) * step)), _ink);
            }
        }
    }

    private sealed class Illustration : Control
    {
        private readonly string _name;
        private readonly Color _accent;
        private readonly List<Texture> _sprites = [];
        private bool _ready;

        public Illustration(string name, int size, Color accent)
        {
            _name = name;
            _accent = accent;
            SetSize = new Vector2(size);
            RectClipContent = true;
            MouseFilter = MouseFilterMode.Ignore;
            VerticalAlignment = VAlignment.Center;
        }

        private void Load()
        {
            var paths = _name switch
            {
                "hero" => "robot/robot faces/robot-happy",
                "controller" => "cases/controller",
                "panel" => "terminal/base terminal/screen",
                "game" => "arcade_terminal/deck arcade_terminal/screen",
                "first" or "wiring" => "boards/board16-soldered",
                "solder" => "soldering_iron/icon",
                "flash" => "workbench/base workbench/unlit",
                "case" => "cases/handheld",
                "delay" => "parts/light",
                "video" => "parts/camera",
                "wifi" => "parts/wireless",
                _ => "parts/" + _name,
            };
            var cache = IoCManager.Resolve<IResourceCache>();
            foreach (var path in paths.Split(' '))
            {
                var parts = path.Split('/');
                if (cache.TryGetResource<RSIResource>($"/Textures/_DeadSpace/Objects/Gizmo/{parts[0]}.rsi", out var resource) &&
                    resource.RSI.TryGetState(parts[1], out var state))
                    _sprites.Add(state.Frame0);
            }
            _ready = true;
        }

        protected override void Draw(DrawingHandleScreen h)
        {
            if (!_ready)
                Load();
            var center = new Vector2(PixelSize.X / 2, PixelSize.Y / 2);
            var extent = PixelSize.X;
            if (_name == "hero")
            {
                Blueprint(h);
                extent = Math.Min(PixelSize.X, (int) (PixelSize.Y * 0.84f));
                if (PixelSize.X >= PixelSize.Y * 1.94f)
                    center.X = PixelSize.X - PixelSize.Y * 0.53f;
                center.Y += 3 * UIScale;
            }
            else if (_name is "panel" or "controller" or "game")
            {
                if (_name == "controller")
                    extent = (int) (extent * 1.6f);
                else
                    extent = (int) (extent * 0.8f);
            }
            else
                extent = (int) (extent * 1.6f);

            center = new Vector2(MathF.Round(center.X), MathF.Round(center.Y));
            foreach (var sprite in _sprites)
            {
                var scale = Math.Max(1, (int) MathF.Round((float) extent / Math.Max(sprite.Width, sprite.Height)));
                var half = new Vector2(sprite.Width, sprite.Height) * scale / 2;
                h.DrawTextureRect(sprite, new UIBox2(center - half, center + half));
            }
        }

        private void Blueprint(DrawingHandleScreen h)
        {
            var w = PixelSize.X;
            var height = PixelSize.Y;
            if (w < height * 1.94f)
                return;
            var origin = new Vector2(w - height * 2.03f, height * 0.09f);
            var scale = height / 56f;
            Vector2 Point(float x, float y) => new(MathF.Round(origin.X + x * scale), MathF.Round(origin.Y + y * scale));
            void Rect(float x, float y, float width, float size, Color color) =>
                h.DrawRect(new UIBox2(Point(x, y), Point(x + width, y + size)), color);
            var grid = Accent.WithAlpha(0.13f);
            for (var i = 0; i < 17; i++)
            for (var j = 0; j < 9; j++)
                Rect(i * 7, j * 7 - 3, 0.6f, 0.6f, grid);

            var trace = Accent.WithAlpha(0.34f);
            for (var i = 0; i < 3; i++)
            {
                Rect(48 + i * 5, 6 - i * 1.5f, 16, 0.5f, trace);
                Rect(48 + i * 5, 6 - i * 1.5f, 0.5f, 8, trace);
                Rect(30, 43 + i * 1.5f, 24 + i * 5, 0.5f, trace);
                Rect(54 + i * 5, 34, 0.5f, 9.5f + i * 1.5f, trace);
                Rect(63 + i * 5, 5.5f - i * 1.5f, 1.5f, 1.5f, Accent);
            }
            var board = Color.FromHex("#19665f");
            var edge = Color.FromHex("#399289");
            var dark = Color.FromHex("#0d2f39");
            var pin = Color.FromHex("#ffcb77");
            Rect(6, 12, 49, 30, dark);
            Rect(5, 11, 49, 29, edge);
            Rect(6, 12, 47, 27, board);
            for (var i = 0; i < 4; i++)
            {
                var x = 7 + i % 2 * 43;
                var y = 13 + i / 2 * 23;
                Rect(x, y, 2, 2, Light);
                Rect(x + 0.5f, y + 0.5f, 1, 1, dark);
            }
            for (var i = 0; i < 9; i++)
                Rect(16 + i * 3, 38, 2, 3, pin);
            for (var i = 0; i < 4; i++)
            {
                Rect(12, 19 + i * 3, 34, 0.6f, edge);
                Rect(22 + i * 3, 16, 0.6f, 19, edge);
                Rect(22 + i * 3, 16, 1.5f, 17, pin);
                Rect(19, 19 + i * 3, 17, 1.5f, pin);
            }
            Rect(20, 17, 15, 15, dark);
            Rect(21, 18, 13, 12, Color.FromHex("#384864"));
            Rect(22, 19, 11, 10, Color.FromHex("#1b273f"));
            Rect(24, 21, 1, 1, Light);
            Rect(24, 26, 7, 0.6f, Soft);
            Rect(24, 24, 4, 0.6f, Soft);
            Rect(9, 21, 8, 8, dark);
            Rect(9, 20, 8, 8, Light);
            Rect(10, 21, 6, 6, Color.FromHex("#be5068"));
            Rect(11, 21, 4, 4, Color.FromHex("#ff8675"));
            Rect(38, 25, 9, 2, dark);
            Rect(39, 27, 1, 6, Light);
            Rect(44, 27, 1, 6, Light);
            Rect(44, 32, 4, 1, Light);
            for (var i = 4; i > 0; i--)
                h.DrawCircle(Point(42, 21), (i * 3 + 2) * scale, pin.WithAlpha(0.06f));
            Rect(38, 20, 9, 5, pin);
            Rect(39, 18, 7, 5, pin);
            Rect(40, 17, 5, 4, pin);
            Rect(40, 19, 3, 4, Color.FromHex("#fff8cb"));
            Rect(42, 12, 1, 3, pin);
            Rect(35, 15, 2, 2, pin);
            Rect(48, 15, 2, 2, pin);
            for (var i = 0; i < 3; i++)
            {
                var x = 60 + i * 20;
                var y = i == 1 ? 44 : 15 - i * 3;
                Rect(x, y, 3, 0.7f, Accent);
                Rect(x + 1, y - 1, 0.7f, 3, Accent);
            }
        }
    }
}
