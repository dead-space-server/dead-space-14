// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Content.Shared.DeadSpace.Gizmo.Script;

public enum GizmoBlockKind : byte
{
    Event,
    Set,
    Add,
    If,
    Else,
    Out,
    Toggle,
    Say,
    Show,
    Beep,
    Timer,
    Drive,
    Stop,
    Send,
    Tune,
    Pulse,
    Play,
    Point,
    Pull,
    Release,
    Door,
    Dispense,
    Write,
    Fire,
    Target,
    Throw,
    Replay,
    Function,
    Call,
    Return,
    Hand,
}

public sealed class GizmoBlock
{
    public int Depth;
    public GizmoBlockKind Kind;
    public string A = "";
    public string B = "";
    public string C = "";

    public GizmoBlock Clone() => new() { Depth = Depth, Kind = Kind, A = A, B = B, C = C };

    public bool Opens => Kind is GizmoBlockKind.Event or GizmoBlockKind.Function or GizmoBlockKind.If;
}

public static class GizmoBlocks
{
    public const int MaxBlocks = 375;

    private static readonly Regex Name = new(@"^[\p{L}_][\p{L}\p{Nd}_]{0,23}$", RegexOptions.Compiled);
    private const string Atom = @"(-?\d{1,7}(\.\d{1,4})?|""[^""\r\n]{0,120}""|[\p{L}_][\p{L}\p{Nd}_]{0,23})";

    private static readonly Regex Operand = new(
        $@"^({Atom}|[\p{{L}}_][\p{{L}}\p{{Nd}}_]{{0,23}}\(\s*({Atom}(\s*,\s*{Atom}){{0,3}})?\s*\))$",
        RegexOptions.Compiled);

    private static readonly Regex CallName = new(@"^([\p{L}_][\p{L}\p{Nd}_]{0,23})\(", RegexOptions.Compiled);

    public static readonly string[] Comparisons = { "==", "!=", "<", ">", "<=", ">=" };

    public static readonly string[] HandCommands = { "grab", "drop", "use", "activate", "apply", "store", "take", "give" };

    public static readonly string[] DriveModes = { "stop", "wander", "follow", "flee", "home", "selected", "beacon", "attack", "patrol" };

    public static readonly string[] Events = { "start", "tick", "press", "sense", "hear", "timer", "scan", "signal", "type", "change", "enter", "leave", "grabbed", "released", "rotated", "failed", "arrive", "lost", "ready", "pilot", "touch", "point" };

    public static string Serialize(IEnumerable<GizmoBlock> blocks)
    {
        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            builder.Append(block.Depth.ToString(CultureInfo.InvariantCulture)).Append('\t')
                .Append(block.Kind.ToString()).Append('\t')
                .Append(Clean(block.A)).Append('\t')
                .Append(Clean(block.B)).Append('\t')
                .Append(Clean(block.C)).Append('\n');
        }

        return builder.ToString();
    }

    public static List<GizmoBlock> Deserialize(string data)
    {
        var list = new List<GizmoBlock>();
        foreach (var line in data.Split('\n'))
        {
            if (list.Count >= MaxBlocks)
                break;

            var parts = line.Split('\t');
            if (parts.Length < 5 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var depth) ||
                !Enum.TryParse<GizmoBlockKind>(parts[1], out var kind))
                continue;

            list.Add(new GizmoBlock
            {
                Depth = Math.Clamp(depth, 0, 12),
                Kind = kind,
                A = parts[2],
                B = parts[3],
                C = parts[4],
            });
        }

        return list;
    }

    private static string Clean(string value) => value.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

    public static bool ValidName(string value) => Name.IsMatch(value);

    public static bool ValidOperand(string value, HashSet<string>? functions = null)
    {
        var trimmed = value.Trim();
        if (!Operand.IsMatch(trimmed))
            return false;
        var call = CallName.Match(trimmed);
        return !call.Success || Array.IndexOf(GizmoParser.Functions, call.Groups[1].Value) >= 0 ||
            functions?.Contains(call.Groups[1].Value) == true;
    }

    private static string Id(string value) => ValidName(value) ? value : "x";

    private static string Text(string value) => "\"" + value.Replace("\"", "'").Replace('\n', ' ') + "\"";

    public static string Generate(List<GizmoBlock> blocks)
    {
        var builder = new StringBuilder();
        var functions = blocks.Where(b => b.Kind == GizmoBlockKind.Function).Select(b => b.A).ToHashSet();
        string Op(string value) => ValidOperand(value, functions) ? value.Trim() : "0";
        string Value(string value) => ValidOperand(value, functions) && !value.TrimStart().StartsWith('"') ? value.Trim() : Text(value);

        var open = new Stack<GizmoBlock>();
        var inEvent = false;

        foreach (var block in blocks)
        {
            var top = block.Kind is GizmoBlockKind.Event or GizmoBlockKind.Function;
            var depth = top ? 0 : Math.Max(1, block.Depth);
            if (!top && !inEvent)
                continue;

            while (open.Count > 0 && open.Peek().Depth >= depth)
            {
                if (block.Kind == GizmoBlockKind.Else && open.Peek().Kind == GizmoBlockKind.If && open.Peek().Depth == depth)
                    break;
                open.Pop();
                Line(builder, open.Count, "end");
            }

            var indent = open.Count;
            switch (block.Kind)
            {
                case GizmoBlockKind.Function:
                case GizmoBlockKind.Call:
                {
                    var definition = block.Kind == GizmoBlockKind.Function;
                    var arguments = new List<string>();
                    foreach (var arg in block.B.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        arguments.Add(definition ? Id(arg) : Op(arg));
                    var signature = Id(block.A) + "(" + string.Join(", ", arguments) + ")";
                    Line(builder, indent, definition ? "function " + signature : signature);
                    if (definition)
                    {
                        open.Push(new GizmoBlock { Depth = 0, Kind = GizmoBlockKind.Function });
                        inEvent = true;
                    }
                    break;
                }
                case GizmoBlockKind.Return:
                    Line(builder, indent, "return " + Op(block.A));
                    break;
                case GizmoBlockKind.Hand:
                    var command = Array.IndexOf(HandCommands, block.B) >= 0 ? block.B : "grab";
                    Line(builder, indent, command + " " + Id(block.A) + (command == "take" ? " " + Op(block.C) : ""));
                    break;
                case GizmoBlockKind.Event:
                {
                    var ev = Array.IndexOf(Events, block.A) >= 0 ? block.A : "start";
                    var target = ev is "press" or "point" or "sense" or "hear" or "timer" or "signal" or "type" || Array.IndexOf(GizmoParser.DeviceEvents, ev) >= 0 ? " " + Id(block.B) : "";
                    Line(builder, 0, $"on {ev}{target}");
                    open.Push(new GizmoBlock { Depth = 0, Kind = GizmoBlockKind.Event });
                    inEvent = true;
                    break;
                }
                case GizmoBlockKind.If:
                {
                    var cmp = Array.IndexOf(Comparisons, block.B) >= 0 ? block.B : "==";
                    Line(builder, indent, $"if {Op(block.A)} {cmp} {Op(block.C)} then");
                    open.Push(new GizmoBlock { Depth = depth, Kind = GizmoBlockKind.If });
                    break;
                }
                case GizmoBlockKind.Else:
                    if (open.Count > 0 && open.Peek().Kind == GizmoBlockKind.If && open.Peek().Depth == depth)
                    {
                        Line(builder, open.Count - 1, "else");
                        open.Pop();
                        open.Push(new GizmoBlock { Depth = depth, Kind = GizmoBlockKind.Else });
                    }

                    break;
                case GizmoBlockKind.Set:
                    Line(builder, indent, $"{Id(block.A)} = {Op(block.B)}");
                    break;
                case GizmoBlockKind.Add:
                    Line(builder, indent, $"{Id(block.A)} = {Id(block.A)} + {Op(block.B)}");
                    break;
                case GizmoBlockKind.Out:
                    Line(builder, indent, $"out {Id(block.A)} {Op(block.B)}");
                    break;
                case GizmoBlockKind.Toggle:
                    Line(builder, indent, $"out {Id(block.A)} not in({Id(block.A)})");
                    break;
                case GizmoBlockKind.Say:
                    Line(builder, indent, $"say {Id(block.A)} {Text(block.B)}");
                    break;
                case GizmoBlockKind.Show:
                    Line(builder, indent, $"show {Id(block.A)} {Value(block.B)}");
                    break;
                case GizmoBlockKind.Beep:
                    Line(builder, indent, $"beep {Id(block.A)}");
                    break;
                case GizmoBlockKind.Timer:
                    Line(builder, indent, $"timer {Id(block.A)} {Op(block.B)}");
                    break;
                case GizmoBlockKind.Drive:
                {
                    var mode = Array.IndexOf(DriveModes, block.B) >= 0 ? block.B : "stop";
                    Line(builder, indent, $"drive {Id(block.A)} {mode}");
                    break;
                }
                case GizmoBlockKind.Stop:
                    Line(builder, indent, "stop");
                    break;
                case GizmoBlockKind.Send:
                    Line(builder, indent, $"send {Id(block.A)} {Value(block.B)}");
                    break;
                case GizmoBlockKind.Tune:
                    Line(builder, indent, $"tune {Id(block.A)} {Op(block.B)}");
                    break;
                case GizmoBlockKind.Pulse:
                    Line(builder, indent, $"pulse {Id(block.A)}");
                    break;
                case GizmoBlockKind.Throw:
                    Line(builder, indent, $"throw {Id(block.A)}");
                    break;
                case GizmoBlockKind.Replay:
                    Line(builder, indent, $"play {Id(block.A)}");
                    break;
                case GizmoBlockKind.Play:
                    Line(builder, indent, $"play {Id(block.A)} {Text(Array.IndexOf(GizmoParser.Sounds, block.B) >= 0 ? block.B : "beep")}");
                    break;
                case GizmoBlockKind.Point:
                    Line(builder, indent, $"point {Id(block.A)}");
                    break;
                case GizmoBlockKind.Pull:
                    Line(builder, indent, $"pull {Id(block.A)}");
                    break;
                case GizmoBlockKind.Release:
                    Line(builder, indent, $"release {Id(block.A)}");
                    break;
                case GizmoBlockKind.Door:
                    Line(builder, indent, $"door {(Array.IndexOf(GizmoParser.DoorModes, block.A) >= 0 ? block.A : "toggle")}");
                    break;
                case GizmoBlockKind.Dispense:
                    Line(builder, indent, "dispense");
                    break;
                case GizmoBlockKind.Write:
                    Line(builder, indent, $"write {Id(block.A)} {Text(block.B)} {Op(block.C)}");
                    break;
                case GizmoBlockKind.Fire:
                    Line(builder, indent, "fire");
                    break;
                case GizmoBlockKind.Target:
                    Line(builder, indent, $"target {(Array.IndexOf(GizmoParser.TargetModes, block.A) >= 0 ? block.A : "nearest")}");
                    break;
            }
        }

        while (open.Count > 0)
        {
            open.Pop();
            Line(builder, open.Count, "end");
        }

        return builder.ToString();
    }

    private static void Line(StringBuilder builder, int indent, string text)
    {
        builder.Append(' ', indent * 2).Append(text).Append('\n');
    }
}
