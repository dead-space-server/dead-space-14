// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.ContentPack;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

[Serializable, NetSerializable]
public sealed record GizmoScenarioView(string Message, string Bag, byte Sound, byte Light, byte[] Zones,
    string[] Readings, int Frame, bool Torch, int Interaction, byte[]? Lamps = null, byte Volume = 80);

public sealed partial class GizmoArcadeLevel
{
    private static GizmoArcadeLevel CompileStages(string text, IResourceManager? resources)
    {
        if (text.Length > GizmoGameCartridgeComponent.MaxSource)
            throw new GizmoScriptException(1, Loc.GetString("gizmo-map-error-size"));
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length > GizmoProject.MaxLines)
            throw new GizmoScriptException(1, Loc.GetString("gizmo-map-error-size"));
        var root = new GizmoArcadeLevel();
        var level = root;
        var start = 0;
        for (var i = 0; i <= lines.Length; i++)
        {
            if (i < lines.Length && lines[i].Trim() != ":next")
                continue;
            var first = i;
            var section = "";
            var scenario = new GizmoScenario();
            for (var n = start; n < i; n++)
            {
                var line = lines[n].Trim();
                if (line.Length > 200)
                    throw new GizmoScriptException(n + 1, Loc.GetString("gizmo-map-error-size"));
                if (line is ":rules" or ":script" or ":hud")
                {
                    if (!scenario.Sections.Add(line))
                        throw new GizmoScriptException(n + 1, Loc.GetString("gizmo-map-error-format"));
                    section = line;
                    first = Math.Min(first, n);
                    continue;
                }
                if (section == ":rules" && line == "goal script")
                    scenario.CustomGoal = true;
            }
            if (first < i || level.Stage != 0 || i != lines.Length)
                level.Scenario = scenario;
            var builder = new Builder(level);
            try
            {
                var head = string.Join("\n", lines, start, first - start);
                if (Identify(head) is GizmoArcadeMap.Hangar or GizmoArcadeMap.Castle)
                    head = Template(Identify(head), resources ?? IoCManager.Resolve<IResourceManager>());
                builder.Read(head, resources);
            }
            catch (GizmoScriptException e)
            {
                throw new GizmoScriptException(e.Line + start, e.Message);
            }
            if (level.SideView || level.Top != null)
                level.Scenario = scenario;
            if (level.Scenario != null)
                builder.Configure(lines, first, i, scenario);
            if (i == lines.Length)
                break;
            if (level.Stage + 1 >= GizmoProject.MaxStages)
                throw new GizmoScriptException(i + 1, Loc.GetString("gizmo-map-error-budget"));
            level = level.Next = new GizmoArcadeLevel { Stage = (byte) (level.Stage + 1) };
            start = i + 1;
        }
        ValidateCampaign(root);
        return root;
    }

    private sealed partial class Builder
    {
        public void Configure(string[] lines, int first, int end, GizmoScenario scene)
        {
            scene.SideView = level.SideView;
            scene.Top = level.Top;
            var section = "";
            var hud = new List<string>();
            var code = new string[end];
            var hudLine = 0;
            for (var i = first; i < end; i++)
            {
                _line = i + 1;
                var text = lines[i].Trim();
                if (text is ":rules" or ":hud" or ":script")
                {
                    section = text;
                    if (text == ":hud")
                        hudLine = _line;
                    continue;
                }
                if (text.Length == 0)
                    continue;
                if (section == ":script")
                {
                    code[i] = lines[i];
                    continue;
                }
                if (section == ":hud")
                {
                    hud.Add(text);
                    continue;
                }
                if (text.StartsWith("title ", StringComparison.Ordinal))
                {
                    if (level.Title.Length != 0 || text.Length > 54 || !GizmoLayout.PlainText(text[6..]))
                        throw Invalid("format");
                    level.Title = text[6..].Trim();
                    continue;
                }
                if (text == "goal script")
                    continue;
                var a = text.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length < 2)
                    throw Invalid("format");
                var id = a[1];
                int N(int n, int low, int high) => Number(a[n], low, high);
                Vector2 Point()
                {
                    if (level.Cells.Length == 0)
                        return new Vector2(N(2, -8192, 8192), N(3, -8192, 8192));
                    return new Vector2(N(2, 1, level.Cells[0].Length) * 64 - 32, 32 - N(3, 1, level.Cells.Length) * 64);
                }
                string Picture(string key) => key == "-" ? "" : Art(key);
                void Claim()
                {
                    if (!GizmoOs.ValidName(id) || !scene.Names.Add(id))
                        throw Invalid("symbol");
                }
                if (scene.Top != null && a[0] is not ("stage" or "global"))
                    throw Invalid("format");
                if (a[0] == "object")
                {
                    if (!level.SideView || a.Length is not (6 or 7) ||
                        a[4] is not ("boss" or "flier" or "trap" or "platform" or "pet" or "vehicle" or "turret" or "actor"))
                        throw Invalid("format");
                    scene.Bodies.Add(_props.Count, new(a[4], a.Length == 7 ? N(6, 25, 400) : 100));
                    a = ["put", id, a[2], a[3], "guard", a[5]];
                }
                switch (a[0])
                {
                    case "stage" when a.Length == 2 && GizmoOs.ValidName(id) && level.StageId == "":
                        level.StageId = id;
                        break;
                    case "global" when a.Length == 2 && GizmoOs.ValidName(id) && scene.Globals.Add(id):
                        break;
                    case "zone" when a.Length == 6 && scene.Zones.Count < 8:
                        Claim();
                        var center = Point();
                        var wide = N(4, 1, 64);
                        var tall = N(5, 1, 64);
                        if (level.Cells.Length != 0 && (N(2, 1, 64) + wide - 1 > level.Cells[0].Length ||
                            N(3, 1, 64) + tall - 1 > level.Cells.Length))
                            throw Invalid("position");
                        scene.Zones.Add(new GizmoScenario.Zone(id, center.X - 32, -center.Y - 32, wide * 64, tall * 64));
                        break;
                    case "lamp" when a.Length == 7 && scene.Lamps.Count < 6 && id != "all":
                        Claim();
                        var position = Point();
                        if (level.Locate(position) is not { Door: < 0 } lit || a[6] is not ("red" or "mint" or "blue" or "amber" or "white"))
                            throw Invalid("position");
                        scene.Lamps.Add(new GizmoScenario.Lamp(id, position, lit.Id, N(4, 16, 512), (byte) N(5, 0, 100), a[6]));
                        break;
                    case "wall" when a.Length == 4:
                    case "door" when a.Length is 4 or 5:
                        Claim();
                        if (level.Locate(Point()) is not { Door: >= 0 } door || scene.Doors.Values.Contains(door.Door))
                            throw Invalid("door");
                        scene.Doors.Add(id, door.Door);
                        if (a[0] == "wall")
                            scene.Walls.Add(door.Door, id);
                        if (a.Length == 5)
                            scene.Keys.Add(door.Door, a[4]);
                        break;
                    case "put" when a.Length is 6 or 7:
                        Claim();
                        var p = Point();
                        if (level.Locate(p) is not { Door: < 0 } sector)
                            throw Invalid("position");
                        var kind = a[4];
                        var art = Picture(a[5]);
                        var index = _props.Count;
                        var hp = a.Length == 7 ? N(6, 1, 500) : 0;
                        Prop prop;
                        if (kind is "npc" or "button" or "key" or "potion" or "shield" or "decor" or "item")
                        {
                            if (art.Length == 0 || hp != 0)
                                throw Invalid("picture");
                            var height = kind is "npc" or "decor" ? FigureHeight(art, kind == "npc" ? 48 : 25) : 25;
                            prop = new Prop(p, sector.Id, height, kind, "", 0, "", Art: art);
                        }
                        else
                        {
                            var tile = kind == "guard" || (Wolf ? kind is "elite" or "dog" : kind == "imp")
                                ? new Tile("enemy", kind, hp)
                                : Define(["tile", "!", "item", kind]);
                            prop = Wolf ? Castle(tile, p, sector.Id) : Doom(kind, p, sector.Id, hp);
                            if (art != "")
                                prop = prop with { Art = art };
                        }
                        scene.Objects.Add(id, index);
                        if (prop.Kind == "enemy")
                            scene.Actors.Add(id);
                        Add(prop, art == "" ? kind : "");
                        break;
                    case "enemy" when a.Length == 8 && a[7] is "hunt" or "guard" or "passive" or "flee" or "patrol":
                        if (!scene.Objects.TryGetValue(id, out var actor) || _props[actor].Kind != "enemy" ||
                            !scene.Enemies.TryAdd(actor, new(N(2, 1, 10000), N(3, 0, 12), N(4, 0, 100), N(5, 1, 900),
                                N(6, 1, 100), a[7])))
                            throw Invalid("format");
                        break;
                    case "weapon" when a.Length == 6:
                        if (!scene.Weapons.TryAdd(N(1, 1, 5) - 1, new(N(2, 1, 500), N(3, 1, 100), N(4, 0, 999), Picture(a[5]))))
                            throw Invalid("format");
                        break;
                    case "anim" when a.Length is >= 5 and <= 9 && a[2] is "idle" or "walk" or "shot" or "fire" or "dead" or "use":
                        if (!scene.Objects.TryGetValue(id, out var target) || scene.Animations.Count >= 48 ||
                            !scene.Animations.TryAdd((target, a[2] == "shot" ? "fire" : a[2]), a.Skip(3).Select(Art).ToArray()))
                            throw Invalid("format");
                        break;
                    case "hidden" when a.Length == 2 && scene.Objects.TryGetValue(id, out var targetId):
                        scene.Hidden.Add(targetId);
                        break;
                    default:
                        throw Invalid("format");
                }
            }
            level.Props = _props.ToArray();
            foreach (var key in scene.Keys.Values)
            {
                if (!scene.Objects.TryGetValue(key, out var id) || _props[id].Kind != "key")
                    throw Invalid("symbol");
            }
            if (scene.Sections.Contains(":hud"))
                scene.Hud = new GizmoGameHud(string.Join("\n", hud), hudLine);
            if (scene.Sections.Contains(":script"))
            {
                scene.Script = GizmoParser.Parse(string.Join("\n", code), new Dictionary<string, GizmoPartRole>(),
                    new Dictionary<string, bool>(), out var errors, true, scenario: scene);
                if (errors.Count != 0)
                    throw new GizmoScriptException(errors[0].Line, errors[0].Message);
            }
            if (scene.CustomGoal && scene.Script == null)
                throw Invalid("format");
        }
    }
}

public sealed class GizmoScenario
{
    public sealed record Zone(string Id, float X, float Y, float Width, float Height)
    {
        public bool Contains(Vector2 p) => p.X >= X && p.X < X + Width && -p.Y >= Y && -p.Y < Y + Height;
    }

    public sealed record Lamp(string Id, Vector2 Point, int Sector, int Radius, byte Power, string Color);
    public readonly List<Lamp> Lamps = new();
    public readonly Dictionary<int, string> Walls = new();
    public sealed record Body(string Role, int Scale);
    public readonly Dictionary<int, Body> Bodies = new();
    public readonly HashSet<string> Actors = new();
    public sealed record Enemy(int Health, int Speed, int Damage, int Range, int Delay, string Mode);
    public sealed record Weapon(int Damage, int Delay, int Ammo, string Picture);
    public readonly List<Zone> Zones = new();
    public readonly HashSet<string> Sections = new();
    public readonly HashSet<string> Names = new();
    public readonly Dictionary<string, int> Objects = new();
    public readonly Dictionary<string, int> Doors = new();
    public readonly Dictionary<int, string> Keys = new();
    public readonly Dictionary<int, Enemy> Enemies = new();
    public readonly Dictionary<int, Weapon> Weapons = new();
    public readonly Dictionary<(int, string), string[]> Animations = new();
    public readonly HashSet<string> Globals = new();
    public readonly Dictionary<string, int> Routes = new();
    public readonly HashSet<int> Hidden = new();
    public GizmoGameHud? Hud;
    internal bool SideView;
    internal GizmoTopPlan? Top;
    public bool CustomGoal;
    public GizmoProgram? Script;

    public void Check(string verb, string id, int line)
    {
        var ok = verb switch
        {
            "enter" or "leave" => Zones.Any(z => z.Id == id),
            "light" => id == "all" || Zones.Any(z => z.Id == id) || Lamps.Any(l => l.Id == id),
            "touch" or "jump" or "dash" or "shield" or "scale" or "summon" or "destroy" or "attack" =>
                SideView && Actors.Contains(id),
            "think" or "behave" or "speed" or "power" or "reach" or "delay" or "steer" => Actors.Contains(id),
            "interact" or "hit" => Objects.ContainsKey(id) || Walls.ContainsValue(id),
            "lock" or "unlock" or "open" or "close" => Doors.ContainsKey(id),
            "fx" => SideView && id is "blast" or "sparks" or "dust" or "smoke" or "stars",
            "sound" => GizmoAudioCatalog.Find(id) != 0,
            _ => Objects.ContainsKey(id),
        };
        if (!ok)
            throw new GizmoScriptException(line, Loc.GetString("gizmo-map-error-symbol"));
    }
}
