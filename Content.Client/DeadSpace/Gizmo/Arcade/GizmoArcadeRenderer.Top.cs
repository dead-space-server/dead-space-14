// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Arcade;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeRenderer
{
    private static readonly int[] TopFloor = [0x273b4b, 0x5d4035, 0x103554, 0x101d29, 0x254338, 0x514b3c];

    private readonly Dictionary<string, GizmoArcadeArt.Image[]> _directions = new();

    private void TopPicture(string art, int x, int y, int size, int turn, bool actor = false)
    {
        if (!_custom.TryGetValue(art, out var img))
            return;
        if (actor && _directions.TryGetValue(art, out var facing))
        {
            img = facing[turn];
            turn = 0;
        }
        var left = x * Width / 320;
        var top = y * Height / 180;
        var d = Math.Max(1, size * Width / 320);
        for (var j = 0; j < d; j++)
        for (var i = 0; i < d; i++)
        {
            if ((uint) (i + left) >= Width || (uint) (j + top) >= Height)
                continue;
            var (sx, sy) = turn switch
            {
                1 => (j, d - i - 1),
                2 => (d - i - 1, d - j - 1),
                3 => (d - j - 1, i),
                _ => (i, j),
            };
            var c = img.Pixels[sy * img.Height / d * img.Width + sx * img.Width / d];
            if (c.A > 64)
                _pixels[(j + top) * Width + i + left] = c;
        }
    }

    private void TopScene(GizmoTopView view, GizmoTopPlan plan)
    {
        Array.Fill(_pixels, new Rgba32(12, 21, 31, 255));
        var s = view.Size;
        var half = s / 2;
        for (var i = 0; i < view.Tiles.Length; i++)
        {
            var tile = view.Tiles[i];
            if (tile == ushort.MaxValue)
                continue;
            var hidden = tile == GizmoTopView.Hidden;
            var memory = tile >= GizmoTopView.Memory;
            var floor = memory ? 0 : tile & 7;
            var kind = (tile >> 3) & 31;
            var turn = (tile >> 8) & 3;
            var cargo = (tile >> 10) & 15;
            var x = view.OffsetX + i % view.Columns * s;
            var y = view.OffsetY + i / view.Columns * s;
            var midX = x + half;
            var midY = y + half;
            var odd = (view.Left + i % view.Columns + view.Top + i / view.Columns) & 1;
            if (memory)
            {
                if (hidden)
                {
                    Block(x, y, s - 1, s - 1, odd == 0 ? 0x0d1826 : 0x0d1928);
                    Block(midX, midY, 1, 1, 0x22334b);
                }
                else
                {
                    var color = (tile - GizmoTopView.Memory) switch
                    {
                        1 => 0x462e2b,
                        2 => 0x0b263e,
                        3 => 0x353942,
                        4 => 0x172f2c,
                        5 => 0x39362f,
                        _ => 0x192a38,
                    };
                    Block(x, y, s - 1, s - 1, color);
                    for (var k = 1; k < s - 1; k += 4)
                        Block(x + k, y + s - k - 1, 1, 1, 0x0d1826);
                }
                if (view.TargetX == view.Left + i % view.Columns && view.TargetY == view.Top + i / view.Columns)
                    TopBrackets(x, y, s, 0xffc867);
                continue;
            }
            Block(x, y, s - 1, s - 1, TopFloor[floor] + odd * 0x030403);
            Block(x, y, s - 1, 1, TopFloor[floor] + 0x11151a);
            if (!string.IsNullOrEmpty(plan.Floors[floor]))
                TopPicture(plan.Floors[floor], x, y, s - 1, 0);
            else if (floor == 1)
            {
                Block(x + 2, y + 3, 5, 4, 0xdb8550);
                Block(x + 2, y + 3, 4, 1, 0xffca7d);
                Block(midX + 1, midY, 5, 5, 0xa4553a);
                Block(midX + 1, midY, 4, 2, 0xe9a662);
                Block(x + 4, midY + 3, 3, 2, 0xcf7856);
            }
            else if (floor == 2)
            {
                var off = (_frame.Tick / 3 + odd * 3) % 6;
                Block(x + off, y + 4, 7, 1, 0x34829e);
                Block(midX - off, midY + 3, 6, 1, 0x286581);
            }
            else if (floor == 3)
                TopPicture("rockwall", x, y, s, 0);
            else if (floor == 4)
            {
                Block(x + 4, y + 5, 1, 3, 0x519b60);
                Block(midX + 2, midY + 3, 2, 2, 0x529260);
            }
            else if (floor == 5)
                Block(x + 3, midY, s - 6, 1, 0xb99d58);

            var dx = turn == 0 ? 1 : turn == 2 ? -1 : 0;
            var dy = turn == 1 ? 1 : turn == 3 ? -1 : 0;
            if (kind > 0)
            {
                var p = plan.Parts[kind - 1];
                var belt = p.Role is "belt" or "split";
                if (belt)
                {
                    Block(x, y, s, s, 0x172835);
                    for (var k = -1; k <= 1; k += 2)
                    {
                        var cx = midX + dy * k * (half - 2);
                        var cy = midY + dx * k * (half - 2);
                        Block(cx - Math.Abs(dx) * half, cy - Math.Abs(dy) * half,
                            dx != 0 ? s : 2, dy != 0 ? s : 2, 0x83979f);
                    }
                    for (var k = 0; k < s - 4; k += 5)
                    {
                        var v = (k + _frame.Tick * 2) % (s - 4) + 2 - half;
                        for (var j = -3; j <= 3; j++)
                            Block(midX + dx * (v - Math.Abs(j)) + dy * j, midY + dy * (v - Math.Abs(j)) + dx * j,
                                2, 2, p.Role == "split" ? 0xf59652 : 0x42c7b9);
                    }
                }
                else
                {
                    if (p.Role is not ("actor" or "decor"))
                    {
                        Block(x + 1, y + 1, s - 3, s - 3, 0x101d26);
                        Block(x + 1, y + 1, s - 3, 2, p.Role == "depot" ? 0x5ce8b3 : 0xc98e4c);
                    }
                    TopPicture(p.Art, x + 1, y + 1, s - 2, turn, p.Role == "actor");
                    if (p.Role is not ("depot" or "decor"))
                        Block(midX + dx * (half - 3) - 1, midY + dy * (half - 3) - 1, 3, 3, 0x79ffee);
                    if ((tile & 16384) != 0)
                        Block(x + 1, y + s - 4, 3, 3, 0xffc65b);
                }
            }
            if (cargo > 0)
            {
                var itemSize = half + 2;
                Block(midX - itemSize / 2, midY - itemSize / 2, itemSize, itemSize, 0x0d1822);
                TopPicture(plan.Goods[cargo - 1], midX - itemSize / 2, midY - itemSize / 2, itemSize, 0);
            }
            if ((tile & GizmoTopView.Chosen) != 0)
                TopBrackets(x, y, s, 0x71ffc2);
            else if (view.TargetX == view.Left + i % view.Columns && view.TargetY == view.Top + i / view.Columns)
                TopBrackets(x, y, s, 0xffc867);
        }
    }

    private void TopBrackets(int x, int y, int size, int color)
    {
        var length = size / 3;
        for (var step = 0; step < 4; step++)
        {
            var right = (step & 1) != 0;
            var bottom = (step & 2) != 0;
            Block(x + (right ? size - length : 0), y + (bottom ? size - 2 : 0), length, 2, color);
            Block(x + (right ? size - 2 : 0), y + (bottom ? size - length : 0), 2, length, color);
        }
    }
}
