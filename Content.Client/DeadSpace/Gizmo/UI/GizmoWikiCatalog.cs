// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiCatalog
{
    internal sealed record Part(GizmoPartPrototype Type, string Name, string[] Installed, string Fields,
        string Commands, string[] Details);

    internal sealed record Page(string Id, string Group, string Title, string Body, string[] Links,
        string Source = "", string Layout = "", int Category = -1, string Lesson = "", string Tags = "",
        string Family = "", string Signature = "", Part? Component = null)
    {
        public string SearchText { get; } = string.Join("\n", new[] { Id, Title, Body, Source, Layout, Tags, Lesson, Signature,
            Component?.Commands, Component?.Fields, Component?.Name, string.Join("\n", Component?.Details ?? []) });
    }

    internal static readonly string[] Groups =
    [
        "hardware", "terminal", "vim", "script", "ui", "robots", "network", "games", "hub",
        "parts", "widgets", "functions", "samples", "lessons",
    ];

    internal readonly Dictionary<string, Page> Pages = new();
    private readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase);

    internal static string L(string key) => Loc.GetString("gizmo-wiki-" + key);

    public GizmoWikiCatalog(IPrototypeManager prototypes, IReadOnlyList<GizmoTerminalPartInfo> installed)
    {
        Pages.Add("home", new Page("home", "", L("home"), L("intro"),
            ["first", "editor", "flash", "panel", "controller", "game", "learn", "access", "wifi", "delay", "solder"]));
        foreach (var group in Groups)
            Pages.Add(group, new Page(group, "", L(group), L(group + "-info"), []));

        void Article(string group, string id, string links)
        {
            var body = L(id + "-info").Replace("\n", "\n\n");
            if (id == "events")
                body += "\n\n" + string.Join("   ", Enum.GetNames<GizmoEventKind>().Select(x => x.ToLowerInvariant()));
            var sampleId = id switch
            {
                "panel" => "counter",
                "style" => "med",
                "navigation" => "pages",
                "wall" => "hall",
                _ => id,
            };
            GizmoWikiSamples.Examples.TryGetValue(sampleId, out var sample);
            if (id == "display")
                sample = (GizmoWikiSamples.Examples["click"].Source, """
                    <screen wall="off">
                      <text value="{status}"/>
                      <button id="check">OK</button>
                    </screen>
                    """);
            var layout = id == "warehouse" ? GizmoWikiSamples.Examples["counter"].Layout : sample.Layout;
            Pages.Add(id, new Page(id, group, L(id), body, links.Split(' '), sample.Source ?? GuideSource(id), layout ?? ""));
        }

        Article("hardware", "first", "wiring flash delay lesson-0-flashlight");
        Article("hardware", "wiring", "first solder parts lesson-0-flashlight");
        Article("hardware", "solder", "wiring flash projects");
        Article("hardware", "instruments", "lesson-1-air part-air lesson-1-grid cases");
        Article("hardware", "service", "flash problems projects");
        Article("hardware", "flash", "editor delay sim problems");
        Article("hardware", "problems", "shell wiring sim parts");
        Article("terminal", "shell", "editor blocks projects parts");
        Article("terminal", "blocks", "lesson-0-flashlight lesson-0-alarm events flash");
        Article("terminal", "sim", "flash delay errors");
        Article("terminal", "share", "editor projects git");
        Article("terminal", "safety", "problems projects part-watchdog");
        Article("terminal", "antivirus", "safety shell");
        Article("vim", "editor", "keys modes flash projects");
        Article("vim", "keys", "editor errors delay");
        Article("vim", "selection", "keys errors delay");
        Article("vim", "modes", "panel game samples lessons");
        Article("vim", "errors", "sim flash catch");
        Article("script", "events", "messages waiting triggers lamp delay order");
        Article("script", "triggers", "pressure air visits events");
        Article("script", "variables", "settings loops scope toggle loop order collections");
        Article("script", "settings", "variables states statemachine");
        Article("script", "loops", "variables loop callbacks fn-set");
        Article("script", "procedures", "scope oop callbacks nuggets average catch functions");
        Article("script", "scope", "procedures variables oop");
        Article("script", "oop", "records states procedures order");
        Article("script", "records", "oop states order");
        Article("script", "states", "statemachine records messages order");
        Article("script", "statemachine", "states events waiting fn-profile");
        Article("script", "callbacks", "procedures fn-filter fn-sort fn-set");
        Article("script", "messages", "waiting order states warehouse hall signals");
        Article("script", "waiting", "events messages delay catch");
        Article("ui", "panel", "counter delivery widget-button widget-value");
        Article("ui", "display", "part-display panel wall med widget-screen");
        Article("ui", "wall", "fn-led hall widget-tiles widget-wall lesson-1-video");
        Article("ui", "style", "med widget-style widget-grid widget-theme");
        Article("ui", "navigation", "pages widget-mode widget-page access");
        Article("robots", "motion", "patrol lesson-0-companion lesson-1-plotva vectors");
        Article("robots", "manipulator", "storeitem apply part-arm lesson-1-transfer");
        Article("robots", "dock", "motion manipulator robotics");
        Article("robots", "operator", "dock motion controller");
        Article("robots", "factory", "lesson-1-route lesson-1-transfer lesson-1-forge lesson-1-line lesson-1-ship");
        Article("robots", "cases", "lesson-1-flashlight lesson-1-kit lesson-1-locker lesson-1-gate lesson-1-fill");
        Article("network", "wifi", "warehouse hall part-wifi controller");
        Article("network", "radio", "part-radio part-com wifi");
        Article("network", "controller", "lesson-1-remote lesson-1-pilot widget-pilot wifi");
        Article("network", "video", "lesson-1-video lesson-1-remote widget-camera wall");
        Article("network", "access", "widget-access lesson-1-gate lesson-1-locker users");
        Article("network", "pda", "lesson-1-pda widget-pda access");
        Article("games", "game", "gamequeries gamekeys maps hud cartridge lesson-2-snake");
        Article("games", "gamekeys", "fn-x fn-y fn-hit gamequeries");
        Article("games", "maps", "lesson-2-rooms lesson-2-rescue platforms campaign");
        Article("games", "platforms", "lesson-2-jump maps campaign");
        Article("games", "topdown", "gamequeries lesson-2-factory lesson-2-scouts maps");
        Article("games", "hud", "lesson-2-blankui lesson-2-pairs lesson-2-sudoku panel");
        Article("games", "campaign", "maps hud cartridge");
        Article("games", "cartridge", "game projects controller");
        Article("hub", "learn", "lessons lesson-0-flashlight lesson-1-air lesson-2-snake");
        Article("hub", "projects", "git nuggets learn solder");
        Article("hub", "transfer", "git projects flash");
        Article("hub", "git", "projects nuggets shell");
        Article("hub", "nuggets", "include versions libraries procedures projects");
        Article("hub", "include", "nuggets versions libraries bonus");
        Article("hub", "versions", "include libraries git");
        Article("hub", "libraries", "include nuggets procedures errors");
        Article("samples", "lamp", "delay wiring flash");
        Article("samples", "delay", "first flash toggle lesson-0-flashlight");
        Article("samples", "toggle", "variables lamp lesson-0-flashlight");
        Article("samples", "greet", "visits voice events");
        Article("samples", "order", "messages variables");
        Article("samples", "shift", "lesson-1-shift triggers");
        Article("samples", "visits", "variables lesson-0-guard");
        Article("samples", "weapon", "triggers lesson-1-sec");
        Article("samples", "voice", "greet lesson-1-plotva");
        Article("samples", "patrol", "motion lesson-1-plotva");
        Article("samples", "pressure", "air average triggers");
        Article("samples", "average", "procedures pressure");
        Article("samples", "loop", "variables collections");
        Article("samples", "click", "panel widget-button");
        Article("samples", "catch", "procedures errors");
        Article("samples", "air", "pressure lesson-1-air");
        Article("samples", "siren", "lesson-0-beacon motion");
        Article("samples", "storeitem", "manipulator apply");
        Article("samples", "apply", "manipulator storeitem");
        Article("samples", "med", "style wall");
        Article("samples", "counter", "panel warehouse hall");
        Article("samples", "delivery", "panel widget-input widget-select");
        Article("samples", "pages", "navigation widget-page");
        Article("samples", "warehouse", "counter hall wifi");
        Article("samples", "hall", "warehouse wall wifi");
        Article("samples", "bonus", "nuggets procedures");
        AddFunctions();

        foreach (var type in prototypes.EnumeratePrototypes<GizmoPartPrototype>().OrderBy(x => x.Prefix))
        {
            var id = "part-" + type.Prefix;
            var matching = installed.Where(p => p.Part == type.ID).ToArray();
            var info = matching.FirstOrDefault() ??
                new GizmoTerminalPartInfo(type.Prefix + "1", type.ID, type.Role, GizmoTerminalLink.Cold, type.Harmful);
            var status = matching.Select(p => p.Name + "   " +
                Loc.GetString("gizmo-terminal-link-" + p.Link.ToString().ToLowerInvariant())).ToArray();
            var part = new Part(type, info.Name, status, GizmoPartHelp.Fields(type),
                GizmoPartHelp.Commands(type, info.Name), GizmoPartHelp.Details(type.ID.ToLowerInvariant()));
            var links = Pages.Values.Where(p => p.Family != "" && p.Links.Contains(id)).Select(p => p.Id);
            Pages.Add(id, new Page(id, "parts", Loc.GetString(type.Name), L("part-" + type.Prefix),
                [.. links, "wiring", "problems", "events"], GizmoPartHelp.Example(type, info.Name),
                Tags: type.ID + " " + type.Prefix + "1 " + string.Join(" ", status), Component: part));
            _aliases[type.Prefix + "1"] = id;
            foreach (var match in matching)
                _aliases[match.Name] = id;
        }

        foreach (var name in GizmoPartHelp.Widgets)
        {
            var lines = GizmoPartHelp.Describe("ui " + name, [], prototypes);
            var links = new List<string>();
            var body = new List<string>();
            var markup = new List<string>();
            foreach (var line in lines.Skip(1))
            {
                if (!line.StartsWith(":help ui ", StringComparison.Ordinal))
                {
                    if (line.TrimStart().StartsWith('<') && line.TrimEnd().EndsWith('>'))
                        markup.Add(line);
                    else
                        body.Add(line);
                    continue;
                }
                foreach (var topic in line.Split(":help ui ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (GizmoPartHelp.Widgets.Contains(topic))
                        links.Add("widget-" + topic);
                }
            }
            links.Add("panel");
            links.Add("widgets");
            var id = "widget-" + name;
            Pages.Add(id, new Page(id, "widgets", lines[0], string.Join("\n", body), links.Distinct().ToArray(),
                Layout: WidgetExample(name, markup)));
            _aliases["ui " + name] = _aliases["<" + name + ">"] = id;
        }

        for (var i = 0; i < GizmoHubWindow.LessonTabs.Length; i++)
        {
            foreach (var entry in GizmoHubWindow.Lessons(i))
            {
                var id = $"lesson-{i}-{entry.Key}";
                var path = "GizmoHub / " + Loc.GetString("gizmo-hub-learn") + " / " +
                    Loc.GetString("gizmo-hub-" + GizmoHubWindow.LessonTabs[i]) + " / " + entry.Title;
                var links = i switch
                {
                    0 => new[] { "blocks", "wiring", "flash" },
                    1 => new[] { "panel", "modes", "flash" },
                    _ => new[] { "game", "maps", "cartridge" },
                };
                var tags = i == 1 ? ":example " + entry.Key : "";
                Pages.Add(id, new Page(id, "lessons", entry.Title, GizmoHubWindow.LessonDescription(i, entry.Key),
                    links, Category: i, Lesson: entry.Key, Tags: path + "\n" + tags));
                if (i == 1)
                    _aliases[tags] = id;
            }
        }

        _aliases["ооп"] = _aliases["struct"] = "oop";
        _aliases["enum"] = "states";
        _aliases["state"] = _aliases["goto"] = "statemachine";
        _aliases["const"] = _aliases["config"] = "settings";
        _aliases["while"] = _aliases["repeat"] = _aliases["for"] = _aliases["switch"] = "loops";
        _aliases["after"] = _aliases["await"] = "waiting";
        _aliases["emit"] = "messages";
        _aliases["function"] = _aliases["return"] = "procedures";
        _aliases["нагетсы"] = _aliases["наггетсы"] = _aliases[":nuggets"] = "nuggets";
        _aliases["import"] = _aliases[":lib"] = "libraries";
        _aliases["held"] = _aliases["score"] = "gamekeys";
        _aliases["gizmoui"] = "ui";
        _aliases["gizmoscript"] = "script";
        _aliases["gizmohub"] = "hub";
        _aliases[":flash"] = "flash";
        _aliases[":make"] = "errors";
        _aliases[":board"] = "script";
        _aliases[":ui"] = "ui";
        _aliases[":game"] = "game";
        _aliases["sh"] = "terminal";
    }

    internal IEnumerable<Page> In(string group) => Pages.Values.Where(p => (p.Family == "" ? p.Group : p.Family) == group);

    internal string Resolve(string query)
    {
        query = query.Trim().ToLowerInvariant();
        if (query == "")
            return "home";
        if (Pages.ContainsKey(query))
            return query;
        if (_aliases.TryGetValue(query, out var id))
            return id;
        return "?" + query;
    }

    internal IEnumerable<Page> Search(string query)
    {
        query = query.Trim();
        var exact = Resolve(query);
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Pages.Values.Where(p => p.Id == exact || terms.All(word => p.SearchText.Contains(word, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(p => p.Id == exact ? 0 : p.Lesson.Equals(query, StringComparison.OrdinalIgnoreCase) ? 1 :
                p.Title.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 2 :
                p.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ? 3 : 4);
    }
}
