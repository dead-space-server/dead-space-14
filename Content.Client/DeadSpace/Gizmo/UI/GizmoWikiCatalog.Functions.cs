// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiCatalog
{
    private void AddFunctions()
    {
        var family = "";

        void Family(string id)
        {
            family = id;
            Pages.Add(id, new Page(id, "functions", L(id), L(id + "-info"), ["procedures", "samples", "parts"]));
        }

        void Function(string name, string source, string[] links, string? syntax = null)
        {
            var id = "fn-" + name;
            var signature = syntax ?? GizmoPartHelp.Signature(name);
            Pages.Add(id, new Page(id, "functions", name + "()", L(id), links, source,
                Family: family, Signature: signature));
            _aliases[name + "()"] = _aliases[name] = id;
        }

        Family("math");
        Function("rand", "on start\n  roll = floor(rand(1, 7))\nend", ["fn-floor", "part-random"]);
        Function("time", "on start\n  began = time()\nend\non tick\n  elapsed = time() - began\nend", ["fn-schedule", "part-shift"]);
        Function("abs", "on start\n  delta = abs(18 - 25)\nend", ["fn-min", "fn-max"]);
        Function("round", "on start\n  first = round(2.5)\n  second = round(3.5)\n  temp = round(21.86 * 10) / 10\nend", ["fn-floor", "fn-ceil"]);
        Function("min", "on start\n  level = min(120, 100)\nend", ["fn-max"]);
        Function("max", "on start\n  left = max(0, 3 - 7)\nend", ["fn-min"]);
        Function("floor", "on start\n  a = floor(2.9)\n  b = floor(-2.1)\nend", ["fn-ceil", "fn-round"]);
        Function("ceil", "on start\n  boxes = ceil(12 / 5)\nend", ["fn-floor", "fn-round"]);
        Function("sqrt", "on start\n  diagonal = sqrt(3 * 3 + 4 * 4)\nend", ["fn-length"]);
        Function("sin", "on start\n  dy = 4 * sin(90)\nend", ["fn-cos", "fn-atan2"]);
        Function("cos", "on start\n  dx = 4 * cos(0)\nend", ["fn-sin", "fn-atan2"]);
        Function("atan2", "on start\n  angle = atan2(1, 0)\nend", ["fn-sin", "fn-cos", "fn-direction"]);

        Family("strings");
        Function("len", "on start\n  size = len(\"SOS\")\nend", ["fn-count"]);
        Function("upper", "on start\n  label = upper(\"med-2\")\nend", ["fn-lower"]);
        Function("lower", "on start\n  command = lower(\"OPEN\")\nend", ["fn-upper", "fn-contains"]);
        Function("contains", "on start\n  found = contains(\"MedBay\", \"med\")\n  known = contains(set(2, 4), 4)\nend", ["fn-find", "fn-set"]);
        Function("replace", "on start\n  label = replace(\"A-1-2\", \"-\", \"/\")\nend", ["fn-sub"]);
        Function("sub", "on start\n  code = sub(\"ID42-X\", 2, 2)\nend", ["fn-len", "fn-split"]);
        Function("num", "on start\n  amount = num(\"12.5\") + 1\nend", ["fn-str", "fn-fromhex"]);
        Function("str", "on start\n  label = \"ID \" + str(42)\nend", ["fn-num", "fn-property"]);
        Function("split", "on start\n  section = split(\"A/B/C\", \"/\", 1)\nend", ["fn-sub", "fn-item"]);
        Function("bin", "on start\n  bits = bin(10)\nend", ["fn-hex"]);
        Function("hex", "on start\n  code = hex(255)\nend", ["fn-fromhex", "fn-bin"]);
        Function("fromhex", "on start\n  value = fromhex(\"FF\")\nend", ["fn-hex", "fn-num"]);

        Family("collections");
        Function("count", "on start\n  total = count(\"A,B,A\")\nend", ["fn-item", "fn-len"]);
        Function("item", "on start\n  room = item(\"Bar,Med,Hall\", 1)\nend", ["fn-count", "fn-find"]);
        Function("push", "on start\n  rooms = \"A,B\"\n  rooms = push(rooms, \"C\")\nend", ["fn-item", "fn-count"]);
        Function("find", "on start\n  index = find(\"A,B,C\", \"B\")\nend", ["fn-contains", "fn-item"]);
        Function("array", "on start\n  grid = array(2, 3)\n  grid[0, 1] = 9\nend", ["fn-rows", "fn-cols", "fn-rank", "fn-resize"]);
        Function("rows", "on start\n  grid = array(2, 3)\n  height = rows(grid)\nend", ["fn-array", "fn-cols"]);
        Function("cols", "on start\n  grid = array(2, 3)\n  width = cols(grid)\nend", ["fn-array", "fn-rows"]);
        Function("rank", "on start\n  dims = rank(array(2, 3))\nend", ["fn-array"]);
        Function("resize", "on start\n  data = array(2)\n  data = resize(data, 4)\nend", ["fn-array", "fn-len"]);
        Function("set", "on start\n  rooms = set(\"A\", \"B\", \"A\")\n  total = count(rooms)\nend", ["fn-add", "fn-remove", "fn-contains"]);
        Function("dict", "on start\n  stock = dict()\n  stock[\"box\"] = 7\n  amount = stock[\"box\"]\nend", ["fn-keys", "fn-count"]);
        Function("add", "on start\n  ids = set(1, 2)\n  ok = add(ids, 3)\nend", ["fn-set", "fn-remove"]);
        Function("remove", "on start\n  ids = set(1, 2)\n  ok = remove(ids, 2)\nend", ["fn-add", "fn-set"]);
        Function("union", "on start\n  ids = union(set(1, 2), set(2, 3))\nend", ["fn-intersection", "fn-difference"]);
        Function("intersection", "on start\n  ids = intersection(set(1, 2), set(2, 3))\nend", ["fn-union", "fn-difference"]);
        Function("difference", "on start\n  ids = difference(set(1, 2), set(2, 3))\nend", ["fn-intersection", "fn-union"]);
        Function("sort", "on start\n  ids = sort(set(7, 2, 5))\n  first = item(ids, 0)\nend", ["fn-set", "fn-filter"]);
        Function("keys", "on start\n  data = dict()\n  data[\"med\"] = 5\n  names = keys(data)\nend", ["fn-dict", "fn-item"]);
        Function("filter", "function high(n)\n  return n > 1\nend\non start\n  ids = filter(set(1, 2, 3), high)\nend", ["fn-scan", "fn-sort"]);

        Family("vectors");
        Function("rotate", "on start\n  p = rotate(vector(2, 0), 90, vector(0, 0))\nend", ["fn-vector", "fn-direction"]);
        Function("direction", "on start\n  dir = direction(vector(1, 2), vector(5, 2))\nend", ["fn-normalize", "fn-distance"]);
        Function("normalize", "on start\n  dir = normalize(vector(0, 5))\nend", ["fn-length", "fn-direction"]);
        Function("project", "on start\n  p = project(vector(2, 3), vector(0, 0), vector(4, 0))\nend", ["fn-inside", "fn-vector"]);
        Function("inside", "on start\n  ok = inside(vector(2, 1), vector(0, 0), vector(4, 3))\nend", ["fn-project"]);
        Function("localpos", "on start\n  p = localpos(position())\nend", ["fn-worldpos", "fn-position", "part-gps"]);
        Function("worldpos", "on start\n  p = worldpos(vector(2, 0))\nend", ["fn-localpos", "fn-position", "part-gps"]);
        Function("length", "on start\n  size = length(vector(3, 4))\nend", ["fn-distance", "fn-normalize"]);
        Function("position", "on start\n  here = position()\n  xpos = here[0]\n  ypos = here[1]\nend", ["fn-localpos", "fn-worldpos", "part-gps"]);
        Function("vector", "on start\n  p = vector(3, 4)\n  xpos = p[0]\nend", ["fn-length", "fn-position"]);
        Function("distance", "on start\n  tiles = distance(vector(0, 0), vector(3, 4))\nend", ["fn-position", "fn-length"]);

        Family("users");
        Function("eventitem", "on event \"insert\"\n  obj = eventitem()\n  if obj then\n    inserted = inserted + 1\n  end\nend", ["fn-eventuser", "widget-slot"]);
        Function("eventuser", "on click \"check\"\n  user = eventuser()\n  label = property(user, \"name\")\nend", ["fn-actor", "fn-eventitem"]);
        Function("actor", "on click \"check\"\n  user = actor()\n  allowed = access(user, \"Medical\")\nend", ["fn-access", "widget-button"]);
        Function("access", "on click \"confirm\"\n  if access(actor(), \"Medical\") then\n    approved = approved + 1\n  end\nend", ["fn-actor", "widget-access"]);
        Function("page", "on click \"more\"\n  ok = page(\"details\")\nend", ["widget-page", "pages"]);
        Function("screen", "on click \"add\"\n  total = total + 1\n  ok = screen(\"count\", total)\nend", ["widget-value", "counter"]);
        Function("led", "on start\n  ok = led(\"green\")\nend", ["wall", "fn-screen"]);
        Function("input", "on click \"amount\"\n  amount = num(input())\nend", ["widget-input", "fn-actor"]);
        Function("picture", "on start\n  caption = picture()\nend", ["part-photo"]);
        Function("pilot", "on start\n  driver = pilot()\nend", ["part-mmi", "widget-pilot"]);

        Family("signals");
        Function("in", "on tick\n  pressed = in(button1)\nend", ["fn-read", "part-button"]);
        Function("read", "on start\n  pressure = read(atmos1, \"pressure\")\nend", ["part-atmos", "fn-in"]);
        Function("network", "on start\n  ok = network(\"channel\", \"med\")\n  named = network(\"name\", \"robot2\")\n  peers = network(\"list\")\nend", ["part-wifi", "fn-call"]);
        Function("publish", "on start\n  ok = publish(\"beds\", 3)\nend", ["fn-fetch", "fn-atomic", "part-wifi"]);
        Function("fetch", "on start\n  free = num(fetch(\"beds\"))\nend", ["fn-publish", "part-wifi"]);
        Function("call", "on start\n  ok = call(\"robot2\", \"order\", 7)\nend", ["fn-network", "fn-reply", "part-wifi"]);
        Function("reply", "on signal wifi1\n  ok = reply(\"OK\")\nend", ["part-wifi", "fn-call"]);
        Function("pda", "on start\n  ok = pda(\"Ready\")\nend", ["part-pda", "widget-pda"]);
        Function("remember", "on click \"save\"\n  ok = remember(\"visitor\", actor())\nend", ["fn-recall", "fn-actor"]);
        Function("recall", "on start\n  visitor = recall(\"visitor\")\n  visible = valid(visitor)\nend", ["fn-remember", "fn-valid"]);
        Function("tag", "on start\n  room = tag(\"room\")\nend", ["fn-mark", "part-reader", "part-labeler"]);
        Function("bus", "on start\n  ok = bus(\"a\", \"ready\", 1)\nend", ["fn-wire", "fn-child"]);
        Function("wire", "on start\n  ok = wire(\"ready\")\nend", ["part-bus", "fn-bus"]);
        Function("atomic", "on start\n  total = atomic(\"visits\", 1)\nend", ["fn-compare", "fn-fetch", "part-wifi"]);
        Function("compare", "on start\n  ok = compare(\"dock\", \"free\", \"busy\")\nend", ["fn-atomic", "fn-publish", "part-wifi"]);

        Family("robotics");
        Function("move", "on start\n  ok = move(\"back\", 2)\nend", ["part-motor", "fn-turn", "fn-lidar"]);
        Function("turn", "on start\n  ok = turn(\"left\")\nend", ["part-motor", "fn-move"]);
        Function("speed", "on start\n  rate = speed(0.5)\nend", ["fn-move", "part-motor"]);
        Function("dock", "on start\n  ok = dock(\"now\", \"unload\")\nend", ["part-motor", "fn-charge"]);
        Function("lidar", "on start\n  free = lidar(\"forward\")\nend", ["part-lidar", "fn-move"]);
        Function("charge", "on start\n  sent = charge()\nend", ["part-transfer", "fn-dock"]);
        Function("hitch", "on start\n  ok = hitch()\nend", ["fn-unhitch", "part-grab"]);
        Function("unhitch", "on start\n  ok = unhitch()\nend", ["fn-hitch", "part-grab"]);
        Function("strap", "on start\n  ok = strap()\nend", ["fn-unstrap", "part-arm"]);
        Function("unstrap", "on start\n  ok = unstrap()\nend", ["fn-strap", "part-arm"]);
        Function("magnet", "on start\n  ok = magnet(1)\nend", ["part-feet"]);
        Function("shield", "on start\n  ok = shield(1)\nend", ["part-guard", "fn-speed"]);
        Function("attach", "on start\n  carrier = attach()\nend", ["part-clip", "fn-valid"]);
        Function("beacon", "on start\n  ok = beacon(\"home\")\nend", ["fn-seek", "part-gps"]);
        Function("seek", "on start\n  ok = seek(\"home\")\nend", ["fn-beacon", "part-motor"]);
        Function("task", "on start\n  ok = task(\"Delivery\")\nend", ["fn-move", "fn-queue"]);
        Function("schedule", "on start\n  hour = floor(schedule() / 3600)\nend", ["part-clock", "fn-time"]);

        Family("items");
        Function("offer", "on start\n  ok = offer()\nend", ["part-arm", "fn-equip"]);
        Function("equip", "on start\n  ok = equip(\"Wrench\")\nend", ["part-arm", "part-tool", "fn-bay"]);
        Function("cancel", "on start\n  ok = cancel()\nend", ["part-arm", "part-tool"]);
        Function("touch", "on start\n  ok = touch()\nend", ["fn-select", "fn-alternate", "part-arm"]);
        Function("alternate", "on start\n  ok = alternate()\nend", ["fn-touch", "fn-actions", "part-arm"]);
        Function("actions", "on start\n  names = actions()\n  total = len(names)\nend", ["fn-verb", "part-arm"]);
        Function("verb", "on click \"list\"\n  names = actions()\nend\non click \"run\"\n  if len(names) > 0 then\n    ok = verb(names[0])\n  end\nend", ["fn-actions", "part-arm"]);
        Function("scan", "on start\n  tools = scan(\"tool\")\n  total = count(tools)\nend", ["part-eye", "fn-filter", "fn-select"]);
        Function("reserve", "on start\n  items = scan(\"item\")\n  ok = reserve(item(items, 0))\nend", ["fn-unreserve", "fn-scan", "part-wifi"]);
        Function("unreserve", "on start\n  obj = recall(\"cargo\")\n  ok = unreserve(obj)\nend", ["fn-reserve", "fn-recall", "part-wifi"]);
        Function("select", "on start\n  items = scan(\"tool\")\n  ok = select(item(items, 0))\nend", ["fn-scan", "fn-valid", "fn-inspect"]);
        Function("valid", "on start\n  obj = recall(\"cargo\")\n  visible = valid(obj)\nend", ["fn-recall", "fn-select"]);
        Function("property", "on start\n  items = scan(\"tool\")\n  label = property(item(items, 0), \"name\")\nend", ["fn-inspect", "fn-scan"]);
        Function("queue", "on start\n  obj = recall(\"cargo\")\n  total = queue(obj, 5)\nend", ["part-priority", "fn-recall"]);
        Function("weigh", "on start\n  mass = weigh()\nend", ["part-scales", "fn-select"]);
        Function("inspect", "on start\n  label = inspect(\"name\")\nend", ["fn-property", "fn-select"]);
        Function("openbox", "on start\n  ok = openbox()\nend", ["part-arm", "fn-stow", "fn-retrieve"]);
        Function("stow", "on start\n  ok = stow()\nend", ["part-arm", "fn-retrieve"]);
        Function("retrieve", "on start\n  ok = retrieve()\nend", ["part-arm", "fn-stow"]);

        Family("devices");
        Function("station", "on start\n  seconds = station(\"shuttle\")\nend", ["part-link", "fn-machine"]);
        Function("machine", "on start\n  recipes = machine(\"recipes\", 0)\nend", ["part-machine", "fn-station"]);
        Function("lightgroup", "on start\n  changed = lightgroup(\"brightness\", 1.5)\nend", ["part-link", "fn-station"]);
        Function("zone", "on start\n  enabled = zone()\n  near = zone(recall(\"cargo\"))\nend", ["fn-recall"]);
        Function("finish", "on start\n  best = finish(\"top\")\nend", ["part-race"]);
        Function("stage", "on start\n  ok = stage(\"star\", 1, 0, 8)\nend", ["part-scene"]);
        Function("bay", "on start\n  active = bay(\"cargo\", 4)\nend", ["part-arm", "fn-equip"]);
        Function("port", "on start\n  state = port(\"light1\")\n  hp = port(\"light1\", \"health\")\nend", ["part-light", "fn-read"]);
        Function("child", "on start\n  ok = child(\"ready\", 1)\nend", ["part-sub", "fn-bus"]);
        Function("divert", "on start\n  ok = divert(\"east\")\nend", ["part-port", "part-sort"]);
        Function("alarm", "on start\n  ok = alarm(1)\nend", ["fn-siren"]);
        Function("mark", "on start\n  ok = mark(\"room\", \"med\")\nend", ["fn-tag", "part-labeler", "part-mark"]);

        Family("effects");
        Function("notify", "on start\n  ok = notify(\"chime\", 5, 60)\nend", ["part-snd", "fn-tone"]);
        Function("music", "on start\n  playing = music()\n  if playing then\n    ok = music(\"stop\")\n  end\nend", ["part-synth", "fn-note", "fn-rhythm"]);
        Function("emote", "on start\n  ok = emote(\"wave\")\nend", ["part-pose", "fn-eyes"]);
        Function("eyes", "on start\n  ok = eyes(\"happy\")\nend", ["part-pose", "fn-face"]);
        Function("mood", "on start\n  joy = mood(\"joy\")\n  updated = mood(\"joy\", joy + 5)\nend", ["part-petbox", "fn-pet"]);
        Function("pet", "on start\n  hunger = pet(\"play\")\nend", ["part-petbox", "fn-mood"]);
        Function("note", "on start\n  ok = note(0, \"ding\", 0.3, 60)\nend", ["part-synth", "fn-rhythm"]);
        Function("siren", "on start\n  ok = siren(\"amber\", \"silent\", 4)\nend", ["part-siren", "fn-alarm"]);
        Function("rhythm", "on start\n  beat = rhythm(100)\nend", ["part-synth", "fn-note"]);
        Function("beaconalert", "on start\n  ok = beaconalert()\nend", ["part-sos"]);
        Function("paint", "on start\n  ok = paint(\"badge\", \"medical\")\nend", ["part-pose", "fn-eyes"]);
        Function("face", "on start\n  ok = face(\"happy\")\nend", ["fn-eyes"]);
        Function("tone", "on start\n  ok = tone(\"ding\")\nend", ["part-snd", "fn-notify"]);

        Family("control");
        Function("sleep", "on start\n  ok = sleep(\"click,press\")\nend", ["events"]);
        Function("raise", "on start\n  try\n    raise(\"empty\")\n  catch\n    reason = error\n  end\nend", ["catch", "errors"]);
        Function("listen", "on start\n  ok = listen(\"restart\")\nend", ["part-watchdog"]);
        Function("profile", "on start\n  current = profile(\"idle\")\nend", ["procedures"]);

        Family("gamequeries");
        Function("x", "on start\n  sprite player 70 110 hamster\n  pos = x(player)\nend",
            ["fn-y", "fn-hit", "gamekeys"], "x(sprite)");
        Function("y", "on start\n  sprite snack 70 8 apple\nend\non tick\n  move snack 0 2\n  if y(snack) > 150 then\n    place snack 70 0\n  end\nend",
            ["fn-x", "fn-hit", "gamekeys"], "y(sprite)");
        Function("hit", "on start\n  sprite player 70 110 hamster\n  sprite snack 70 8 apple\nend\non tick\n  move snack 0 2\n  if hit(player, snack) then\n    score 1\n    place snack 70 8\n  end\nend",
            ["fn-x", "fn-y", "gamekeys"], "hit(sprite, other)");

        void Cell(string name, string target, string related)
        {
            Function(name, $"on tap\n  {target} = {name}(selfx, selfy)\nend",
                ["fn-" + related, "topdown", "lesson-2-factory"], name + "(x, y)");
        }

        Cell("partat", "kind", "turnat");
        Cell("cargoat", "load", "partat");
        Cell("turnat", "facing", "partat");
        Cell("floorat", "terrainid", "valueat");
        Cell("valueat", "amount", "cargoat");
        Cell("selectedat", "chosen", "pathstate");
        Cell("pathstate", "route", "selectedat");
        Cell("visibleat", "now", "seenat");
        Cell("seenat", "explored", "visibleat");
    }
}
