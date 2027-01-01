// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using System.Text;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Shared.DeadSpace.Gizmo.Script;

public static class GizmoLibrary
{
    public static bool HasImports(string source)
    {
        if (!source.Contains("import", StringComparison.Ordinal) && !source.Contains("include", StringComparison.Ordinal) &&
            !source.Contains(":lib", StringComparison.Ordinal) && !source.Contains(":endlib", StringComparison.Ordinal))
            return false;
        return Directives(source).Any(line => Import(line) || line.StartsWith(":lib ", StringComparison.Ordinal) ||
            line == ":endlib");
    }

    private static bool Import(string line) =>
        line.StartsWith("include ", StringComparison.Ordinal) || line.StartsWith("import ", StringComparison.Ordinal);

    private static string[] Directives(string source)
    {
        var chars = source.ToCharArray();
        var block = false;
        var quoted = false;
        var comment = false;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c == '\n')
            {
                quoted = comment = false;
                continue;
            }
            if (block)
            {
                chars[i] = ' ';
                if (c == '*' && i + 1 < chars.Length && chars[i + 1] == '/')
                {
                    chars[++i] = ' ';
                    block = false;
                }
                continue;
            }
            if (!comment && c == '"')
                quoted = !quoted;
            if (quoted)
                continue;
            if (comment || c == '#')
            {
                comment = true;
                chars[i] = ' ';
            }
            else if (c == '/' && i + 1 < chars.Length && chars[i + 1] == '*')
            {
                block = true;
                chars[i] = chars[i + 1] = ' ';
                i++;
            }
            else if (c == '\t')
                chars[i] = ' ';
        }
        return new string(chars).Split('\n', StringSplitOptions.TrimEntries);
    }

    public static bool Nugget(string name, string text)
    {
        if (!GizmoOs.ValidName(name) || name.Length > 16 || text.Length is 0 or > GizmoTerminalComponent.BoardLimit)
            return false;
        var lines = text.Split('\n', StringSplitOptions.TrimEntries);
        return lines.Length <= 500 && lines.Any(l => l.StartsWith("function ", StringComparison.Ordinal)) &&
            !lines.Any(l => l.Length > 200 || l.StartsWith(':') || l.StartsWith("on ", StringComparison.Ordinal));
    }

    public static string Pack(string source, IReadOnlyList<GizmoNugget> pulled, bool game)
    {
        if (pulled.Count == 0 || !source.Contains("include", StringComparison.Ordinal))
            return source;
        var limit = game ? GizmoProject.MaxSource : GizmoTerminalComponent.BoardLimit;
        if (source.Length > limit)
            return source;
        var stages = game ? source.Split(GizmoProject.Separator, StringSplitOptions.None) : [source];
        if (stages.Length > GizmoProject.MaxStages)
            return source;
        var size = source.Length;
        for (var stage = 0; stage < stages.Length; stage++)
        {
            var (body, hud) = game ? GizmoProject.Separate(stages[stage]) : (stages[stage], "");
            if (!body.Contains("include", StringComparison.Ordinal))
                continue;
            var defined = new HashSet<string>();
            var imported = new HashSet<string>();
            var files = new List<string>();
            var pending = new Queue<string>();
            pending.Enqueue(body);
            while (pending.TryDequeue(out var code))
            {
                var lines = Directives(code);
                foreach (var line in lines)
                {
                    if (line.StartsWith(":lib ", StringComparison.Ordinal))
                        defined.Add(line[5..].Trim());
                }
                foreach (var line in lines)
                {
                    if (!line.StartsWith("include ", StringComparison.Ordinal))
                        continue;
                    var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length is not (2 or 3))
                        continue;
                    var key = words.Length == 2 ? words[1] : words[1] + "_" + words[2];
                    if (defined.Contains(key) || !imported.Add(key) || !GizmoOs.ValidName(key))
                        continue;
                    var package = pulled.FirstOrDefault(p => p.Name == words[1] &&
                        (words.Length == 2 || "v" + p.Revision == words[2]));
                    if (package == null)
                        continue;
                    var block = $"\n:lib {key}\n{package.Text.Trim()}\n:endlib";
                    size += block.Length;
                    if (size > limit || files.Count >= 12)
                        return source;
                    files.Add(block);
                    pending.Enqueue(package.Text);
                }
            }
            if (files.Count > 0)
                stages[stage] = GizmoProject.Combine(body + string.Concat(files), hud);
        }
        var result = string.Join(GizmoProject.Separator, stages);
        return (game ? GizmoProject.Fits(result) : result.Length <= limit && result.Count(c => c == '\n') < 500)
            ? result : source;
    }

    public static bool Resolve(string source, Func<string, string> read, out string text, out string error)
    {
        try
        {
            return Bundle(source, read, GizmoTerminalComponent.BoardLimit, out text, out error, new SourceLines());
        }
        catch (GizmoScriptException e)
        {
            text = "";
            error = e.Message;
            return false;
        }
    }

    private sealed class SourceLines
    {
        public readonly Dictionary<string, int> Offsets = new();
        public readonly List<int> Lines = new();
        public int ImportLine = 1;

        public int Original(int line) => line >= 1 && line <= Lines.Count ? Lines[line - 1] : line;
    }

    private static bool Bundle(string source, Func<string, string> read, int limit, out string text,
        out string missing, SourceLines map)
    {
        var lines = source.Split('\n');
        var directives = Directives(source);
        var files = new Dictionary<string, string>();
        var main = new string[lines.Length];
        var at = 0;
        var name = "";
        for (var i = 0; i < lines.Length; i++)
        {
            var line = directives[i];
            if (line.StartsWith(":lib ", StringComparison.Ordinal))
            {
                if (name != "" || files.Count >= 12 || !GizmoOs.ValidName(name = line[5..].Trim()) || files.ContainsKey(name))
                    throw new GizmoScriptException(i + 1, Loc.GetString("gizmo-work-badlib"));
                at = i + 1;
                map.Offsets.Add(name, at);
            }
            else if (line == ":endlib")
            {
                if (name == "" || i <= at)
                    throw new GizmoScriptException(i + 1, Loc.GetString("gizmo-work-badlib"));
                files.Add(name, string.Join("\n", lines, at, i - at));
                name = "";
            }
            else if (name == "")
                main[i] = lines[i];
        }
        if (name != "")
            throw new GizmoScriptException(at, Loc.GetString("gizmo-work-badlib"));
        return Resolve(string.Join("\n", main), id => files.TryGetValue(id, out var file) ? file : read(id),
            limit, out text, out missing, map);
    }

    internal static List<GizmoToken> LexGame(string source, bool game = true, IReadOnlyDictionary<string, string>? libraries = null)
    {
        if (!HasImports(source))
            return GizmoLexer.Lex(source);
        var map = new SourceLines();
        var limit = game ? GizmoGameCartridgeComponent.MaxSource : GizmoTerminalComponent.BoardLimit;
        if (!Bundle(source, id => libraries?.GetValueOrDefault(id) ?? "", limit, out var linked, out var missing, map))
            throw new GizmoScriptException(map.ImportLine, Loc.GetString("gizmo-work-badlib") + " " + missing[..Math.Min(missing.Length, 24)]);
        try
        {
            var tokens = GizmoLexer.Lex(linked);
            for (var i = 0; i < tokens.Count; i++)
                tokens[i] = tokens[i] with { Line = map.Original(tokens[i].Line) };
            return tokens;
        }
        catch (GizmoScriptException e)
        {
            throw new GizmoScriptException(map.Original(e.Line), e.Message);
        }
    }

    private static bool Resolve(string source, Func<string, string> read, int limit, out string text, out string error,
        SourceLines? map = null)
    {
        text = "";
        error = "";
        var chain = new HashSet<string>();
        var loaded = new HashSet<string>();
        var buffer = new StringBuilder();
        var failed = "";
        bool Expand(string code, int origin = 0)
        {
            if (code.Length > limit)
                return false;
            var directives = Directives(code);
            var row = 0;
            foreach (var raw in code.Split('\n'))
            {
                origin++;
                var line = directives[row++];
                if (Import(line))
                {
                    if (map != null)
                        map.ImportLine = origin;
                    failed = "";
                    var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length is < 2 or > 3 || words.Length == 3 &&
                        (words[2].Length < 2 || words[2][0] != 'v' || !words[2].Skip(1).All(char.IsAsciiDigit)))
                        return false;
                    var name = words.Length == 3 ? words[1] + "_" + words[2] : words[1];
                    failed = name;
                    if (!GizmoOs.ValidName(name) || chain.Contains(name))
                        return false;
                    if (loaded.Contains(name))
                        continue;
                    if (chain.Count >= 5 || loaded.Count + chain.Count >= 12)
                        return false;
                    chain.Add(name);
                    var file = read(name);
                    if (string.IsNullOrEmpty(file) || !Expand(file, map?.Offsets.GetValueOrDefault(name) ?? 0))
                        return false;
                    chain.Remove(name);
                    loaded.Add(name);
                    continue;
                }
                if (buffer.Length > 0 || map?.Lines.Count > 0)
                    buffer.Append('\n');
                map?.Lines.Add(origin);
                buffer.Append(raw);
                if (buffer.Length > limit)
                    return false;
            }
            return true;
        }

        if (!Expand(source))
        {
            error = failed;
            return false;
        }
        text = buffer.ToString();
        return true;
    }
}

public static partial class GizmoParser
{
    private sealed partial class State
    {
        private string StateName()
        {
            var id = Label();
            if (!IsSymbol("."))
                return id;
            Next();
            return id + "." + Identifier();
        }

        private bool DeclareType()
        {
            if (!IsWord("struct") && !IsWord("enum"))
                return false;
            var at = Next();
            var name = Identifier();
            var fields = new List<string>();
            while (!IsWord("end"))
            {
                if (fields.Count >= 16)
                    throw Error(at, "gizmo-script-limit");
                var key = Identifier();
                if (fields.Contains(key))
                    throw Error(at, "gizmo-script-flow");
                if (at.Value == "enum" && !_program.Defaults.TryAdd(name + "." + key, new V(fields.Count)))
                    throw Error(at, "gizmo-script-flow");
                fields.Add(key);
                if (IsSymbol(","))
                    Next();
            }
            Next();
            if (fields.Count == 0 || _program.Defaults.Count > 64 || _program.Records.Count >= 16 ||
                _program.Functions.ContainsKey(name) || Extra.Contains(name) || Functions.Contains(name) ||
                at.Value == "struct" && !_program.Records.TryAdd(name, fields))
                throw Error(at, "gizmo-script-flow");
            return true;
        }
    }
}

public sealed partial class GizmoInterpreter
{
    private sealed class RecordFields : Dictionary<string, V>;
    private readonly Dictionary<string, string> _systems;
    public readonly Dictionary<int, int> Heat = new();
    public int Priority(GizmoEventKind kind, string target)
    {
        if (!_handlers.TryGetValue((kind, target), out var list))
            return 0;
        var level = 0;
        foreach (var handler in list)
            level = Math.Max(level, handler.Priority);
        return level;
    }

    private bool Recover(Stack<Frame> stack, string message)
    {
        while (stack.TryPop(out var frame))
        {
            if (frame.Recovery == null)
                continue;
            Variables["error"] = new V(Clip(message));
            stack.Push(new Frame(frame.Recovery));
            return true;
        }
        return false;
    }

    private V TransformSet(Dictionary<string, V> source, GizmoCall call, string name, GizmoFunction fn)
    {
        var invoke = new GizmoCall { Name = name, Line = call.Line };
        var snapshot = source.ToArray();
        var output = new Dictionary<string, V>();
        if (call.Name == "filter")
        {
            foreach (var (key, value) in snapshot)
            {
                Spend(call.Line);
                if (Invoke(invoke, fn, [value]).Truthy)
                    output.Add(key, value);
            }
        }
        else
        {
            var scored = new List<(string Key, V Item, V Score)>();
            foreach (var (key, value) in snapshot)
            {
                Spend(call.Line);
                scored.Add((key, value, Invoke(invoke, fn, [value])));
            }
            foreach (var row in scored.OrderBy(x => x.Score.AsNumber()).ThenBy(x => x.Score.Text, StringComparer.Ordinal))
                output.Add(row.Key, row.Item);
        }
        return new V(output);
    }

    private static V Geometry(string name, V[] args)
    {
        static Vector2 Point(V p) => p.List is { Length: 2 } v
            ? new Vector2((float) v.Cells[0].AsNumber(), (float) v.Cells[1].AsNumber()) : Vector2.Zero;
        static V Pair(Vector2 v)
        {
            var pair = new GizmoArray(2, 0, 1);
            pair.Cells[0] = Limit(new V(v.X));
            pair.Cells[1] = Limit(new V(v.Y));
            return new V(pair);
        }
        var a = Point(args.ElementAtOrDefault(0));
        var b = Point(args.ElementAtOrDefault(1));
        var c = Point(args.ElementAtOrDefault(2));
        if (name == "vector")
            return Pair(new Vector2((float) args.ElementAtOrDefault(0).AsNumber(), (float) args.ElementAtOrDefault(1).AsNumber()));
        if (name == "distance")
            return new V(Vector2.Distance(a, b));
        if (name == "length")
            return new V(a.Length());
        if (name == "inside")
            return Bool(Vector2.Clamp(a, Vector2.Min(b, c), Vector2.Max(b, c)) == a);
        if (name == "rotate")
            return Pair(Vector2.Transform(a - c, Matrix3x2.CreateRotation((float) args.ElementAtOrDefault(1).AsNumber() * MathF.PI / 180)) + c);
        if (name == "project")
        {
            var d = c - b;
            return Pair(d.LengthSquared() < 0.000001f ? b : b + d * Math.Clamp(Vector2.Dot(a - b, d) / d.LengthSquared(), 0, 1));
        }
        var vector = name == "direction" ? b - a : a;
        return Pair(vector == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(vector));
    }
}
