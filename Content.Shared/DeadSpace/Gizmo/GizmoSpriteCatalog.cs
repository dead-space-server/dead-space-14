// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoSpriteCatalog
{
    public sealed class Entry(string id, string path, string state, int crew = -1)
    {
        public readonly string Id = id;
        public readonly string Path = path;
        public readonly string State = state;
        public readonly int Crew = crew;
        public readonly string Reference = crew < 0 ? path + ".rsi#" + state : id;
        public readonly SpriteSpecifier.Rsi Picture = new(new ResPath(path + ".rsi"), state);
    }

    private static readonly Dictionary<string, Entry> ByName = new(StringComparer.Ordinal);
    private static readonly Entry[] Items =
    [
        new("crew_chief", "", "", 0),
        new("crew_engineer", "", "", 1),
        new("crew_doctor", "", "", 2),
        new("crew_clown", "", "", 3),
        new("crew_security", "", "", 4),
        new("crew_chef", "", "", 5),
        new("crew_botanist", "", "", 7),
        new("table", "Structures/Furniture/Tables/generic", "full"),
        new("counter", "Structures/Furniture/Tables/counterwood", "full"),
        new("vending", "Structures/Machines/VendingMachines/cola", "normal"),
        new("commanddoor", "Structures/Doors/Airlocks/Standard/command", "closed"),
        new("medicaldoor", "Structures/Doors/Airlocks/Standard/medical", "closed"),
        new("cargodoor", "Structures/Doors/Airlocks/Standard/cargo", "closed"),
        new("hydrodoor", "Structures/Doors/Airlocks/Standard/hydroponics", "closed"),
        new("airlock", "Structures/Doors/Airlocks/Standard/basic", "closed"),
        new("apple", "Objects/Specific/Hydroponics/apple", "produce"),
        new("armor", "Clothing/OuterClothing/Armor/security", "icon"),
        new("ash", "Objects/Materials/materials", "ash"),
        new("autolathe", "Structures/Machines/autolathe", "icon"),
        new("banana", "Objects/Specific/Hydroponics/banana", "produce"),
        new("bat", "Mobs/Animals/bat", "bat"),
        new("battery", "Structures/Power/smes", "smes"),
        new("bear", "Mobs/Animals/bear", "bear"),
        new("bee", "Mobs/Animals/bee", "0"),
        new("berries", "Objects/Specific/Hydroponics/berries", "produce"),
        new("bikehorn", "Objects/Fun/bikehorn", "icon"),
        new("bookshelf", "Structures/Furniture/bookshelf", "base"),
        new("bottle", "Objects/Consumable/Drinks/waterbottle", "icon"),
        new("bucket", "Objects/Tools/bucket", "icon"),
        new("burger", "Objects/Consumable/Food/burger", "cheese"),
        new("butterfly", "Mobs/Animals/butterfly", "butterfly"),
        new("c20r", "Objects/Weapons/Guns/SMGs/c20r", "icon"),
        new("candle", "Objects/Misc/candles", "candle-big"),
        new("carrot", "Objects/Specific/Hydroponics/carrot", "produce"),
        new("cat", "Mobs/Pets/cat", "cak"),
        new("chair", "Structures/Furniture/chairs", "chair"),
        new("cherry", "Objects/Specific/Hydroponics/cherry", "produce"),
        new("chick", "Mobs/Animals/chick", "chick"),
        new("chicken", "Mobs/Animals/chicken", "icon-0"),
        new("chili", "Objects/Specific/Hydroponics/chili", "produce"),
        new("cleanbot", "Mobs/Silicon/Bots/cleanbot", "cleanbot"),
        new("cloning", "Structures/Machines/cloning", "pod_0"),
        new("combat_knife", "Objects/Weapons/Melee/combat_knife", "icon"),
        new("corgi", "Mobs/Pets/corgi", "corgi"),
        new("corn", "Objects/Specific/Hydroponics/corn", "produce"),
        new("cow", "Mobs/Animals/cow", "cow"),
        new("crab", "Mobs/Animals/crab", "crab"),
        new("crate", "Structures/Storage/Crates/generic", "icon"),
        new("crowbar", "Objects/Tools/crowbar", "icon"),
        new("defib", "Objects/Specific/Medical/defib", "icon"),
        new("demon", "_DeadSpace/Demons/demon_simple", "demon"),
        new("dice", "Objects/Fun/dice", "percentile_10"),
        new("drill", "Objects/Tools/drill", "drill_bolt"),
        new("duck", "Mobs/Animals/duck", "icon-0"),
        new("ducky", "Objects/Fun/ducky", "icon"),
        new("egg", "Objects/Consumable/Food/egg", "blue"),
        new("enforcer", "Objects/Weapons/Guns/Shotguns/enforcer", "icon"),
        new("engdoor", "Structures/Doors/Airlocks/Standard/engineering", "closed"),
        new("extinguisher", "Objects/Misc/fire_extinguisher", "fire_extinguisher_closed"),
        new("fax_machine", "Structures/Machines/fax_machine", "icon"),
        new("ferret", "Mobs/Pets/ferret", "ferret"),
        new("fire", "Effects/fire", "fire"),
        new("firebot", "Mobs/Silicon/Bots/firebot", "firebot"),
        new("flashlight", "Objects/Tools/flashlight", "flashlight"),
        new("fox", "Mobs/Animals/fox", "fox"),
        new("frog", "Mobs/Animals/frog", "frog"),
        new("fuelbarrel", "Structures/Storage/barrels", "weldbarrel"),
        new("geiger", "Objects/Tools/geiger", "geiger_base"),
        new("generator", "Structures/Power/Generation/portable_generator", "portgen0"),
        new("goat", "Mobs/Animals/goat", "goat"),
        new("gold", "Objects/Materials/ingots", "gold"),
        new("goldpile", "Objects/Materials/ingots", "gold_3"),
        new("goose", "Mobs/Animals/goose", "goose"),
        new("gps", "Objects/Devices/gps", "icon"),
        new("grape", "Objects/Specific/Hydroponics/grape", "produce"),
        new("hamster", "Mobs/Pets/hamlet", "hamster-0"),
        new("handdrill", "Objects/Tools/handdrill", "handdrill"),
        new("healthanalyzer", "Objects/Specific/Medical/healthanalyzer", "analyzer"),
        new("helmet", "Clothing/Head/Helmets/security", "icon"),
        new("hivebot", "Mobs/Aliens/hivebot", "basic"),
        new("honkbot", "Mobs/Silicon/Bots/honkbot", "honkbot"),
        new("kangaroo", "Mobs/Animals/kangaroo", "kangaroo"),
        new("l6", "Objects/Weapons/Guns/LMGs/l6", "icon"),
        new("lantern", "Objects/Tools/lantern", "lantern"),
        new("lemon", "Objects/Specific/Hydroponics/lemon", "produce"),
        new("light", "Structures/Lighting/LightPosts/small_light_post", "base"),
        new("locker", "Structures/Storage/closet", "generic_icon"),
        new("magazine", "Objects/Weapons/Guns/Ammunition/Magazine/Pistol/pistol_mag", "base"),
        new("medibot", "Mobs/Silicon/Bots/medibot", "medibot"),
        new("medipen", "Objects/Specific/Medical/medipen", "medipen"),
        new("medkit", "Objects/Specific/Medical/firstaidkits", "firstaid"),
        new("melon", "Objects/Specific/Hydroponics/watermelon", "produce"),
        new("mk58", "Objects/Weapons/Guns/Pistols/mk58", "icon"),
        new("monkey", "Mobs/Animals/monkey", "monkey"),
        new("mouse", "Mobs/Animals/mouse", "icon-0"),
        new("multitool", "Objects/Tools/multitool", "icon"),
        new("onion", "Objects/Specific/Hydroponics/onion", "produce"),
        new("orange", "Objects/Specific/Hydroponics/orange", "produce"),
        new("ore", "Objects/Materials/ore", "bananium"),
        new("penguin", "Mobs/Animals/penguin", "penguin"),
        new("pig", "Mobs/Animals/pig", "pig"),
        new("pinpointer", "Objects/Devices/pinpointer", "pinonalert"),
        new("pipe", "Structures/Piping/Atmospherics/pipe", "pipeStraight"),
        new("plant", "Structures/Furniture/potted_plants", "plant-03"),
        new("potato", "Objects/Specific/Hydroponics/potato", "produce"),
        new("powercell", "Objects/Power/power_cells", "medium"),
        new("pumpkin", "Objects/Specific/Hydroponics/pumpkin", "produce"),
        new("raccoon", "Mobs/Animals/raccoon", "raccoon"),
        new("rat", "Mobs/Animals/rat", "rat"),
        new("ratking", "Mobs/Animals/regalrat", "regalrat"),
        new("rocket", "Objects/Weapons/Guns/Launchers/rocket", "base"),
        new("rockwall", "Structures/Walls/cobblebrick_basalt", "full"),
        new("rods", "Objects/Materials/parts", "rods"),
        new("rubber_chicken", "Objects/Fun/rubber_chicken", "icon"),
        new("sandwich", "Objects/Consumable/Food/sandwich", "plain"),
        new("screwdriver", "Objects/Tools/screwdriver", "screwdriver"),
        new("shell", "Objects/Weapons/Guns/Ammunition/Casings/shotgun_shell", "base"),
        new("slime", "Mobs/Aliens/slimes", "blue_adult_slime"),
        new("slimegreen", "Mobs/Aliens/slimes", "green_adult_slime"),
        new("sloth", "Mobs/Pets/sloth", "sloth"),
        new("snail", "Mobs/Animals/snail", "snail"),
        new("snake", "Mobs/Animals/snake", "snake"),
        new("spider", "Mobs/Animals/spider", "hunter"),
        new("steelwall", "Structures/Walls/solid", "full"),
        new("stretcher", "Structures/Furniture/rollerbeds", "rollerbed"),
        new("supplybot", "Mobs/Silicon/Bots/supplybot", "supplybot"),
        new("taco", "Objects/Consumable/Food/taco", "beeftaco"),
        new("terminal", "Structures/Machines/computers", "computer"),
        new("tomato", "Objects/Specific/Hydroponics/tomato", "produce"),
        new("torch", "Objects/Misc/torch", "icon"),
        new("toxicbarrel", "Structures/Storage/barrels", "radbarrel"),
        new("vine", "Structures/Furniture/potted_plants", "plant-01"),
        new("viper", "Objects/Weapons/Guns/Pistols/viper", "icon"),
        new("walter", "Mobs/Pets/walter", "walter"),
        new("welder", "Objects/Tools/welder", "icon"),
        new("wirecutters", "Objects/Tools/wirecutters", "cutters"),
        new("woodbarrel", "Structures/Storage/barrels", "woodenbarrel"),
        new("woodwall", "Structures/Walls/wood", "full"),
        new("wrench", "Objects/Tools/wrench", "icon"),
    ];

    static GizmoSpriteCatalog()
    {
        foreach (var item in Items)
        {
            ByName.Add(item.Id, item);
            if (item.Crew < 0)
                ByName.Add(item.Reference, item);
        }
    }

    public static IReadOnlyList<Entry> All => Items;

    public static bool Portrait(string key)
    {
        if (key.Length != 29 || !key.StartsWith("cast_", StringComparison.Ordinal))
            return false;
        for (var i = 5; i < key.Length; i++)
        {
            if (key[i] is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
                return false;
        }
        return true;
    }

    public static Entry? Find(string key) =>
        Portrait(key) ? new Entry(key, "", "", 8) : key.Length <= 128 ? ByName.GetValueOrDefault(key) : null;

    public static Entry? Search(string text, int index)
    {
        if (text.Length > 96 || index < 0 || index >= Items.Length)
            return null;
        foreach (var item in Items)
        {
            if ((item.Id.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                 item.Reference.Contains(text, StringComparison.OrdinalIgnoreCase)) && index-- == 0)
                return item;
        }
        return null;
    }
}
