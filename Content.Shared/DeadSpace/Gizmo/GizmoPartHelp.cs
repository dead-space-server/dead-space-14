// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Prototypes;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoPartHelp
{
    public static IEnumerable<string> Shell(string query, IReadOnlyList<GizmoTerminalPartInfo> parts, IPrototypeManager prototypes)
    {
        const int pageSize = 18;
        var tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var page = 1;
        if (tokens.Length >= 2 && int.TryParse(tokens[^1], out var selected))
        {
            query = string.Join(" ", tokens, 0, tokens.Length - 1);
            page = selected;
        }
        var lines = new List<string>();
        foreach (var line in Describe(query, parts, prototypes))
        {
            var rest = line;
            while (rest.Length > GizmoOs.MaxLine)
            {
                var end = rest.LastIndexOf(' ', GizmoOs.MaxLine);
                if (end < 1)
                    end = GizmoOs.MaxLine;
                lines.Add(rest[..end]);
                rest = rest[end..].TrimStart();
            }
            lines.Add(rest);
        }
        var pages = Math.Max(1, (lines.Count + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, pages);
        if (pages > 1)
            yield return $"{query}   {page}/{pages}";
        foreach (var line in lines.Skip((page - 1) * pageSize).Take(pageSize))
            yield return line;
        if (page < pages)
            yield return $"help {query} {page + 1}";
    }

    private static string[] Topic(string name) =>
        Loc.GetString("gizmo-guide-" + name).Replace("\r", "").Split('\n');

    public static IEnumerable<string> Widgets => PanelTopics.OrderBy(key => key);

    private static readonly HashSet<string> PanelTopics =
    [
        "screen", "page", "row", "column", "table", "scroll", "style",
        "heading", "text", "icon", "progress", "meter", "chart", "button",
        "switch", "input", "slider", "select", "id", "value", "max",
        "options", "name", "theme", "color", "size", "align", "gap",
        "background", "mode", "wall", "tiles", "glow", "marquee", "grid",
        "when", "number", "stepper", "dpad", "keypad", "tabs", "list",
        "lamp", "readout", "log", "cols", "weights", "height", "lines",
        "min", "step", "equals", "unit", "mount", "limits", "network",
        "access", "verb", "action", "inspect", "component", "sprite", "portrait", "map",
        "drag", "dialog", "palette", "slot", "ledger", "notice", "effect", "tip",
        "pilot", "camera", "pda",
    ];

    private static List<string> PanelHelp(string topic)
    {
        topic = topic switch
        {
            "use" => "component",
            "confirm" => "tip",
            "drop" => "drag",
            _ => topic,
        };
        if (PanelTopics.Contains(topic))
            return Topic("ui-" + topic).ToList();
        var result = Topic("ui").ToList();
        if (topic != "")
            result.Insert(0, Loc.GetString("gizmo-guide-ui-unknown"));
        result.AddRange(GizmoExamples.Library["air"].Layout.Split('\n'));
        return result;
    }

    public static List<string> Describe(string query, IReadOnlyList<GizmoTerminalPartInfo> parts, IPrototypeManager prototypes)
    {
        query = query.Trim().ToLowerInvariant();
        var words = query.Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0 && words[0] is "ui" or "gizmoui")
            return PanelHelp(words.Length == 2 ? words[1].Trim('<', '>') : "");

        var result = new List<string>();
        var status = Loc.GetString("gizmo-guide-status");
        var signatures = GizmoParser.Functions.Concat(GizmoParser.Extra);
        switch (query)
        {
            case "hub" or "gizmohub" or "save" or "files" or "flash":
                return Topic("save").ToList();
            case "git" or "push" or "pull" or "init" or "add":
                return Topic("git").ToList();
            case "nuggets" or "include" or "lib":
                return Topic("nuggets").ToList();
            case "bench" or "schemes":
                return Topic("bench").ToList();
            case "injector":
                return Topic("injector").ToList();
            case "gps" or "patrol":
                return Topic("gps").ToList();
            case "robots" or "medic" or "seat":
                return Topic("robots").ToList();
            case "accessories" or "multitool":
                return Topic("multitool").ToList();
            case "radio":
                return Topic("radio").ToList();
            case "beacon-demo":
                result.Add(":board   :w patrol");
                result.AddRange(GizmoExamples.BeaconProgram.Split('\n'));
                result.Add(":ui   :w patrol_ui");
                result.AddRange(GizmoExamples.BeaconPanel.Split('\n'));
                result.Add(":preview   :flash");
                return result;
            case "examples":
                result.Add(Loc.GetString("gizmo-guide-examples"));
                result.AddRange(GizmoExamples.Library.Keys.Select(k => ":example " + k));
                return result;
            case "events":
                result.Add(Loc.GetString("gizmo-guide-events"));
                result.AddRange(new[] { "on press button1", "on event \"arrival\"",
                    "on change gps1.x delta 1 cooldown 2", "on above air1.pressure 120", "on below air1.pressure 90" });
                result.AddRange(Enum.GetNames<GizmoEventKind>().Select(x => x.ToLowerInvariant()));
                return result;
            case "functions":
                result.Add(Loc.GetString("gizmo-guide-functions"));
                result.AddRange(signatures.Distinct().Order().Select(Signature));
                return result;
            case "sprite":
            case "sprites":
            case "skin":
            case "decor":
                result.AddRange(Topic("sprites"));
                return result;
            case "actors":
            case "puzzle":
            case "lamps":
            case "enemy":
            case "gamecode":
                return Loc.GetString("gizmo-work-cookbook").Split('\n').ToList();
            case "platform":
            case "platforms":
            case "side":
            case "fx":
                return Topic("platform").ToList();
            case "rooms":
            case "room":
                return Topic("rooms").ToList();
            case "mapedit":
            case "studio":
            case "rules":
            case "sounds":
            case "inspect":
            case "script":
                return Topic("studio").ToList();
            case "hud":
            case "sudoku":
            case "snake":
            case "crew":
            case "cells":
                return Topic("game-ui").ToList();
            case "config":
                return Topic("settings").ToList();
            case "vertex":
            case "sector":
            case "geo":
            case "map":
            case "design":
            case "tile":
                result.AddRange(Topic("map"));
                result.Add(":mapedit   :help rooms   :help rules   :inspect");
                return result;
            case "loadmap":
            case "game":
                result.Add(":game    :make game    :run    :pause    :sprites    :flashcart");
                result.Add(Loc.GetString("gizmo-guide-game"));
                result.Add(":hud    :crew    :sudoku    :snake    :help hud");
                result.Add(Loc.GetString("gizmo-arcade-help"));
                result.Add(":mapedit   :help rooms   :map   :map E1M1   :map WL6   :help map   :help rules");
                result.AddRange(new[] { "loadmap \"E1M1\"", "loadmap \"WL6\"" });
                result.Add(Loc.GetString("gizmo-arcade-keys"));
                return result;
            case "errors":
                result.Add(Loc.GetString("gizmo-guide-errors"));
                result.Add("NO_TARGET    OUT_OF_RANGE    HAND_FULL    NO_SLOT");
                result.Add("DENIED    NO_ACCESS    TIMEOUT    UNPOWERED");
                result.Add(Loc.GetString("gizmo-guide-access"));
                return result;
            case "editor":
                result.AddRange(Topic("editing"));
                result.Add(":rename old new   :format   :unused   :fold   :unfold");
                result.Add(":sim   :sim add item 3 2   :sim add wall 4 2");
                result.Add(":sim add target 6 3   :sim press button1   :sim tick   :sim reset");
                result.Add(":mock part field value   :step");
                return result;
        }
        if (signatures.Contains(query))
        {
            result.Add(Signature(query));
            result.AddRange(Details(query));
            result.AddRange(parts.Where(p => prototypes.TryIndex<GizmoPartPrototype>(p.Part, out var type) &&
                Commands(type, p.Name).Contains(query + "(", StringComparison.Ordinal)).Select(p => p.Name + "   " + Link(p)));
            return result;
        }

        string Link(GizmoTerminalPartInfo p) => Loc.GetString("gizmo-terminal-link-" + p.Link.ToString().ToLowerInvariant());
        if (query == "throw")
        {
            result.Add(Loc.GetString("gizmo-guide-throw"));
            foreach (var arm in parts.Where(p => p.Role is Role.Arm or Role.Puller))
                result.Add($"throw {arm.Name}   {Link(arm)}");
            if (result.Count == 1)
                result.Add(Loc.GetString("gizmo-guide-throw-missing"));
            return result;
        }

        if (parts.Count == 0)
        {
            result.Add(Loc.GetString("gizmo-guide-none"));
            return result;
        }

        var part = parts.FirstOrDefault(p => p.Name == query);
        if (part == null)
        {
            foreach (var candidate in parts)
            {
                if (!prototypes.TryIndex<GizmoPartPrototype>(candidate.Part, out var type) ||
                    !candidate.Name.StartsWith(type.Prefix, StringComparison.Ordinal))
                    continue;
                var number = candidate.Name[type.Prefix.Length..];
                if (!string.Equals(type.ID + number, query, StringComparison.OrdinalIgnoreCase))
                    continue;
                part = candidate;
                break;
            }
        }

        if (part == null || !prototypes.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
        {
            result.Add(Loc.GetString(query == "parts" ? "gizmo-guide-parts" : "gizmo-guide-unknown"));
            foreach (var item in parts)
            {
                if (prototypes.TryIndex<GizmoPartPrototype>(item.Part, out var p))
                    result.Add($"{item.Name}   {Loc.GetString(p.Name)}   {Link(item)}");
            }
            return result;
        }

        result.Add($"{part.Name}   {Loc.GetString(proto.Name)}");
        if (part.Name != query)
            result.Add(Loc.GetString("gizmo-guide-alias", ("name", part.Name)));
        result.Add($"{status}   {Link(part)}");
        result.Add($"{proto.Width}×{proto.Height}   {Loc.GetString("gizmo-guide-pins")}   {string.Join("  ", proto.Pins.Select(pin => pin.Name))}");
        if (prototypes.TryIndex<EntityPrototype>(proto.Item, out var itemProto) && itemProto.Description.Length != 0)
            result.Add(itemProto.Description);
        var name = part.Name;
        var fields = Fields(proto);
        if (fields != "")
        {
            result.Add(Loc.GetString("gizmo-guide-fields"));
            result.Add(fields);
        }

        var commands = Commands(proto, name);
        if (commands != "")
        {
            result.Add(Loc.GetString("gizmo-guide-commands"));
            result.Add(commands);
        }
        if (part.Role is >= Role.PowerFeed and <= Role.CrewFeed)
            result.Add(Loc.GetString("gizmo-guide-feed"));

        result.AddRange(Details(proto.ID.ToLowerInvariant()));
        var light = parts.FirstOrDefault(p => p.Role == Role.Light && p.Link == GizmoTerminalLink.Ok);
        var example = Example(proto, name, light?.Name);
        if (example.Length != 0)
        {
            result.Add(Loc.GetString("gizmo-guide-example"));
            result.AddRange(example.Split('\n'));
        }
        else
            result.Add(Loc.GetString("gizmo-guide-passive"));
        return result;
    }

    public static string[] Details(string topic) => topic switch
    {
        "injector" => Topic("injector"),
        "siren" => Topic("siren"),
        "led" => Topic("led"),
        "alarm" => Topic("alarm"),
        "picture" or "photo" => Topic("photo"),
        "eyes" or "animator" => Topic("eyes"),
        "strap" or "unstrap" => Topic("robots"),
        "dock" => Topic("dock"),
        "network" or "wireless" => Topic("radio"),
        "machine" => Topic("machine"),
        "station" or "stationlink" => Topic("station"),
        "arm" => Topic("arm"),
        "watchdog" or "listen" => Topic("watchdog"),
        "music" or "note" or "synth" => Topic("note"),
        "gps" => Topic("gps"),
        "motor" => [.. Topic("motion"), .. Topic("seat")],
        "move" => Topic("motion"),
        _ => [],
    };

    public static string Signature(string name) => name switch
    {
        "read" => "read(part, \"field\")",
        "in" => "in(part)",
        "time" or "weigh" or "charge" or "actions" or "cancel" or "pilot" or "schedule" or "dict" or
            "eventuser" or "eventitem" or "actor" or "beaconalert" or "attach" or "strap" or "unstrap" or "hitch" or "unhitch" or
            "touch" or "alternate" or "offer" or "openbox" or "stow" or "retrieve" => name + "()",
        "picture" => "picture()   picture(\"clear\")",
        "input" => "input()   input(\"cancelled\")",
        "upper" or "lower" or "fromhex" => name + "(text)",
        "contains" => "contains(text, part)   contains(set, value)",
        "replace" => "replace(text, from, to)",
        "sub" => "sub(text, start, length)",
        "split" => "split(text, separator, index)",
        "count" => "count(list)",
        "item" => "item(list, index)",
        "push" or "find" => name + "(list, value)",
        "bin" or "hex" => name + "(number)",
        "array" => "array(rows)   array(rows, cols)",
        "rows" or "cols" or "rank" => name + "(array)",
        "resize" => "resize(array, rows, cols)",
        "rotate" => "rotate(point, degrees, center)",
        "direction" or "distance" => name + "(from, to)",
        "normalize" or "length" => name + "(vector)",
        "project" or "inside" => name + "(point, a, b)",
        "localpos" or "worldpos" => name + "(point)",
        "raise" or "reply" => name + "(message)",
        "atomic" => "atomic(key, delta)",
        "compare" => "compare(key, expected, replacement)",
        "emote" => "emote(\"wave|salute|hat|dance|bow|jump\")",
        "sleep" => "sleep(\"click,press,signal\")",
        "notify" => "notify(\"chime\", seconds, 0..100)",
        "music" => "music(notes, repeat, volume, instrument)  music(\"stop\")",
        "rhythm" => "rhythm()   rhythm(bpm)",
        "magnet" or "shield" => name + "(0|1)",
        "equip" => "equip(\"Wrench\")",
        "verb" => "verb(name)",
        "zone" => "zone()   zone(object)",
        "port" => "port(name)   port(name, \"health\")   port(name, pin)",
        "set" => "set(a, b, ...)",
        "add" or "remove" => name + "(set, value)",
        "union" or "intersection" or "difference" => name + "(a, b)",
        "keys" => "keys(dict)",
        "scan" => "scan(\"item|tool|mob|human\")",
        "reserve" or "unreserve" or "select" or "valid" => name + "(object)",
        "turn" => "turn(degrees)   turn(\"left|right\")",
        "position" => "position()   position(object)",
        "vector" => "vector(x, y)",
        "property" => "property(object, field)",
        "access" => "access(actor(), \"Medical\")",
        "page" => "page(name)",
        "face" => "face(\"happy|sad|angry|confused|sleep\")",
        "speed" => "speed(0.1..1)",
        "task" => "task(text)",
        "publish" => "publish(key, value)",
        "fetch" or "recall" => name + "(key)",
        "queue" => "queue(object, priority)",
        "remember" => "remember(key, object)",
        "lidar" => "lidar(\"forward|left|right|back\")",
        "inspect" => "inspect(field)",
        "tone" => "tone(sound)",
        "screen" => "screen(binding, value)   screen(binding, value, \"personal\")",
        "led" => "led(color)   led(1)   led(0)   led(\"auto\")",
        "beacon" or "seek" => name + "(name)",
        "tag" => "tag()   tag(key)",
        "profile" => "profile(name)",
        "bus" => "bus(\"a|b|main\", event, value)",
        "wire" => "wire(value)",
        "move" => "move(object)   move(vector(x, y))   move(\"forward|back|left|right\", tiles)",
        "note" => "note(-12..12, \"ding\", seconds, 0..100)",
        "stage" => "stage(\"cat|flag|warning|heart|star|off\", slot, x, y)",
        "paint" => "paint(\"panel|stripe|number|badge\", value)",
        "eyes" => "eyes(\"normal|happy|alert|sleep|left|right|blink|surprise|sad|angry|squint|love|off\")",
        "mood" => "mood(\"joy|curiosity|friendliness|irritation\", 0..100)",
        "pet" => "pet(\"play|rest|attention|feed|name\", value)",
        "bay" => "bay(\"name\", capacity)",
        "listen" => "listen(\"restart|stop|backup\")",
        "station" => "station(\"crew|orders|watch|fire|evac|cycle|cycleState|seat\", ...)",
        "machine" => "machine(\"recipes|materials|jobs|queue|print|state|batch|stock|pressure|count|ready|mail|watch|recipient|forward|busy|cook|tank|fill|reclaim\", ...)",
        "lightgroup" => "lightgroup(\"on|off|color|brightness\", value)",
        "mark" => "mark(\"key\", value)",
        "finish" => "finish(\"gate|post|finish|round|winner|top|start|check|end\", number)",
        "network" => "network(\"name|channel|export|list|check|watch|flash\", value)",
        "siren" => "siren(1)   siren(lights, sound, seconds)   siren(\"off\")",
        "alarm" => "alarm(0|1)",
        "pda" => "pda(\"message\")",
        "dock" => "dock(0|1|\"now\", \"unload\")",
        "divert" => "divert(\"south|west|north|east\")",
        "child" => "child(\"event\", value)",
        "sort" => "sort(set)   sort(set, function)",
        "filter" => "filter(set, function)   filter(set, field, value)",
        "call" => "call(address, event, value)",
        "atan2" => "atan2(y, x)",
        "rand" => "rand(a, b)   rand()",
        "min" or "max" => name + "(a, b)",
        "abs" or "round" or "sin" or "cos" or "ceil" or "floor" or "sqrt" or "len" or "num" or "str" => name + "(value)",
        _ => name + "(...)",
    };

    public static string Fields(GizmoPartPrototype p) => p.Role switch
    {
        Role.PowerFeed => "ready status source generation load balance discharge apcs overload charge limit breaker tripped",
        Role.AirFeed => "ready status source pressure temperature oxygen co2 sensors alarm",
        Role.SecurityFeed => "code ready status source state open bolted welded power alarm danger",
        Role.ScienceFeed => "ready status source mode points data data:FieldEnergy experiments unlocked recipes last tech:ID loaded report cooldown busy linked rate active",
        Role.CrewFeed => "ready status source total count:Science vacant:Science fill:Science unlimited:Science",
        Role.ShiftClock => "time duration shift hour minute second evac shuttle phase",
        Role.Injector => "volume capacity reagents target result last status",
        Role.Arm => "holding item id count busy error direction result",
        Role.Motor => "speed arrived flying charge capacity error seat occupied reclined result",
        Role.DoorControl => "state auto open bolted powered welded access result",
        Role.Machine => "ready busy name powered full",
        Role.Gps => "room x y gridx gridy distance angle count beacon result grid:1 map:1 gridx:1 gridy:1 x:1 y:1 exists:1",
        Role.HealthScanner => "present name temp blood bleeding organs damagedorgans",
        Role.AtmosSensor => "pressure temperature oxygen nitrogen co2 plasma delta",
        Role.ReagentScanner => "list temp capacity count",
        Role.MaterialScanner => "present",
        Role.IdReader => "access:Engineering",
        Role.SpeciesScanner => "name",
        Role.Direction => "present distance relative",
        Role.ViewSensor => "objects name kind id distance dx dy crit selected names",
        Role.Usb => "name broken held charge count count:ID",
        Role.Keyboard => "status",
        Role.Microphone => "source operator passenger",
        Role.Sensor or Role.EmpSensor or Role.PressurePlate => "count",
        Role.Presence => "count name direction",
        Role.Touch => "item id type",
        Role.Light => "color brightness direction fade blink",
        Role.StationRadio => "channels channel ready listen signal volume sender message",
        Role.Intake => "type",
        Role.StackControl => "count issued result",
        Role.Acoustic => "angle kind",
        Role.Accelerometer => "acceleration impact thrown",
        Role.Dosimeter => "dose",
        Role.LiquidSensor => "list",
        Role.FloorSensor => "space damage grille",
        Role.Diagnostics or Role.Energy => "charge load damage infected virus broken",
        Role.ItemScanner => "id size weight anchored tool text charge damage count material clothing label color contents wires",
        Role.Contents or Role.Counter => "capacity free list",
        Role.Clock => "shift",
        Role.Radio or Role.Wireless or Role.StationLink or Role.Peripheral => "address sender channel sequence delivered skipped",
        Role.WeaponMount => "name",
        Role.Ammo => "spare",
        Role.Charge => "armed ready cooldown",
        Role.FanCharge => "ready cooldown",
        Role.Automation => p.ID switch
        {
            "ImpactLog" => "from type",
            "Bumper" => "side impact",
            "Mapper" => "tile room rooms history route",
            "Companion" => "name hunger joy curiosity friendliness irritation boredom fatigue loneliness",
            "Guard" => "active",
            "Siren" => "value light sound",
            "Photo" => "last",
            "PdaLink" => "station alert light",
            "Lidar" => "forward left right back",
            "Proximity" => "bearing",
            "RaceClock" => "checkpoint",
            _ => "",
        },
        _ => "",
    };

    public static string Commands(GizmoPartPrototype p, string name) => p.Role switch
    {
        Role.Button => $"on press {name}   in({name})",
        Role.Sensor => $"on sense {name}",
        Role.Microphone => $"on hear {name}",
        Role.Recorder => $"on hear {name}   play {name}",
        Role.SoundBank => $"play {name} \"ding\"",
        Role.Pointer => $"on point {name}",
        Role.Keyboard => $"on type {name}",
        Role.Injector => $"out {name} 5   write {name} \"target\" \"seat\"",
        Role.Arm => string.Join("  ", GizmoBlocks.HandCommands.Select(command => $"{command} {name}")) +
            $"  throw {name}  equip(\"KitchenKnife\")  offer()  cancel()  actions()  alternate()  touch()",
        Role.Puller => $"pull {name}   release {name}   throw {name}",
        Role.DoorControl => "door " + string.Join(" / ", GizmoParser.DoorModes),
        Role.Speaker or Role.SpeechSynthesizer => $"say {name} \"OK\"   beep {name}",
        Role.Display => $"show {name} \"OK\"",
        Role.Motor => $"drive {name} stop / follow / home / beacon / patrol / selected   write {name} \"seat\" \"bed\"",
        Role.Gps => $"write {name} \"grid:1\" vector(12,5)   write {name} \"select\" 1   read({name}, \"map:1\")",
        Role.Radio or Role.Wireless or Role.StationRadio => $"on signal {name}   send {name} \"OK\"",
        Role.StationLink => $"on signal {name}   pulse {name}   station(\"shuttle\")   station(\"orders\")   station(\"crew\")",
        Role.Peripheral => $"on signal {name}",
        Role.LaserPointer => $"point {name}",
        Role.Machine => "machine(\"recipes\",0)   machine(\"queue\")",
        Role.Automation => p.ID switch
        {
            "Animator" => Signature("eyes") + "   emote(\"wave\")   " + Signature("paint"),
            "MagBoot" => "magnet(1)   magnet(0)",
            "Guard" => "shield(1)   shield(0)",
            "Companion" => "mood()   pet(\"feed\")",
            "Bumper" => "on event \"bump\"",
            "Lidar" => "lidar(\"forward\")",
            "Scales" => "weigh()",
            "Watchdog" => Signature("listen"),
            "EnergyLink" => "charge()",
            "NetworkScanner" => "network(\"list\")",
            "PdaLink" => "pda(\"message\")   on event \"pda\"",
            "Photo" => $"picture()   picture(\"clear\")   read({name}, \"last\")",
            "Clip" => "attach()",
            "Priority" => "queue(target, priority)",
            "TagWriter" => "mark(\"A\")   mark(\"key\", \"value\")   tag()   tag(\"key\")",
            "Distress" => "beaconalert()",
            "Siren" => Signature("siren"),
            "Synth" => "rhythm(100)   " + Signature("note"),
            "RaceClock" => "finish(\"start\")   finish(\"check\",1)   finish(\"end\",1)   finish(\"top\")",
            "HoloStage" => Signature("stage"),
            "SubBoard" => "child()",
            _ => "",
        },
        _ when GizmoPartPrototype.Writable.Contains(p.Role) => $"out {name} 1",
        _ => "",
    };

    public static string Example(GizmoPartPrototype p, string name, string? light = null)
    {
        if (p.Role is Role.Battery or Role.Processor || p.ID is "MathCpu" or "GraphicsCpu" or "ToolDrive" or "Priority")
            return "";
        if (p.Role == Role.Button)
        {
            var action = light == null ? "presses = presses + 1" : $"out {light} 1";
            return $"on press {name}\n  {action}\nend";
        }
        if (p.Role == Role.Injector)
            return $"on start\n  amount = read({name},\"volume\")\nend";
        if (p.ID == "Siren")
            return $"on start\n  ok = siren(\"medical\",\"security\",6)\n  lamps = read({name},\"light\")\n  sound = read({name},\"sound\")\nend";
        if (p.ID == "Photo")
            return "on start\n  caption = picture()\nend";
        if (p.ID == "Bumper")
            return $"on event \"bump\"\n  hit = read({name})\nend";
        if (p.ID == "RaceClock")
            return "on start\n  best = finish(\"top\")\nend";
        var field = Fields(p).Split(' ')[0];
        var line = p.Role switch
        {
            Role.Light => $"out {name} 1",
            Role.Display => $"show {name} \"OK\"",
            Role.Speaker or Role.SpeechSynthesizer => $"say {name} \"OK\"",
            Role.Motor => $"drive {name} stop",
            Role.Arm => $"if read({name},\"holding\") then\n    held = read({name},\"item\")\n  end",
            Role.AirFeed => $"value = read({name},\"pressure\")",
            Role.PowerFeed => $"value = read({name},\"load\")",
            Role.ScienceFeed => $"value = read({name},\"mode\")",
            Role.CrewFeed => $"value = read({name},\"total\")",
            _ when field.Length > 0 => $"value = read({name},\"{field}\")",
            _ when p.Role == Role.Automation => $"value = read({name})",
            _ => $"value = in({name})",
        };
        if (p.Role is Role.AirFeed or Role.PowerFeed or Role.CrewFeed or Role.ScienceFeed)
            line = $"if read({name},\"ready\") then\n    {line}\n  else\n    value = read({name},\"status\")\n  end";
        var trigger = p.Role is Role.Speaker or Role.SpeechSynthesizer or Role.Arm ? "start" : "tick";
        return $"on {trigger}\n  {line}\nend";
    }
}
