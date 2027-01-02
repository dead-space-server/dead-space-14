// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Gizmo;

internal sealed class GizmoWallPainter(IResourceCache resources, IPrototypeManager prototypes)
{
    public const int Cell = 64;
    private readonly Dictionary<int, Font> _fonts = new();

    private Font FontAt(int size)
    {
        if (!_fonts.TryGetValue(size, out var font))
            _fonts[size] = font = new VectorFont(resources.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Bold.ttf"), size);
        return font;
    }

    private static Color Ink(string name, Color fallback) => name switch
    {
        "red" => Color.FromHex("#ff685e"),
        "green" => Color.FromHex("#62f6ac"),
        "blue" => Color.FromHex("#69cfff"),
        "white" => Color.FromHex("#f0f8ff"),
        "gold" => Color.FromHex("#ffcd54"),
        _ => fallback,
    };

    private static string[] Icon(string name) => name switch
    {
        "power" => ["...##..", "..##...", ".##....", "#######", "....##.", "...##..", "..##..."],
        "ok" => [".......", "......#", ".....##", "#...##.", "##.##..", ".###...", "..#...."],
        "lock" => ["..###..", ".#...#.", ".#...#.", "#######", "###.###", "###.###", "#######"],
        "heart" => [".##.##.", "#######", "#######", "#######", ".#####.", "..###..", "...#..."],
        "alert" => ["...#...", "..###..", "..#.#..", ".##.##.", ".#####.", "###.###", "#######"],
        "robot" => ["...#...", "...#...", ".#####.", "#.....#", "#.#.#.#", "#.....#", ".#####."],
        "arrow" => ["...#...", "....#..", ".....#.", "#######", ".....#.", "....#..", "...#..."],
        _ => [],
    };

    private void Text(DrawingHandleScreen h, string text, int left, int right, int center,
        int size, Color ink, int step = -1)
    {
        if (text.Length == 0 || left >= right)
            return;
        var font = FontAt(size);
        var room = right - left;
        var width = h.GetDimensions(font, text, 1).X;
        if (step < 0)
        {
            while (width > room && size > 7)
            {
                font = FontAt(--size);
                width = h.GetDimensions(font, text, 1).X;
            }
        }
        if (width > room)
        {
            var loop = text + "   ";
            var start = step < 0 ? 0 : step % loop.Length;
            var span = step < 0 ? text.AsSpan() : (loop + loop).AsSpan(start, loop.Length);
            var count = 0;
            width = 0;
            while (count < span.Length)
            {
                var advance = h.GetDimensions(font, span.Slice(count, 1), 1).X;
                if (width + advance > room)
                    break;
                width += advance;
                count++;
            }
            text = span[..count].ToString();
        }

        var x = step < 0 ? left + MathF.Floor((room - width) / 2) : left;
        h.DrawString(font, new Vector2(x, center - font.GetLineHeight(1) / 2), text, ink);
    }

    public void Paint(DrawingHandleScreen h, GizmoWallFace face, (int Width, int Height) size,
        int step, IReadOnlyList<int> history, Color? led = null)
    {
        var w = size.Width * Cell;
        var height = size.Height * Cell;
        var tall = size.Height >= 2;
        var portrait = size.Height > size.Width;
        const int pad = 12;
        var accent = face.Theme switch
        {
            "engineering" => Color.FromHex("#ffbf49"),
            "medical" => Color.FromHex("#56e6d5"),
            "industrial" => Color.FromHex("#ff8051"),
            "mono" => Color.FromHex("#afff88"),
            "arcade" => Color.FromHex("#cb96ff"),
            _ => Color.FromHex("#67cfff"),
        };
        var backdrop = face.Background switch
        {
            "lit-green" => Color.FromHex("#007843"),
            "lit-red" => Color.FromHex("#982c34"),
            "lit-gold" => Color.FromHex("#805501"),
            "lit-blue" => Color.FromHex("#00569c"),
            "red" => Color.FromHex("#490f1b"),
            "green" => Color.FromHex("#07332a"),
            "blue" => Color.FromHex("#0a2343"),
            "gold" => Color.FromHex("#352311"),
            "black" => Color.Black,
            _ => Color.FromHex("#07111d"),
        };

        void Rect(float x, float y, float width, float length, Color color) =>
            h.DrawRect(new UIBox2(x, y, x + width, y + length), color);

        if (face.Grid != null || face.Figures != null)
        {
            Rect(0, 0, w, height, Color.FromHex("#101823"));
            Rect(1, 1, w - 2, height - 2, Color.FromHex("#566475"));
            Rect(2, 2, w - 4, height - 4, Color.FromHex("#182333"));
            Rect(3, 3, w - 6, height - 6, backdrop);
            Rect(4, 3, w - 8, 1, accent.WithAlpha(0.7f));
            Rect(5, height - 3, 4, 2, accent);
            Rect(11, height - 3, 2, 2, accent.WithAlpha(0.5f));
            for (var x = w - 17; x < w - 5; x += 3)
                Rect(x, height - 3, 2, 2, Color.FromHex("#0b1019"));
        }
        if (face.Grid is { } board)
        {
            var cell = Math.Min((w - 8) / board.Columns, (height - 8) / board.Rows);
            var left = (w - board.Columns * cell) / 2;
            var topGrid = (height - board.Rows * cell) / 2;
            var palette = new (Color Fill, Texture? Picture)[board.Tiles.Length];
            for (var k = 0; k < palette.Length; k++)
                palette[k] = UI.GizmoCells.Tile(board.Tiles[k]);
            for (var i = 0; i < board.Rows * board.Columns; i++)
            {
                var column = i % board.Columns;
                var row = i / board.Columns;
                var x = left + column * cell;
                var y = topGrid + row * cell;
                var group = board.Group > 0 && (column / board.Group + row / board.Group) % 2 == 0;
                Rect(x, y, cell - 1, cell - 1, i == board.Selected ? accent :
                    group ? Color.FromHex("#28445A") : Color.FromHex("#162C3F"));
                if (i >= board.Data.Length || !char.IsAsciiDigit(board.Data[i]))
                    continue;
                var digit = board.Data[i] - '0';
                if (palette.Length == 0)
                {
                    if (cell >= 6)
                    {
                        var font = FontAt(Math.Max(4, cell * 2 / 3));
                        h.DrawString(font, new Vector2(x, y), digit.ToString(),
                            i == board.Selected ? Color.Black : Color.White);
                    }
                    else
                        Rect(x, y, cell - 1, cell - 1, accent);
                }
                else if (digit > 0 && digit <= palette.Length)
                {
                    var (fill, texture) = palette[digit - 1];
                    if (texture != null)
                        h.DrawTextureRect(texture, new UIBox2(x, y, x + cell, y + cell));
                    else
                        Rect(x, y, cell - 1, cell - 1, fill);
                }
            }
            return;
        }
        if (face.Figures is { } figures)
        {
            var side = Math.Min(w, height) - 12;
            var offsetY = (height - side) / 2;
            var span = Math.Max(18, side * (figures.Length <= 4 ? 0.34f : 0.21f));
            var origin = (w - side) / 2;
            for (var x = 0; x <= side; x += 12)
                for (var y = 0; y <= side; y += 12)
                    Rect(origin + x, y + offsetY, 1, 1, accent.WithAlpha(0.27f));
            foreach (var actor in figures)
            {
                if (!float.IsFinite(actor.X) || !float.IsFinite(actor.Y))
                    continue;
                Texture sprite;
                if (GizmoSpriteCatalog.Find(actor.Image) is { Crew: >= 0 } crew)
                    sprite = GizmoCrewSprites.Icon(crew);
                else if (GizmoGamePictures.Picture(prototypes, actor.Image) is SpriteSpecifier.Rsi rsi &&
                         resources.TryGetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / rsi.RsiPath, out var resource) &&
                         resource.RSI.TryGetState(rsi.RsiState, out var state))
                    sprite = state.Frame0;
                else
                    continue;

                var x = origin + (side - span) * Math.Clamp(actor.X / 142f, 0, 1);
                var y = offsetY + (side - span) * Math.Clamp(actor.Y / 142f, 0, 1);
                h.DrawTextureRect(sprite, new UIBox2(x, y, x + span, y + span));
            }
            Text(h, face.Value, 5, Math.Min(w - 5, 37), tall ? 18 : 11, tall ? 13 : 8, Ink(face.ValueColor, accent));
            return;
        }

        Rect(6, 8, w - 12, height - 20, backdrop);
        var title = face.Heading != "" || face.Icon != "";
        var top = portrait ? 50 : tall ? 38 : 24;
        if (title)
        {
            Rect(6, 8, w - 12, top - 8, accent.WithAlpha(0.17f));
            var icon = Icon(face.Icon);
            var stacked = portrait && icon.Length > 0 && face.Heading.Length > 0;
            var scale = stacked ? 2 : tall ? 3 : 1;
            var iconTop = stacked ? 14 : (top + 11 - 7 * scale) / 2;
            var iconLeft = stacked || face.Heading.Length == 0 ? (w - 7 * scale) / 2 : pad;
            for (var y = 0; y < icon.Length; y++)
            for (var x = 0; x < icon[y].Length; x++)
                if (icon[y][x] == '#')
                    Rect(iconLeft + x * scale, iconTop + y * scale, scale, scale, accent);
            var left = !stacked && icon.Length > 0 ? pad + 1 + scale * 7 : 10;
            Text(h, face.Heading, left, w - 10, stacked ? 38 : (top + 10) / 2, tall ? 14 : 8,
                Ink(face.HeadingColor, accent), face.Marquee ? step : -1);
        }
        var baseY = height - 16;
        if (face.Percent >= 0)
        {
            var bar = face.Chart ? tall ? Math.Min(50, height / 5) : 9 : tall ? 10 : 4;
            baseY -= bar;
            var width = w - pad * 2;
            Rect(pad, baseY, width, bar, accent.WithAlpha(0.16f));
            if (face.Chart)
            {
                var slots = Math.Min(32, width / 3);
                for (var i = 0; i < Math.Min(history.Count, slots); i++)
                {
                    var v = history[history.Count - 1 - i];
                    var col = Math.Max(1, (int) Math.Round(v / 100f * bar));
                    Rect(pad + (slots - i - 1) * width / slots, baseY + bar - col, width / slots - 1, col, accent);
                }
            }
            else
            {
                Rect(pad, baseY, width * face.Percent / 100f, bar, accent);
                for (var x = 1; x < 10; x++)
                    Rect(pad + x * width / 10, baseY, 1, bar, backdrop);
            }
        }
        else
            baseY += 2;
        var start = title ? top : pad;
        if (tall && face.Detail.Length > 0)
        {
            Text(h, face.Detail, pad, w - pad, baseY - 10, 10, accent);
            baseY -= 20;
        }
        Text(h, face.Value, 10, w - 10, (start + baseY) / 2,
            Math.Clamp((baseY - start) * 5 / 8, 9, 29), Ink(face.ValueColor, Color.White));
        Frame(h, w / 2, height / 2, led ?? accent);
    }

    internal static void Frame(DrawingHandleScreen h, int width, int height, Color led)
    {
        var ink = Color.FromHex("#212330");
        var glass = Color.FromHex("#10131e");
        var dark = Color.FromHex("#474a5b");
        var metal = Color.FromHex("#606375");
        var lip = Color.FromHex("#9497ab");
        var shine = Color.FromHex("#c5c7d4");

        void Band(int x, int y, int w, int rows, Color color) =>
            h.DrawRect(new UIBox2(2 * x, 2 * y, 2 * (x + w), 2 * (y + rows)), color);

        void Both(int x, int y, int w, int rows, Color color)
        {
            Band(x, y, w, rows, color);
            Band(width - x - w, y, w, rows, color);
        }

        Band(3, 1, width - 6, 1, ink);
        Band(2, 2, width - 4, 1, ink);
        Band(1, 3, width - 2, 2, ink);
        Band(3, 2, width - 6, 1, lip);
        Band(5, 2, 7, 1, shine);
        Band(width - 10, 2, 5, 1, shine);
        Band(2, 3, width - 4, 1, metal);
        Band(5, 4, width - 10, 1, glass);
        Both(0, 5, 4, height - 12, ink);
        Both(1, 5, 2, height - 12, metal);
        Band(1, 5, 1, height / 2 - 5, lip);
        Band(width - 2, 5, 1, height - 12, dark);
        Both(3, 6, 1, height - 14, glass);
        Both(2, 4, 1, 1, shine);
        Both(3, 4, 1, 1, metal);
        Both(4, 5, 2, 1, ink);
        Both(4, 6, 1, 1, ink);
        Both(4, height - 9, 1, 1, ink);
        Both(4, height - 8, 2, 1, ink);
        Band(1, height - 7, width - 2, 4, ink);
        Band(2, height - 3, width - 4, 1, ink);
        Band(3, height - 2, width - 6, 1, ink);
        Both(2, height - 7, 2, 1, metal);
        Band(2, height - 6, width - 4, 3, metal);
        Band(5, height - 6, width - 10, 1, lip);
        Band(3, height - 3, width - 6, 1, dark);
        Both(2, height - 5, 1, 2, dark);
        Both(2, height - 6, 1, 1, lip);
        for (var i = 0; i < 4; i++)
            Both(5 + i * 2, height - 5, 1, 2, ink);
        Band(width / 2 - 2, height - 5, 4, 2, ink);
        Band(width / 2 - 1, height - 5, 2, 1, led);
        Band(6, 5, width - 12, 1, glass.WithAlpha(0.35f));
        Both(4, 7, 1, height - 16, glass.WithAlpha(0.20f));
    }
}
