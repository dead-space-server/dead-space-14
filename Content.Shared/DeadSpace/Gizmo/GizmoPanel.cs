// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Arcade;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GizmoMapSourceComponent : Component
{
    [AutoNetworkedField] public string Source = "";
    [AutoNetworkedField] public int Revision;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GizmoPanelComponent : Component
{
    [DataField, AutoNetworkedField] public bool Wall = true;
    [DataField] public bool Portable;
    [DataField] public bool Passenger;
    public bool FromDisplay;
    public bool Mobile => Portable || Passenger || FromDisplay;
    [AutoNetworkedField] public GizmoWallFace? Face;
    [AutoNetworkedField] public Color? Led;
}

[Serializable, NetSerializable]
public enum GizmoPanelKey : byte { Screen }

[Serializable, NetSerializable]
public sealed class GizmoPanelReady : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class GizmoPanelInput(string id, string value, int revision, bool cancelled = false) : BoundUserInterfaceMessage
{
    public readonly string Id = id;
    public readonly bool Cancelled = cancelled;
    public readonly string Value = value;
    public readonly int Revision = revision;
}

[Serializable, NetSerializable]
public sealed class GizmoPanelView(string layout, string page, Dictionary<string, string> values, bool locked, int revision)
    : BoundUserInterfaceMessage
{
    public readonly string Layout = layout;
    public readonly string Page = page;
    public readonly Dictionary<string, string> Values = values;
    public readonly bool Locked = locked;
    public readonly int Revision = revision;
}

public sealed partial class GizmoShortcutEvent : Content.Shared.Actions.InstantActionEvent;

public sealed class GizmoWidget(string kind)
{
    public readonly string Kind = kind;
    public string Id = "";
    public string Caption = "";
    public string Tip = "";
    public string Confirm = "";
    public string Access = "";
    public string Effect = "";
    public string Source = "";
    public string Binding = "";
    public bool Direct;
    public string Page = "";
    public string Color = "";
    public string Background = "";
    public int Max = 100;
    public int Min;
    public int Step = 1;
    public int Columns = 2;
    public int Height = 160;
    public int Lines = 5;
    public int[] Weights = [];
    public string Match = "1";
    public string Selection = "";
    public string Fixed = "";
    public string[] Tiles = [];
    public Dictionary<string, string>? Captions;
    public bool InlinePad;
    public int Rows = 9;
    public int Group;
    public string Unit = "";
    public GizmoWidget? Condition;
    public int Size = 14;
    public int Gap = 8;
    public string Align = "left";
    public string[] Choices = [];
    public readonly List<GizmoWidget> Children = new();
    public static bool IsBay(string name) => name is ['b', 'a', 'y', >= '1' and <= '8'];
    public bool Input => Kind is "cells" or "button" or "switch" or "input" or "slider" or "select"
        or "number" or "stepper" or "dpad" or "keypad" or "tabs" or "list"
        or "verb" or "action" or "dialog" or "palette" or "slot" or "map" or "drop" or "pilot";

    public bool VisibleFor(Func<string, string> read)
    {
        for (var condition = Condition; condition != null; condition = condition.Condition)
            if (read(condition.Binding) != condition.Match)
                return false;
        return true;
    }

    public static string[] Items(string value)
    {
        if (value.Length > 96 || !GizmoLayout.PlainText(value))
            return [];
        return value.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => item.Length <= 80).Distinct().Take(8).ToArray();
    }

    public bool Accepts(string text, Func<string, string> read)
    {
        if (text.Length > 80 || !GizmoLayout.PlainText(text) || !VisibleFor(read))
            return false;
        return Kind switch
        {
            "cells" => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var cell) &&
                cell >= 0 && cell < Columns * Rows,
            "button" or "verb" or "action" => text == "1",
            "slot" => text == "" || NetEntity.TryParse(text, out _),
            "palette" => GizmoLayout.Hex(text),
            "drop" => Choices.Contains(text),
            "map" => Point(text),
            "switch" => text is "1" or "0",
            "select" or "tabs" => Choices.Contains(text),
            "list" => Items(read(Binding)).Contains(text),
            "slider" or "number" or "stepper" =>
                int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) &&
                number >= Min && number <= Max && (number - Min) % Step == 0,
            "dpad" => text is "up" or "left" or "stop" or "right" or "down",
            "keypad" => text is "clear" or "enter" || text.Length == 1 && char.IsAsciiDigit(text[0]),
            "input" => true,
            "dialog" => Choices.Length == 0 || Choices.Contains(text),
            _ => false,
        };
    }

    private static bool Point(string text)
    {
        var pair = text.Split(',');
        return pair.Length == 2 && pair.All(p => int.TryParse(p, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var n) && n is >= -2048 and <= 2048);
    }

    public string Reading(string raw)
    {
        if (Kind == "lamp")
            return Caption + (raw == Match ? " +" : " -");
        return Unit == "" || raw == "" ? raw : raw + " " + Unit;
    }
}

public sealed class GizmoLayout
{
    public const int Limit = 24000;
    public const string Sample = """
        <screen theme="engineering" mode="shared">
          <column>
            <text size="22">Gizmo</text>
            <progress value="{charge}" max="100"/>
            <button id="check">OK</button>
            <text value="{status}"/>
          </column>
        </screen>
        """;
    public readonly GizmoWidget Root = new("root");
    public string Accent = "";
    public string Title = "";
    public readonly HashSet<string> AccessTags = new();
    public readonly List<GizmoWidget> Elements = new();
    public readonly Dictionary<string, GizmoWidget> Inputs = new();
    public readonly HashSet<string> Bindings = new();
    public readonly HashSet<string> Pages = new();
    public string FirstPage = "";
    public string Dock = "";
    public string Mode = "shared";
    public string Theme = "station";
    public string Skin = "";
    public string Background = "";
    public bool PublicWall = true;
    public bool Glow = true;
    public bool Marquee;
    public int Width = 1;
    public int Height = 1;
    private static readonly Regex Name = new(@"^[a-z][a-z0-9_]{0,23}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Attr = new("\\G\\s+([a-z]+)=\"([^\"<>\\r\\n]{0,96})\"", RegexOptions.CultureInvariant);

    private static readonly Regex Definition = new(@"<component id=""([a-z][a-z0-9_]{0,23})"">([\s\S]*?)</component>", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Instance = new(@"<use component=""([a-z][a-z0-9_]{0,23})"" prefix=""([a-z][a-z0-9_]{0,23})""(?: label=""([^""<>]{0,48})"")?\s*/>", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static bool Expand(ref string source)
    {
        var templates = new Dictionary<string, string>();
        foreach (Match m in Definition.Matches(source))
        {
            var body = m.Groups[2].Value;
            if (templates.Count >= 12 || body.Length > 4096 || body.Contains("<use") || body.Contains("<component") ||
                !templates.TryAdd(m.Groups[1].Value, body))
                return false;
        }
        var rest = Definition.Replace(source, "");
        var result = new System.Text.StringBuilder();
        var cursor = 0;
        foreach (Match m in Instance.Matches(rest))
        {
            if (!templates.TryGetValue(m.Groups[1].Value, out var body) || !PlainText(m.Groups[3].Value))
                return false;
            result.Append(rest, cursor, m.Index - cursor);
            result.Append(body.Replace("$id", m.Groups[2].Value).Replace("$label", m.Groups[3].Value));
            if (result.Length > Limit)
                return false;
            cursor = m.Index + m.Length;
        }
        source = result.Append(rest, cursor, rest.Length - cursor).ToString();
        return source.Length <= Limit;
    }

    public static bool Hex(string s) => s.Length == 7 && s[0] == '#' && s.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef") < 0;

    public static bool PlainText(string text)
    {
        var spacing = false;
        foreach (var ch in text)
        {
            if (ch is '\u534d' or '\u5350' or >= '\u2500' and <= '\u259f' or >= '\u2800' and <= '\u28ff' ||
                char.IsControl(ch) || char.IsSurrogate(ch) || char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.Format ||
                char.IsWhiteSpace(ch) && (ch != ' ' || spacing))
                return false;
            spacing = ch == ' ';
        }
        return true;
    }

    public static bool TryParse(string source, out GizmoLayout result, out int line, bool graphics = false, bool game = false)
    {
        result = new GizmoLayout();
        line = 1;
        if (source is not { Length: > 0 and <= Limit } || source.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            return false;
        if (!game && source.Contains("<component", StringComparison.Ordinal) && !Expand(ref source))
            return false;
        var stack = new Stack<GizmoWidget>();
        stack.Push(result.Root);
        var pos = 0;
        var total = 0;
        var labels = 0;
        var controls = 0;
        var styles = new Dictionary<string, GizmoWidget>();
        while (pos < source.Length)
        {
            if (char.IsWhiteSpace(source[pos]))
            {
                if (source[pos++] == '\n')
                    line++;
                continue;
            }
            var parent = stack.Peek();
            if (source[pos] != '<')
            {
                var end = source.IndexOf('<', pos);
                if (end < 0 || end - pos > 96 || parent.Kind is not ("text" or "button" or "switch" or "heading" or "lamp" or "verb" or "inspect" or "action" or "drop" or "drag" or "notice" or "dialog" or "slot"))
                    return false;
                parent.Caption = source[pos..end].Trim();
                if (!PlainText(parent.Caption))
                    return false;
                pos = end;
                continue;
            }
            var close = source.IndexOf('>', pos);
            if (close < 0 || close - pos > 384)
                return false;
            var raw = source[(pos + 1)..close].Trim();
            pos = close + 1;
            if (raw.StartsWith('/'))
            {
                if (stack.Count == 1 || parent.Weights.Length != 0 && parent.Weights.Length != parent.Children.Count ||
                    stack.Pop().Kind != raw[1..])
                    return false;
                continue;
            }
            var single = raw.EndsWith('/');
            if (single)
                raw = raw[..^1].TrimEnd();
            var at = raw.IndexOf(' ');
            if (at < 0)
                at = raw.Length;
            var kind = raw[..at];
            if (stack.Count >= 9 || ++total > (graphics ? 192 : 128) ||
                parent.Kind is not ("root" or "screen" or "column" or "row" or "page" or "table" or "scroll" or "grid" or "when") ||
                (parent == result.Root) != (kind == "screen") || parent == result.Root && parent.Children.Count != 0 ||
                !(game && kind == "cells") && !(!game && kind is "verb" or "inspect" or "action" or "palette" or "notice" or "dialog" or "ledger" or "slot" or "sprite" or "portrait" or "drag" or "drop" or "map" or "camera" or "pilot") && kind is not ("screen" or "column" or "row" or "text" or "heading" or "button" or "progress" or "page"
                    or "style" or "switch" or "slider" or "input" or "select" or "icon" or "chart" or "table" or "scroll" or "meter"
                    or "grid" or "when" or "number" or "stepper" or "dpad" or "keypad" or "tabs" or "list"
                    or "lamp" or "readout" or "log"))
                return false;
            if (kind is "text" or "heading" or "lamp" or "readout" or "log" && ++labels > (graphics ? 96 : 64))
                return false;
            var node = new GizmoWidget(kind)
            {
                Page = parent.Page,
                Access = parent.Access,
                Condition = parent.Kind == "when" ? parent : parent.Condition,
            };
            var attrs = new HashSet<string>();
            while (at < raw.Length)
            {
                var match = Attr.Match(raw, at);
                if (!match.Success)
                    return false;
                var key = match.Groups[1].Value;
                var s = match.Groups[2].Value;
                if (!attrs.Add(key))
                    return false;
                at += match.Length;
                switch (key)
                {
                    case "mode" when kind == "pilot" && s is "robot" or "keys":
                        node.Direct = s == "robot";
                        break;
                    case "title" when kind == "screen" && !game && s.Length <= 48 && PlainText(s):
                        result.Title = s;
                        break;
                    case "tip" when !game && PlainText(s):
                        node.Tip = s;
                        break;
                    case "confirm" when !game && kind is "button" or "slot" && PlainText(s):
                        node.Confirm = s;
                        break;
                    case "access" when !game && parent.Access == "" && kind is not ("screen" or "style") &&
                        s.Length is > 0 and <= 40 && s.All(char.IsAsciiLetterOrDigit):
                        node.Access = s;
                        result.AccessTags.Add(s);
                        if (result.AccessTags.Count > 12)
                            return false;
                        break;
                    case "effect" when !game && s is "blink" or "fade" or "smooth":
                        node.Effect = s;
                        break;
                    case "icon" when kind is "verb" or "action" && s is "button" or "light" or "motor" or "speaker" or "display" or "sensor" or "battery":
                        node.Source = s;
                        break;
                    case "source" when kind is "slot" or "sprite" or "portrait" or "map" && s.Length is > 0 and <= 64 &&
                        s.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'):
                        node.Source = s;
                        break;
                    case "accent" when !game && kind == "screen" && Hex(s):
                        result.Accent = s;
                        break;
                    case "dock" when game && kind == "screen" && s is "top" or "bottom" or "full" or "overlay":
                        result.Dock = s;
                        break;
                    case "layout" when kind == "dpad" && s is "cross" or "line":
                        node.InlinePad = s == "line";
                        break;
                    case "up" or "left" or "stop" or "right" or "down" when kind == "dpad":
                    case "clear" or "enter" when kind == "keypad":
                        if (string.IsNullOrWhiteSpace(s) || s.Length > 16 || !PlainText(s))
                            return false;
                        (node.Captions ??= new())[key] = s;
                        break;
                    case "tiles" when kind == "cells":
                        node.Tiles = s.Split(',');
                        if (node.Tiles.Length > 9 || node.Tiles.Any(tile =>
                                tile is not ("mint" or "blue" or "gold" or "red" or "white" or "gray") &&
                                GizmoSpriteCatalog.Find(tile) == null))
                            return false;
                        break;
                    case "rows" when kind == "cells" && int.TryParse(s, out var rows) && rows is >= 1 and <= 16:
                        node.Rows = rows;
                        break;
                    case "group" when kind == "cells" && int.TryParse(s, out var group) && group is >= 1 and <= 12:
                        node.Group = group;
                        break;
                    case "selected" or "fixed" when kind == "cells" && Name.IsMatch(s):
                        result.Bindings.Add(s);
                        if (key == "selected")
                            node.Selection = s;
                        else
                            node.Fixed = s;
                        break;
                    case "id" when Name.IsMatch(s): node.Id = s; break;
                    case "value" when s.Length >= 3 && s[0] == '{' && s[^1] == '}' && Name.IsMatch(s[1..^1]):
                        node.Binding = s[1..^1];
                        result.Bindings.Add(node.Binding);
                        break;
                    case "max" when int.TryParse(s, out var max) && max is >= 1 and <= 1000000: node.Max = max; break;
                    case "size" when int.TryParse(s, out var size) && size is >= 10 and <= 32: node.Size = size; break;
                    case "cols" when kind is "grid" or "cells" && int.TryParse(s, out var cols) && cols >= 1 && cols <= (kind == "cells" ? 16 : 6):
                        node.Columns = cols;
                        break;
                    case "weights" when kind == "row" && !single:
                        var ratios = s.Split(',');
                        if (ratios.Length > 8)
                            return false;
                        node.Weights = new int[ratios.Length];
                        for (var i = 0; i < ratios.Length; i++)
                            if (!int.TryParse(ratios[i], out node.Weights[i]) || node.Weights[i] is < 1 or > 12)
                                return false;
                        break;
                    case "height" when kind == "scroll" && int.TryParse(s, out var height) && height is >= 48 and <= 480:
                        node.Height = height;
                        break;
                    case "height" when kind == "sprite" && result.Skin != "" && int.TryParse(s, out var pixels) && pixels is >= 64 and <= 192:
                        node.Height = pixels;
                        break;
                    case "lines" when kind == "log" && int.TryParse(s, out var lines) && lines is >= 2 and <= 12:
                        node.Lines = lines;
                        break;
                    case "min" when kind is "number" or "stepper" &&
                        int.TryParse(s, out var min) && min is >= -1000000 and <= 1000000:
                        node.Min = min;
                        break;
                    case "step" when kind == "stepper" && int.TryParse(s, out var step) && step is >= 1 and <= 1000000:
                        node.Step = step;
                        break;
                    case "equals" when kind is "when" or "lamp" && s != "" && PlainText(s):
                        node.Match = s;
                        break;
                    case "unit" when kind is "readout" or "inspect" && s.Length <= 12 && PlainText(s):
                        node.Unit = s;
                        break;
                    case "options" when kind is "select" or "tabs" or "drop" or "dialog":
                        node.Choices = s.Split('|');
                        if (node.Choices.Length > (kind == "select" ? 24 : 10) || node.Choices.Any(choice => !PlainText(choice)))
                            return false;
                        break;
                    case "name" when kind == "icon" && s is "ok" or "alert" or "power" or "robot" or "lock" or "heart" or "arrow":
                        node.Caption = s;
                        break;
                    case "theme" when kind == "screen" && s is "station" or "engineering" or "medical" or "mono" or "industrial":
                        result.Theme = s;
                        break;
                    case "skin" when !game && kind == "screen" && s is "orbit" or "foundry" or "phosphor":
                        result.Skin = s;
                        break;
                    case "mode" when kind == "screen" && s is "shared" or "personal" or "exclusive" or "observe":
                        result.Mode = s;
                        break;
                    case "background" when kind is "screen" or "row" or "column" or "style" &&
                        (s is "red" or "green" or "blue" or "gold" or "black" || !game && Hex(s)):
                        if (kind == "screen")
                            result.Background = s;
                        else
                            node.Background = s;
                        break;
                    case "wall" when kind == "screen" && s is "on" or "off": result.PublicWall = s == "on"; break;
                    case "glow" when kind == "screen" && s is "on" or "off": result.Glow = s == "on"; break;
                    case "marquee" when kind == "screen" && s is "on" or "off": result.Marquee = s == "on"; break;
                    case "tiles" when kind == "screen" && s is "1x1" or "2x1" or "1x2" or "2x2" or "3x2" or "4x2":
                        result.Width = s[0] - '0';
                        result.Height = s[2] - '0';
                        break;
                    case "color" when s is "red" or "green" or "gold" or "blue" or "white" || !game && Hex(s): node.Color = s; break;
                    case "align" when s is "left" or "center" or "right": node.Align = s; break;
                    case "gap" when int.TryParse(s, out var gap) && gap is >= 0 and <= 24: node.Gap = gap; break;
                    case "style" when styles.TryGetValue(s, out var style):
                        if (!attrs.Contains("color"))
                            node.Color = style.Color;
                        if (kind is "row" or "column" or "style" && !attrs.Contains("background"))
                            node.Background = style.Background;
                        if (!attrs.Contains("size"))
                            node.Size = style.Size;
                        if (!attrs.Contains("align"))
                            node.Align = style.Align;
                        if (!attrs.Contains("gap"))
                            node.Gap = style.Gap;
                        break;
                    default: return false;
                }
            }
            if (kind == "cells" && (node.Binding.Length == 0 || node.Columns * node.Rows > 256) ||
                kind is "when" or "list" or "lamp" or "readout" or "log" && node.Binding == "" ||
                kind is "number" or "stepper" && (node.Min >= node.Max || node.Step > node.Max - node.Min) ||
                kind == "tabs" && (node.Choices.Length is < 2 or > 6 ||
                    node.Choices.Any(v => v.Length is 0 or > 80) || node.Choices.Distinct().Count() != node.Choices.Length))
                return false;
            if (kind == "style")
            {
                if (!single || node.Id == "" || !styles.TryAdd(node.Id, node))
                    return false;
                continue;
            }
            if (kind == "page")
            {
                if (parent.Kind != "screen" || node.Id == "" || result.Pages.Count >= 16 || !result.Pages.Add(node.Id))
                    return false;
                if (result.FirstPage == "")
                    result.FirstPage = node.Id;
                node.Page = node.Id;
            }
            if (kind is "verb" or "action" or "inspect" && (parent.Kind is not ("screen" or "when") || node.Page != "") ||
                kind is "camera" or "pilot" && result.Elements.Any(n => n.Kind == kind) ||
                kind is "sprite" or "slot" && node.Source == "" ||
                kind == "slot" && !GizmoWidget.IsBay(node.Source) && node.Source is not ("gizmo_in" or "gizmo_out" or "gizmo_aux" or "gizmo_disk") ||
                kind == "slot" && result.Elements.Any(n => n.Kind == "slot" && n.Source == node.Source) ||
                kind == "portrait" && node.Source is not ("self" or "target" or "passenger") ||
                kind == "drop" && node.Choices.Length == 0 ||
                kind == "drag" && (node.Id == "" || result.Elements.Any(n => n.Kind == "drag" && n.Id == node.Id)) ||
                kind is "action" or "verb" or "inspect" or "map" or "portrait" or "slot" or "ledger" &&
                    result.Elements.Count(n => n.Kind == kind) >= (kind is "map" or "ledger" ? 1 : kind == "slot" ? 8 : 6))
                return false;
            result.Elements.Add(node);
            if (node.Input)
            {
                controls += kind switch
                {
                    "keypad" => 12,
                    "dpad" => 5,
                    "stepper" => 2,
                    "tabs" => node.Choices.Length,
                    "list" => 8,
                    _ => 1,
                };
                if (controls > (graphics ? 80 : 64) || node.Id == "" || !result.Inputs.TryAdd(node.Id, node))
                    return false;
            }
            parent.Children.Add(node);
            if (!single)
                stack.Push(node);
        }
        if (result.AccessTags.Count != 0)
            result.PublicWall = false;
        var parsed = result;
        return stack.Count == 1 && result.Root.Children.Count == 1 &&
            parsed.Elements.Where(n => n.Kind is "action" or "verb" or "drop" or "drag" or "dialog").All(n => n.Caption.Length is > 0 and <= 48) &&
            parsed.Elements.Where(n => n.Kind == "drop").All(n => n.Choices.All(id => parsed.Elements.Any(d => d.Kind == "drag" && d.Id == id)));
    }
}

[Serializable, NetSerializable]
public readonly record struct GizmoFigure(float X, float Y, string Image);

[Serializable, NetSerializable]
public sealed class GizmoMatchView(int revision, int seat, int score, int best, bool over, bool won, GizmoFigure[] figures, GizmoFigure[] labels, GizmoArcadeFrame? arcade = null, string[]? hud = null, int sequence = 0, byte sound = 0, byte volume = 80, int checkpoint = -1)
    : BoundUserInterfaceMessage
{
    public readonly int Revision = revision;
    public readonly int Seat = seat;
    public readonly int Score = score;
    public readonly int Best = best;
    public readonly bool Over = over;
    public readonly bool Won = won;
    public readonly GizmoFigure[] Figures = figures;
    public readonly GizmoFigure[] Labels = labels;
    public readonly GizmoArcadeFrame? Arcade = arcade;
    public readonly string[]? Hud = hud;
    public readonly int Checkpoint = checkpoint;
    public readonly int Sequence = sequence;
    public readonly byte Sound = sound;
    public readonly byte Volume = volume;
}
