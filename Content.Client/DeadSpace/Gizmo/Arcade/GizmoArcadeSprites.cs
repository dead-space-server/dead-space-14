// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.ContentPack;
using SixLabors.ImageSharp.PixelFormats;
using StationImage = Content.Client.DeadSpace.Gizmo.Arcade.GizmoArcadeArt.Image;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoStationSprites
{
    private static readonly string[] FirstPerson =
    [
        "fist", "knife", "pistol", "shotgun", "automatic", "launcher", "castle-pistol", "castle-automatic",
    ];

    private Dictionary<string, StationImage>? _arcade;

    private void RequestArcade()
    {
        const string hands = "_DeadSpace/Gizmo/first_person";
        foreach (var name in FirstPerson)
        {
            Want(name, hands, name, width: 64, height: 48);
            Want(name + "-fire", hands, name + "-fire", width: 64, height: 48);
        }
        Want("flash", hands, "flash", width: 64, height: 48);
        foreach (var wall in new[] { "solid_rust", "riveted", "cobblebrick", "cobblebrick_basalt", "wood" })
            Want(wall, "Structures/Walls/" + wall, "full");
        Want("shutter", "Structures/Doors/Shutters/shutters", "closed");
        Want("post", "Structures/Lighting/LightPosts/small_light_post", "base");
        Want("lamp", "Structures/Lighting/LightPosts/small_light_post", "glow");
        Want("tube", "Structures/Wallmounts/Lighting/light_tube", "base");
        Want("litTube", "Structures/Wallmounts/Lighting/light_tube", "glow");
        Want("jumpsuit", "Clothing/Uniforms/Jumpsuit/color", "equipped-INNERCLOTHING");
        Want("helmet", "Clothing/Head/Helmets/security", "equipped-HELMET");
        Want("warden", "Clothing/Head/Hats/warden", "equipped-HELMET");
        Want("armor", "Clothing/OuterClothing/Armor/bulletproof", "equipped-OUTERCLOTHING");
        Want("breastplate", "Clothing/OuterClothing/Armor/bulletproof", "icon");
        Want("armoredVest", "Clothing/OuterClothing/Armor/security", "icon");
        Want("mk58Hand", "Objects/Weapons/Guns/Pistols/mk58", "inhand-right");
        Want("viperHand", "Objects/Weapons/Guns/Pistols/viper", "inhand-right");
        Want("imp", "_DeadSpace/Demons/demon_simple", "demon");
        Want("dog", "Mobs/Animals/fox", "fox");
        Want("dogDown", "Mobs/Animals/fox", "fox_dead");
        Want("puddle", "Fluids/puddle", "splat1");
        foreach (var barrel in new[] { "radbarrel", "woodenbarrel", "metalbarrel" })
            Want(barrel, "Structures/Storage/barrels", barrel);
        Want("candle", "Objects/Misc/candles", "candle-big");
        Want("flame", "Objects/Misc/candles", "fire-big");
        Want("torch", "Objects/Misc/torch", "icon");
        Want("water", "Objects/Consumable/Drinks/waterbottle", "icon");
        foreach (var metal in new[] { "gold", "gold_2", "gold_3" })
            Want(metal, "Objects/Materials/ingots", metal);
        const string guns = "Objects/Weapons/Guns/";
        Want("enforcer", guns + "Shotguns/enforcer", "icon");
        Want("l6", guns + "LMGs/l6", "icon");
        Want("c20r", guns + "SMGs/c20r", "icon");
        Want("rocket", guns + "Launchers/rocket", "base");
        Want("warhead", guns + "Launchers/rocket", "mag-1");
        Want("pistolMag", guns + "Ammunition/Magazine/Pistol/pistol_mag", "base");
        Want("shell", guns + "Ammunition/Casings/shotgun_shell", "base");
        Want("shellBox", guns + "Ammunition/Boxes/shotgun", "base");
        Want("shells", guns + "Ammunition/Boxes/shotgun", "mag-2");
        Want("ammoBox", guns + "Ammunition/Boxes/pistol", "base");
        Want("bullets", guns + "Ammunition/Boxes/pistol", "mag-3");
    }

    internal Dictionary<string, StationImage> BuildArcade(IResourceManager resources)
    {
        if (_arcade != null)
            return _arcade;
        LoadFrames(true);
        var images = new Dictionary<string, StationImage>();
        ComposeMaterials(images, resources);
        ComposeActors(images);
        foreach (var name in FirstPerson)
        {
            images[name] = _frames[name][0];
            images[name + "-fire"] = _frames[name + "-fire"][0];
        }
        images["flash"] = Trim(_frames["flash"][0]);
        return _arcade = images;
    }

    private StationImage Layers(params string[] keys)
    {
        var result = Blank();
        foreach (var key in keys)
            Over(result, key);
        return result;
    }

    private static StationImage Material(StationImage source, int color, float light, int w = 64, int h = 64)
    {
        var dst = Blank(w, h);
        var red = (color >> 16) * light / 255f;
        var green = ((color >> 8) & 255) * light / 255f;
        var blue = (color & 255) * light / 255f;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var c = source.Pixels[y * source.Height / h * source.Width + x * source.Width / w];
            dst.Pixels[y * w + x] = new Rgba32((byte) Math.Min(255, c.R * red), (byte) Math.Min(255, c.G * green),
                (byte) Math.Min(255, c.B * blue), 255);
        }
        return dst;
    }

    private void ComposeMaterials(Dictionary<string, StationImage> images, IResourceManager resources)
    {
        StationImage TileImage(string name, int frame = 0)
        {
            using var stream = resources.ContentFileRead("/Textures/Tiles/" + name + ".png");
            using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(stream);
            return name == "cropped_parallax" ? Read(image, 0, 0, 64, 64) : Read(image, frame * 32, 0);
        }

        void Set(StationImage sprite, params string[] names)
        {
            foreach (var name in names)
                images[name] = sprite;
        }

        var steel = TileImage("steel");
        var dark = TileImage("dark");
        var maintenance = TileImage("tech_maint");
        var plating = TileImage("plating");
        var dirty = TileImage("steel_dirty");
        var silver = _frames["wall"][0];
        var rust = _frames["solid_rust"][0];
        var grid = _frames["riveted"][0];
        var stone = _frames["cobblebrick_basalt"][0];
        var wood = _frames["wood"][0];
        var server = Layers("wall", "cell", "charge");
        var switchBoard = Layers("wall", "case", "screen", "keyboard");
        var lamp = Layers("wall", "tube", "litTube");
        Set(Material(stone, 0xfff9ee, 1.24f), "W1");
        Set(Material(stone, 0xf3eeed, 1.42f), "W2");
        Set(Material(_frames["cobblebrick"][0], 0xffc7ba, 1.55f), "W3");
        Set(Material(stone, 0xffe6c6, 1.35f), "W4");
        Set(Material(stone, 0x384aff, 1.05f), "W5");
        Set(Material(stone, 0xefcba9, 1.22f), "W6");
        Set(Material(stone, 0x3646d9, 0.94f), "W7");
        Set(Material(stone, 0x1b2cff, 1.23f), "W8");
        Set(Material(stone, 0x222fea, 1.51f), "W9");
        Set(Material(wood, 0xfff6ea, 1.65f), "W10");
        Set(Material(wood, 0xfff9ff, 2.0f), "W11");
        Set(Material(wood, 0xf5c1a8, 1.55f), "W12");
        Set(Material(Layers("wall", "shut2", "lit2"), 0x7bffff, 1.52f), "iron");
        Set(Material(_frames["shutter"][0], 0xc3ebee, 1.43f), "lift");
        Set(Material(switchBoard, 0xffffff, 1.45f), "panel");
        Set(Material(grid, 0xa2e1ff, 0.94f), "jamb");
        Set(Material(TileImage("steel_pavement"), 0xf9f4f1, 1.0f), "slabs");
        Set(Material(dark, 0xfaf5ef, 0.92f), "brickroof");
        Set(Material(Layers("wall", "shut0", "lit0"), 0xfff8ec, 1.28f), "BIGDOOR2");
        Set(Material(Layers("wall", "shut4", "lit4"), 0xffdfb7, 1.15f), "BIGDOOR4");
        Set(Material(Layers("wall", "shut1", "lit1"), 0xfff4de, 1.15f), "DOOR3");
        Set(Material(Layers("wall", "shut6", "lit6"), 0xffffff, 1.26f), "EXITDOOR");
        Set(Material(silver, 0xffe3c2, 1.58f), "STARTAN3");
        Set(Material(silver, 0xffc790, 1.57f), "STARTAN1");
        Set(Material(rust, 0xffc490, 1.94f), "BROWN1");
        Set(Material(rust, 0xffdcab, 1.0f), "BROWN144", "BROWN96", "BRNBIGC");
        Set(Material(rust, 0xffdca1, 1.0f), "BRNBIGL", "BRNBIGR");
        Set(Material(rust, 0x99cc8c, 1.0f), "BROWNGRN", "SLADWALL", "NUKE24");
        Set(Material(grid, 0xf3ffd9, 1.55f), "STARG3");
        Set(Material(grid, 0xfff9f0, 1.56f), "STARGR1", "SUPPORT2");
        Set(Material(maintenance, 0xf0f0f0, 1.08f), "COMPSPAN");
        Set(Material(maintenance, 0xffdcaf, 1.4f), "TEKWALL1", "TEKWALL4");
        Set(Material(server, 0xe7eeff, 1.08f), "COMPTALL", "COMPUTE2");
        Set(Material(server, 0x888eff, 1.09f), "COMPTILE");
        Set(Material(switchBoard, 0xffffff, 1.35f), "SW1STRTN", "PLANET1");
        Set(Material(lamp, 0xfffee8, 2.24f), "LITE3");
        Set(Material(lamp, 0x97ffbb, 1.65f), "EXITSIGN");
        Set(Material(grid, 0xffefdd, 1.42f), "DOORSTOP");
        Set(Material(grid, 0xffefdd, 0.8f), "DOORTRAK");
        Set(Material(plating, 0xffebcc, 1.25f), "STEP1", "STEP2", "STEP6");
        Set(Material(TileImage("cropped_parallax"), 0xffffff, 1.6f, 128, 64), "SKY1");
        Set(Material(dark, 0xfff7f0, 0.95f), "FLOOR4_8", "CEIL3_5", "FLOOR6_2");
        Set(Material(steel, 0xfff9f3, 1.0f), "FLAT23", "FLAT20", "FLAT18");
        Set(Material(dirty, 0xffc987, 0.91f), "FLAT5_5", "FLOOR5_2");
        Set(Material(plating, 0xf5ce98, 1.02f), "FLOOR5_1", "CEIL5_2", "FLOOR7_1");
        Set(Material(plating, 0xe4f6a0, 1.01f), "FLOOR7_2");
        Set(Material(dark, 0xfff8f8, 0.54f), "CEIL5_1");
        Set(Material(steel, 0x222bff, 0.9f), "FLAT14", "FLOOR1_1");
        Set(Material(lamp, 0xffe6a2, 1.0f), "TLITE6_1", "TLITE6_4", "TLITE6_6");
        Set(Material(lamp, 0xff4a39, 0.96f), "TLITE6_5");
        for (var i = 0; i < 3; i++)
            images["NUKAGE" + (i + 1)] = Material(TileImage("uranium_marble", i), 0x9bff66, 1.82f);
    }

    private static StationImage Trim(StationImage source)
    {
        var left = source.Width;
        var top = source.Height;
        var right = -1;
        var bottom = -1;
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            if (source.Pixels[y * source.Width + x].A < 32)
                continue;
            left = Math.Min(x, left);
            right = Math.Max(x, right);
            top = Math.Min(y, top);
            bottom = Math.Max(y, bottom);
        }
        if (right < left)
            return source;
        var output = Blank(right - left + 1, bottom - top + 1);
        for (var y = 0; y < output.Height; y++)
        {
            source.Pixels.AsSpan((top + y) * source.Width + left, output.Width)
                .CopyTo(output.Pixels.AsSpan(y * output.Width));
        }
        return output;
    }

    private static Rgba32 Shade(Rgba32 pixel, float light)
    {
        return new Rgba32((byte) Math.Min(255, pixel.R * light), (byte) Math.Min(255, pixel.G * light),
            (byte) Math.Min(255, pixel.B * light), pixel.A);
    }

    private static StationImage Fallen(StationImage actor)
    {
        var body = Blank(actor.Height, actor.Width);
        for (var y = 0; y < actor.Height; y++)
        for (var x = 0; x < actor.Width; x++)
            body.Pixels[(actor.Width - 1 - x) * actor.Height + y] = Shade(actor.Pixels[y * actor.Width + x], 0.78f);
        return body;
    }

    private StationImage Soldier(int suit, string hat, string vest, string gun)
    {
        var actor = Blank();
        foreach (var part in new[] { "l_leg", "r_leg", "torso_m", "l_arm", "r_arm", "l_hand", "r_hand", "head_m" })
            Over(actor, part, tint: 0xf6c29b);
        Over(actor, "eyes", tint: 0x4c3025);
        Over(actor, "jumpsuit", tint: suit);
        Over(actor, "boots", tint: 0x463744);
        Over(actor, vest);
        Over(actor, hat);
        Over(actor, gun);
        return Trim(actor);
    }

    private void ComposeActors(Dictionary<string, StationImage> images)
    {
        StationImage Painted(string key, int color)
        {
            var sprite = Blank();
            Over(sprite, key, tint: color);
            return Trim(sprite);
        }

        void Set(string key, params string[] aliases)
        {
            var sprite = Trim(_frames[key][0]);
            foreach (var name in aliases)
                images[name] = sprite;
        }

        images["guard"] = Soldier(0xcd8944, "warden", "armor", "viperHand");
        images["elite"] = Soldier(0x356deb, "helmet", "armor", "viperHand");
        images["troop"] = Soldier(0x72974a, "cap", "vest", "mk58Hand");
        Set("imp", "imp");
        Set("dog", "dog");
        Set("dogDown", "dogDown");
        images["impDown"] = Fallen(images["imp"]);
        images["V95"] = Fallen(images["guard"]);
        images["eliteDown"] = Fallen(images["elite"]);
        images["POSSL0"] = Fallen(images["troop"]);
        images["PLAYN0"] = images["POSSL0"];
        images["PLAYW0"] = images["impDown"];
        images["POL5A0"] = Painted("puddle", 0xb21f25);
        images["V2"] = Painted("puddle", 0x6a9cc6);
        images["V21"] = images["POL5A0"];
        Set("radbarrel", "BAR1A0", "V3");
        Set("woodenbarrel", "V14");
        Set("metalbarrel", "V37");
        Set("crate", "V4", "V38");
        Set("locker", "V8", "V15");
        Set("pot01", "V10");
        Set("pot03", "V16");
        Set("pot12", "V39");
        Set("torch", "V6", "V13", "V41");
        images["V11"] = images["V95"];
        images["V5"] = images["COLUA0"] = Trim(Layers("post", "lamp"));
        images["ELECA0"] = Trim(Layers("cell", "charge"));
        images["CANDA0"] = Trim(Layers("candle", "flame"));
        Set("food", "V25", "V26");
        Set("gear3", "V27", "MEDIA0", "STIMA0");
        Set("water", "V35", "BON1A0");
        Set("gold", "V31");
        Set("gold_2", "V32");
        Set("gold_3", "V33");
        Set("armoredVest", "V18", "BON2A0");
        images["ARM1A0"] = Painted("breastplate", 0x60ff84);
        images["ARM2A0"] = Painted("breastplate", 0x6091ff);
        Set("pistolMag", "CLIPA0", "V28");
        Set("shell", "SHELA0");
        images["AMMOA0"] = Trim(Layers("ammoBox", "bullets"));
        images["SBOXA0"] = Trim(Layers("shellBox", "shells"));
        Set("enforcer", "SHOTA0");
        Set("l6", "MGUNA0");
        Set("c20r", "V29");
        images["LAUNA0"] = Trim(Layers("rocket", "warhead"));
    }
}
