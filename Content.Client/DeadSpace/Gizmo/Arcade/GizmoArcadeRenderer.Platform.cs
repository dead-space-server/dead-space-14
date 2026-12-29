// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeRenderer
{
    private readonly Dictionary<string, GizmoArcadeArt.Image>? _side;

    private void Block(int x, int y, int w, int h, int rgb)
    {
        var left = Math.Max(0, x * Width / 320);
        var right = Math.Min(Width, (x + w) * Width / 320);
        var top = Math.Max(0, y * Height / 180);
        var bottom = Math.Min(Height, (y + h) * Height / 180);
        if (right <= left)
            return;
        var color = new Rgba32((byte) (rgb >> 16), (byte) (rgb >> 8), (byte) rgb, 255);
        for (var j = top; j < bottom; j++)
            Array.Fill(_pixels, color, j * Width + left, right - left);
    }

    private void Skyline(int scroll)
    {
        for (var y = 0; y < Height; y++)
        {
            var h = y * 100 / Height;
            var sky = new Rgba32((byte) (6 + h / 4), (byte) (12 + h * 2 / 5), (byte) (32 + h * 4 / 5), 255);
            Array.Fill(_pixels, sky, y * Width, Width);
        }
        for (var i = 0; i < 114; i++)
        {
            var x = (97 * i + 687 - scroll / 10) % 340 - 10;
            var y = (17 + i * 7 + i * i * 3) % 147;
            Block(x, y, i % 9 == 0 ? 2 : 1, 1, i % 5 == 0 ? 0xcedbff : 0x6373ae);
        }
        var planet = 241 - scroll / 8;
        for (var y = -32; y <= 32; y++)
        {
            var r = (int) MathF.Sqrt(1024 - y * y);
            var night = (int) (r * (0.32f + y * 0.015f));
            var cloud = (y + 36) % 13 < 3;
            Block(planet - r, 55 + y, r * 2, 1, 0x253361);
            Block(planet - r, 55 + y, r - night, 1, cloud ? 0x4267a4 : 0x39578d);
            Block(planet - r, 55 + y, 1, 1, 0x7dbad9);
        }
        for (var i = -1; i < 22; i++)
        {
            var n = i + scroll / 90 + 2;
            var x = i * 18 - scroll / 5 % 18;
            var y = 104 + n * n * 13 % 34;
            Block(x, y, 18, 180 - y, 0x162345);
            Block(x + 2, y - 5, 9, 5, 0x162345);
            if (n % 4 == 0)
            {
                Block(x + 6, y - 28, 2, 26, 0x15213e);
                Block(x + 6, y - 27, 2, 2, 0xeb6269);
            }
            for (var k = 0; k < 3; k++)
                Block(x + 3 + k * 4, y + 4, 2, 2, (k + n) % 3 == 0 ? 0x5994ae : 0x2d4372);
        }
        for (var i = -1; i < 7; i++)
        {
            var x = i * 62 - scroll / 2 % 62;
            Block(x, 137, 8, 43, 0x0d182e);
            Block(x + 2, 140, 1, 39, 0x27405d);
            for (var k = 0; k < 16; k++)
                Block(x + 7 + k * 2, 138 + k * 2, 4, 2, 0x101b35);
        }
        Block(0, 136, 320, 3, 0x0d182e);
        Block(0, 135, 320, 1, 0x435477);
    }

    private void PlatformScene()
    {
        var cells = Level.Cells;
        var width = cells[0].Length * 20;
        var height = cells.Length * 20;
        var left = width <= 320 ? (width - 320) / 2 : Math.Clamp((int) (_player.X * 0.3125f) - 145, 0, width - 320);
        var top = height <= 180 ? (height - 180) / 2 : Math.Clamp((int) (-_player.Y * 0.3125f) - 104, 0, height - 180);
        int X(float x) => (int) MathF.Round(x * 0.3125f) - left;
        int Y(float y) => (int) MathF.Round(-y * 0.3125f) - top;
        _sideOrigin = new Vector2(left, top);
        Skyline(Math.Max(0, left));
        for (var row = Math.Max(0, top / 20); row <= Math.Min(cells.Length - 1, (top + 179) / 20); row++)
        for (var col = Math.Max(0, left / 20); col <= Math.Min(cells[0].Length - 1, (left + 319) / 20); col++)
        {
            var x = col * 20 - left;
            var y = row * 20 - top;
            var ch = cells[row][col];
            var sector = Level.Locate(new Vector2(col * 64 + 32, -row * 64 - 32));
            if (ch == 'X' || sector is { Door: >= 0 })
            {
                if (sector != null && (_frame.Doors & (1u << sector.Door)) != 0)
                {
                    Block(x, y, 20, 2, 0x51b99d);
                    continue;
                }
                if (sector is { Hidden: true })
                {
                    Blit(_images["TEKWALL1"], x, y, 20, 20);
                    Block(x, y, 20, 2, 0x7798a9);
                    continue;
                }
                Blit(_images["BIGDOOR2"], x, y, 20, 20);
                Block(x + 2, y, 16, 2, ch == 'X' ? 0x80ffc8 : 0xf6a653);
                continue;
            }
            if (sector == null)
            {
                Blit(_images["TEKWALL1"], x, y, 20, 20);
                Block(x, y, 20, 2, 0x7798a9);
                Block(x + 1, y + 2, 18, 2, 0x172636);
                Block(x + 3, y + 2, 4, 1, 0x48cbd4);
                continue;
            }
            if (ch is '=' or '^')
            {
                Block(x, y, 20, 6, 0x101d30);
                Block(x, y, 20, 2, ch == '^' ? 0x9cff99 : 0x78e4ee);
                for (var i = 0; i < 4; i++)
                    Block(x + i * 5 + 1, y + 3, 3, 2, ch == '^' ? 0x54b664 : 0xce8437);
                if (ch == '^')
                {
                    for (var i = 0; i < 4; i++)
                        Block(x + 6 + i % 2 * 2, y + 6 + i * 3, 7, 2, 0xa2c8ce);
                    Block(x + 3, y + 18, 14, 2, 0x52d998);
                }
            }
            if (sector.Special == 5)
            {
                Block(x, y + 11, 20, 9, 0x097462);
                for (var i = 0; i < 5; i++)
                {
                    var rise = (_frame.Tick + col + i * 3) % 4;
                    Block(x + i * 4, y + 9 + rise, 4, 2, 0x86ff8e);
                    Block(x + i * 4, y + 7 - rise, 1, 1, 0x5bc784);
                }
            }
        }

        for (var i = 0; i < Level.Props.Length; i++)
        {
            var p = Level.Props[i];
            if (p.Kind == "enemy" || Gone(i))
                continue;
            var art = Animated(i, _frame.Scenario?.Interaction == i ? "use" : "idle", p.Art);
            var img = art != "" ? _custom[art] : _images.GetValueOrDefault(p.Texture);
            if (img == null)
                continue;
            var size = p.Kind == "pick" ? 14 : 19;
            var widthPx = Math.Max(1, Math.Min(size, img.Width * size / img.Height));
            var heightPx = Math.Max(1, Math.Min(size, img.Height * size / img.Width));
            var bob = p.Kind == "pick" ? _frame.Tick / 3 % 2 : 0;
            Blit(img, X(p.Point.X) - widthPx / 2, Y(p.Point.Y) + 10 - heightPx - bob, widthPx, heightPx);
        }
        foreach (var npc in _frame.Pawns)
        {
            if (Gone(npc.Id) || npc.State == 4)
                continue;
            var art = Animated(npc.Id, Pose(npc.State), Level.Props[npc.Id].Art);
            var img = art == "" ? _side!["crew4_3"] : _custom[art];
            var size = Math.Clamp(npc.Scale / 5, 5, 80);
            var x = X(npc.X);
            var y = Y(npc.Y);
            if (Level.Scenario?.Bodies.GetValueOrDefault(npc.Id)?.Role == "platform")
            {
                Blit(img, x - size / 2, y - 3, size, 7);
                Block(x - size / 2, y - 3, size, 1, 0x85ecdb);
                continue;
            }
            Blit(img, x - size / 2, y + 9 - size, size, size);
            if (npc.Shield)
            {
                Block(x - size / 2 - 2, y + 8 - size, 1, size, 0x76d9ff);
                Block(x + size / 2 + 1, y + 8 - size, 1, size, 0x76d9ff);
                Block(x - size / 2, y + 7 - size, size, 1, 0xbcfaff);
            }
        }
        var px = X(_player.X);
        var py = Y(_player.Y);
        var facing = _forward.X < 0 ? -1 : 1;
        var hero = Level.PlayerArt != "" ? _custom[Level.PlayerArt] : _side![facing > 0 ? "crew1_2" : "crew1_3"];
        if (_frame.Riding >= 0)
            Blit(hero, px - 7, py - 22, 14, 14);
        else
            Blit(hero, px - 11, py - 13, 22, 22);
        if (_frame.Strikes != null)
        {
            foreach (var shot in _frame.Strikes)
            {
                var x = X(shot.X);
                var y = Y(shot.Y);
                var age = _frame.Tick - shot.Born;
                if (shot.Kind == 1)
                {
                    Block(x - 3, y - 3, 7, 7, 0xeb462d);
                    Block(x - 1, y - 1, 3, 3, 0xffef99);
                }
                else if (shot.Kind == 2)
                {
                    var dx = X(shot.X + shot.Dx) - x;
                    var dy = Y(shot.Y + shot.Dy) - y;
                    var len = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
                    for (var j = 0; j <= len; j += age < 3 ? 4 : 1)
                    {
                        var ax = x + j * dx / len;
                        var ay = y + j * dy / len;
                        if (age >= 3)
                            Block(ax - 1, ay - 1, 3, 3, 0xe43432);
                        Block(ax, ay, 1, 1, 0xffdf8f);
                    }
                }
                else if (shot.Kind == 3)
                {
                    var radius = (int) (shot.Range * 0.3125f);
                    for (var j = -radius; j <= radius; j += 2)
                    {
                        var h = (int) Math.Sqrt(radius * radius - j * j);
                        Block(x + j, y - h, 2, 2, 0xff6327);
                        Block(x + j, y + h, 2, 2, 0xff6327);
                    }
                    DrawBurst(1, x, y, age);
                }
                else
                {
                    var d = age * 15 / 2;
                    Block(x - d - 2, y - 3, 5, 12, 0xff8616);
                    Block(x + d - 2, y - 3, 5, 12, 0xff8616);
                }
            }
        }
        if ((_frame.Effect & 1) != 0)
            Blit(_images["flash"], px + facing * 10 - 5, py - 5, 10, 10);
        if (_frame.Bursts != null)
        {
            foreach (var burst in _frame.Bursts)
                DrawBurst(burst.Kind, X(burst.X), Y(burst.Y), _frame.Tick - burst.Born);
        }
    }

    private void DrawBurst(byte kind, int x, int y, int age)
    {
        if (age is < 0 or > 5)
            return;
        if (kind == 1)
        {
            var size = 5 + (age < 2 ? age * 5 : 10 - (age - 2) * 3);
            for (var j = -size; j <= size; j++)
            {
                var r = (int) MathF.Sqrt(size * size - j * j);
                Block(x - r, y + j - age, r * 2, 1, age > 3 ? 0x746379 : 0xe9502d);
                if (r > 4)
                    Block(x - r + 4, y + j - age, r * 2 - 8, 1, age > 3 ? 0x443c5b : 0xffb640);
                if (r > 8 && age < 3)
                    Block(x - r + 8, y + j - age, r * 2 - 16, 1, 0xfff0af);
            }
        }
        for (var i = 0; i < 12; i++)
        {
            var a = i * 2.4f;
            var r = (2 + i % 3) * (age + 1);
            var u = x + (int) (MathF.Cos(a) * r);
            var v = y + (int) (MathF.Sin(a) * r);
            switch (kind)
            {
                case 3: Block(u, y - (age + i % 3), 2, 2, 0xa0b2bd); break;
                case 4: Block((u + x) / 2, (v + y) / 2 - age * 3, 4, 4, i % 2 == 0 ? 0x79778b : 0x4c5268); break;
                case 5:
                    Block(u - 1, v, 3, 1, 0xffd351);
                    Block(u, v - 1, 1, 3, 0xfff9ad);
                    break;
                default:
                    Block(u, v - 5 + age * age / 3, 2, 2, i % 2 == 0 ? 0xffd953 : 0xff773f);
                    break;
            }
        }
    }
}
