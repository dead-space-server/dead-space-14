// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.ResourceManagement;
using Robust.Client.Graphics;
using Robust.Shared.Maths;
using Robust.Client.Utility;
using Robust.Shared.Utility;
using SixLabors.ImageSharp.PixelFormats;
using Sheet = SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>;
using StationImage = Content.Client.DeadSpace.Gizmo.Arcade.GizmoArcadeArt.Image;

namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoStationSprites : IPostInjectInit
{
    [Dependency] private IResourceCache _cache = default!;
    private readonly Dictionary<ResPath, List<Layer>> _wanted = new();
    private readonly Dictionary<string, StationImage[]> _frames = new();
    private Dictionary<string, StationImage>? _objects;
    internal sealed record Layer(string Key, string State, int Count, int Width, int Height);

    public GizmoStationSprites()
    {
        const string body = "Mobs/Species/Human/parts";
        foreach (var part in new[] { "torso_m", "l_leg", "r_leg", "l_foot", "r_foot", "l_arm", "r_arm", "l_hand", "r_hand", "head_m" })
            Want(part, body, part, 4);
        Want("eyes", "Mobs/Customization/eyes", "eyes", 4);
        foreach (var hair in new[] { "business", "bob", "ponytail" })
            Want(hair, "Mobs/Customization/human_hair", hair, 4);
        foreach (var role in new[] { "engineering", "engineering_hazard", "medical", "clown", "security", "chef", "hydro" })
            Want(role, "Clothing/Uniforms/Jumpsuit/" + role, "equipped-INNERCLOTHING", 4);
        Want("boots", "Clothing/Shoes/color", "equipped-FEET", 4);
        Want("shoes", "Clothing/Shoes/Specific/clown", "equipped-FEET", 4);
        Want("hat", "Clothing/Head/Hardhats/yellow", "equipped-helmet", 4);
        Want("hardhat", "Clothing/Head/Hardhats/orange", "equipped-helmet", 4);
        Want("belt", "Clothing/Belt/utility", "equipped-BELT", 4);
        Want("glasses", "Clothing/Eyes/Glasses/meson", "equipped-EYES", 4);
        Want("wig", "Clothing/Mask/clown", "equipped-MASK", 4);
        Want("coat", "Clothing/OuterClothing/Coats/labcoat", "open-equipped-OUTERCLOTHING", 4);
        Want("nurse", "Clothing/Head/Hats/nursehat", "equipped-HELMET", 4);
        Want("mask", "Clothing/Mask/sterile", "equipped-MASK", 4);
        Want("vest", "Clothing/OuterClothing/Armor/security", "equipped-OUTERCLOTHING", 4);
        Want("cap", "Clothing/Head/Hats/beret_security", "equipped-HELMET", 4);
        Want("toque", "Clothing/Head/Hats/chefhat", "equipped-HELMET", 4);
        Want("apron", "Clothing/OuterClothing/Misc/apronchef", "equipped-OUTERCLOTHING", 4);
        _crewPaths = new HashSet<ResPath>(_wanted.Keys);
        Want("gear3", "Objects/Specific/Medical/firstaidkits", "firstaid");
        foreach (var name in new[] { "01", "03", "12" })
            Want("pot" + name, "Structures/Furniture/potted_plants", "plant-" + name);
        Want("crate", "Structures/Storage/Crates/generic", "icon");
        Want("locker", "Structures/Storage/closet", "generic_icon");
        Want("case", "Structures/Machines/computers", "computer");
        Want("screen", "Structures/Machines/computers", "power_monitor");
        Want("keyboard", "Structures/Machines/computers", "power_key");
        Want("cell", "Structures/Power/smes", "smes");
        Want("charge", "Structures/Power/smes", "smes-og5");
        Want("food", "Objects/Consumable/Food/burger", "cheese");
        Want("wall", "Structures/Walls/solid", "full");
        foreach (var (i, name) in new[] { (0, "basic"), (1, "engineering"), (2, "command"), (4, "cargo"), (6, "hydroponics") })
        {
            var path = "Structures/Doors/Airlocks/Standard/" + name;
            Want("shut" + i, path, "closed");
            Want("lit" + i, path, "closed_unlit");
        }
        RequestArcade();
        foreach (var item in GizmoSpriteCatalog.All)
            if (item.Crew < 0)
                Want("catalog/" + item.Id, item.Path, item.State);
    }

    private readonly HashSet<ResPath> _crewPaths;

    private void LoadFrames(bool arcade)
    {
        foreach (var (path, layers) in _wanted)
        {
            if ((arcade || _crewPaths.Contains(path)) && !layers[0].Key.StartsWith("catalog/", StringComparison.Ordinal) &&
                !_frames.ContainsKey(layers[0].Key))
                _cache.GetResource<RSIResource>(path, false);
        }
    }

    private void Want(string key, string path, string state, int count = 1, int width = 32, int height = 32)
    {
        var file = new ResPath("/Textures/" + path + ".rsi");
        if (!_wanted.TryGetValue(file, out var list))
            _wanted.Add(file, list = new List<Layer>());
        list.Add(new Layer(key, state, count, width, height));
    }

    public void PostInject()
    {
        _cache.OnRsiLoaded += Capture;
    }

    private void Capture(RsiLoadedEventArgs data)
    {
        if (!_wanted.TryGetValue(data.Path, out var layers) || data.Atlas is not Sheet sheet)
            return;
        foreach (var layer in layers)
        {
            if (!data.AtlasOffsets.TryGetValue(layer.State, out var offsets))
                continue;
            var frames = layer.Key.StartsWith("catalog/", StringComparison.Ordinal) && offsets.Length >= 4
                ? layer with { Count = 4 }
                : layer;
            for (var i = 0; i < frames.Count; i++)
            {
                var point = offsets.Length == 1 ? offsets[0][i % offsets[0].Length] : offsets[i][0];
                CaptureFrame(frames, i, sheet, point.X, point.Y);
            }
        }
        if (!layers[0].Key.StartsWith("catalog/", StringComparison.Ordinal))
        {
            _objects = null;
            _arcade = null;
        }
    }

    private void CaptureFrame(Layer layer, int index, Sheet sheet, int x, int y)
    {
        if (!_frames.TryGetValue(layer.Key, out var frames))
            _frames.Add(layer.Key, frames = new StationImage[layer.Count]);
        frames[index] = Read(sheet, x, y, layer.Width, layer.Height);
    }

    internal StationImage CatalogSprite(string id) => CatalogSprite(id, 0);

    internal StationImage CatalogSprite(string id, int facing)
    {
        var item = GizmoSpriteCatalog.Find(id) ?? throw new ArgumentException();
        if (item.Crew == 8)
            return IoCManager.Resolve<IEntityManager>().System<GizmoCrewSprites>().Portrait(id);
        if (item.Crew >= 0)
            return BuildCrew()[$"crew{item.Crew}_{facing}"];
        var key = "catalog/" + item.Id;
        if (!_frames.ContainsKey(key))
            _cache.GetResource<RSIResource>(new ResPath("/Textures/" + item.Path + ".rsi"), false);
        var frames = _frames[key];
        return Trim(frames[facing < frames.Length ? facing : 0]);
    }

    private readonly Dictionary<int, OwnedTexture> _uniforms = new();

    internal Texture CrewIcon(int role)
    {
        if (_uniforms.TryGetValue(role, out var cached))
            return cached;
        var size = new Vector2i(32, 32);
        var icon = IoCManager.Resolve<IClyde>().CreateBlankTexture<Rgba32>(size, "gizmo-profession");
        icon.SetSubImage<Rgba32>((0, 0), size, CrewPicture(role).Pixels);
        return _uniforms[role] = icon;
    }

    internal StationImage CrewPicture(int role) =>
        BuildCrew()[$"crew{role}_0"];

    private static StationImage Read(Sheet sheet, int x, int y, int width = 32, int height = 32)
    {
        var source = sheet.GetPixelSpan();
        var pixels = new Rgba32[width * height];
        for (var row = 0; row < height; row++)
            source.Slice((y + row) * sheet.Width + x, width).CopyTo(pixels.AsSpan(row * width));
        return new StationImage(width, height, width / 2, height - 3, pixels);
    }

    internal Dictionary<string, StationImage> BuildCrew()
    {
        if (_objects != null)
            return _objects;
        LoadFrames(false);
        var objects = new Dictionary<string, StationImage>();
        ComposeCrew(objects);
        return _objects = objects;
    }

    private static StationImage Blank(int w = 32, int h = 32, int y = 29) =>
        new(w, h, w / 2, y, new Rgba32[w * h]);

    private void Over(StationImage dst, string key, int dir = 0, int tint = 0xffffff, int y = 0)
    {
        var src = _frames[key][dir].Pixels;
        for (var i = 0; i < src.Length; i++)
        {
            var pixel = src[i];
            var j = i + y * 32;
            if (pixel.A == 0 || (uint) j >= dst.Pixels.Length)
                continue;
            var back = dst.Pixels[j];
            var a = pixel.A;
            var b = (255 - a) * back.A / 255;
            byte Mix(int fore, int channel, int rear) =>
                (byte) ((fore * (channel & 255) * a / 255 + rear * b) / (a + b));
            dst.Pixels[j] = new Rgba32(Mix(pixel.R, tint >> 16, back.R), Mix(pixel.G, tint >> 8, back.G),
                Mix(pixel.B, tint, back.B), (byte) (a + b));
        }
    }

    private void ComposeCrew(Dictionary<string, StationImage> objects)
    {
        string[][] uniforms =
        [
            ["engineering", "belt", "glasses", "hat"],
            ["engineering_hazard", "belt", "hardhat"],
            ["medical", "coat", "mask", "nurse"],
            ["clown", "wig"],
            ["security", "vest", "cap"],
            ["chef", "apron", "toque"],
            [],
            ["hydro"],
        ];
        int[] skin = [0xffd0a2, 0x9e684c, 0xf6c29b, 0xffd2b5, 0xbd805f, 0xf1bc94, 0, 0xe7a980];
        string[] styles = ["", "", "bob", "", "business", "", "", "ponytail"];
        for (var dir = 0; dir < 4; dir++)
        {
            for (var role = 0; role < uniforms.Length; role++)
            {
                if (role == 6)
                    continue;
                var avatar = Blank();
                objects[$"crew{role}_{dir}"] = avatar;
                foreach (var part in new[] { "l_leg", "r_leg", "l_foot", "r_foot", "torso_m", "l_arm", "r_arm", "l_hand", "r_hand", "head_m" })
                    Over(avatar, part, dir, skin[role]);
                Over(avatar, "eyes", dir, 0x285678);
                if (styles[role] != "")
                    Over(avatar, styles[role], dir, role == 2 ? 0x923e24 : 0x4c3025);
                Over(avatar, uniforms[role][0], dir);
                if (role == 3)
                    Over(avatar, "shoes", dir);
                else
                    Over(avatar, "boots", dir, role == 2 ? 0xc8eeee : 0x453944);
                for (var i = 1; i < uniforms[role].Length; i++)
                    Over(avatar, uniforms[role][i], dir);
            }
        }
    }
}
