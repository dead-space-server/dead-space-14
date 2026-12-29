// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Arcade;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeRenderer
{
    private void Sprites()
    {
        for (var i = 0; i < Level.Props.Length; i++)
        {
            var p = Level.Props[i];
            if (p.Kind == "enemy")
                continue;
            var gone = (_frame.Removed[i / 8] & (1 << (i % 8))) != 0;
            if (gone)
                continue;
            var name = p.Texture;
            var z = Level.Sectors[p.Sector].Floor;
            if (p.Kind == "robot")
                z += 20 + 3 * MathF.Sin(_frame.Tick * 0.2f);
            var height = p.Kind is "decor" or "button" or "npc" or "potion" or "key" or "shield" ? p.Height : Castle ? name switch
            {
                "V2" or "V21" => 6,
                "V25" or "V26" or "V28" => 10,
                "V27" or "V29" or "V31" or "V32" or "V33" or "V35" or "V95" => 16,
                "V3" or "V4" or "V14" or "V16" or "V18" or "V37" => 32,
                "V6" => 20,
                "V8" or "V15" => 64,
                _ => 46,
            } : p.Height;
            if (Castle && name == "V6")
                z += 64 - height;
            Sprite(name, p.Point, z, height, p.Kind == "target" ? 1.25f : 1f, Animated(i, _frame.Scenario?.Interaction == i ? "use" : "idle", p.Art));
        }

        foreach (var actor in _frame.Pawns)
        {
            if (Gone(actor.Id))
                continue;
            var p = Level.Props[actor.Id];
            var dead = actor.State == 4;
            var name = dead ? p.Texture switch
            {
                "dog" => "dogDown",
                "imp" => "impDown",
                "elite" => "eliteDown",
                "guard" => "V95",
                _ => "POSSL0",
            } : p.Texture;
            var height = dead ? (name == "dogDown" ? 9 : 17) : p.Height;
            var step = actor.State == 1 && _frame.Tick / 2 % 2 == 0 ? 2f : 0f;
            var pos = new Vector2(actor.X, actor.Y);
            Sprite(name, pos, actor.Z + step, height, actor.State == 3 ? 1.55f : 1f, Animated(actor.Id, Pose(actor.State), dead ? "" : p.Art));
            if (actor.State == 2 && name is "guard" or "elite" or "troop")
                Sprite("flash", pos - _forward, actor.Z + 23, 16, 1.4f);
        }
    }

    private void Sprite(string name, Vector2 position, float z, int height, float glow, string art = "")
    {
        var offset = position - _player;
        var depth = Vector2.Dot(offset, _forward);
        var images = art == "" ? _images : _custom;
        if (depth < 8 || !images.TryGetValue(art == "" ? name : art, out var img))
            return;
        var scale = _focus / depth;
        var low = height < 41 && z <= _eye - height && name != "flash";
        var h = low ? MathF.Min(Height * 0.60f, height * scale) : height * scale;
        var w = h * img.Width / img.Height;
        var x = Width / 2f + Cross(offset, _forward) * scale - w / 2;
        var y = _mid + (_eye - z - height) * scale;
        if (low)
            y = MathF.Min(y, Height - h - 1);
        var endX = Math.Min(Width, (int) MathF.Round(x + w));
        var endY = Math.Min(Height, (int) MathF.Round(y + h));
        var brightness = (Castle ? 1f : Math.Clamp(1.3f - depth / 1300, 0.5f, 1.2f)) * glow;
        for (var j = Math.Max(0, (int) MathF.Round(y)); j < endY; j++)
        {
            var row = Math.Clamp((int) ((j + 0.5f - y) * img.Height / h), 0, img.Height - 1);
            for (var i = Math.Max(0, (int) MathF.Round(x)); i < endX; i++)
            {
                var dst = j * Width + i;
                if (_z[dst] <= depth)
                    continue;
                var col = Math.Clamp((int) ((i + 0.5f - x) * img.Width / w), 0, img.Width - 1);
                var color = img.Pixels[row * img.Width + col];
                if (color.A == 0)
                    continue;
                _pixels[dst] = Shade(color, brightness);
                _z[dst] = depth;
            }
        }
    }

    private void Blit(GizmoArcadeArt.Image image, int left, int top, int sizeX, int sizeY)
    {
        var x = left * Width / 320;
        var y = top * Height / 180;
        var w = sizeX * Width / 320;
        var h = sizeY * Height / 180;
        for (var j = Math.Max(-y, 0); j < h && j + y < Height; j++)
        for (var i = Math.Max(-x, 0); i < w && i + x < Width; i++)
        {
            var c = image.Pixels[j * image.Height / h * image.Width + i * image.Width / w];
            if (c.A != 0)
                _pixels[(j + y) * Width + i + x] = c;
        }
    }

    private void Weapon()
    {
        var shoot = (_frame.Effect & 1) != 0;
        if (Level.Scenario?.Weapons.GetValueOrDefault(_frame.Weapon)?.Picture is { Length: > 0 } id)
        {
            var pic = _custom[id];
            var scale = Math.Min(72f / pic.Width, 52f / pic.Height);
            var width = Math.Max(1, (int) (pic.Width * scale));
            var height = Math.Max(1, (int) (pic.Height * scale));
            if (shoot)
                Blit(_images["flash"], 144, 148 - height, 32, 32);
            Blit(pic, 160 - width / 2, 180 - height + (shoot ? 3 : 0), width, height);
            return;
        }
        var weapon = _frame.Weapon switch
        {
            0 when Castle => shoot ? "knife-fire" : "knife",
            0 => shoot ? "fist-fire" : "fist",
            1 when Castle => shoot ? "castle-pistol-fire" : "castle-pistol",
            1 => shoot ? "pistol-fire" : "pistol",
            2 => shoot ? "shotgun-fire" : "shotgun",
            3 when Castle => shoot ? "castle-automatic-fire" : "castle-automatic",
            3 => shoot ? "automatic-fire" : "automatic",
            _ => shoot ? "launcher-fire" : "launcher",
        };
        if (shoot && _frame.Weapon != 0)
        {
            var size = _frame.Weapon switch { 1 => 38, 2 => 62, 3 => 48, _ => 76 };
            var muzzle = _frame.Weapon switch
            {
                1 => Castle ? 117 : 106,
                3 => Castle ? 112 : 103,
                _ => 97,
            };
            Blit(_images["flash"], 160 - size / 2, muzzle - size / 2, size, size);
        }
        var image = _images[weapon];
        Blit(image, 160 - image.Width, 180 - 2 * image.Height, 2 * image.Width, 2 * image.Height);
    }
}
