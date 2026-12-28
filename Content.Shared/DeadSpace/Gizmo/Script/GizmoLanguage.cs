// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using System.Text;
using Content.Shared.DeadSpace.Gizmo.Components;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Shared.DeadSpace.Gizmo.Script;

public static class GizmoLibrary
{
    public static bool Resolve(string source, Func<string, string> read, out string text, out string error)
    {
        text = "";
        error = "";
        var chain = new HashSet<string>();
        var loaded = new HashSet<string>();
        var buffer = new StringBuilder();
        var failed = "";
        bool Expand(string code)
        {
            if (code.Length > GizmoGameCartridgeComponent.MaxSource)
                return false;
            foreach (var raw in code.Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("import ", StringComparison.Ordinal))
                {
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
                    if (string.IsNullOrEmpty(file) || !Expand(file))
                        return false;
                    chain.Remove(name);
                    loaded.Add(name);
                    continue;
                }
                if (buffer.Length > 0)
                    buffer.Append('\n');
                buffer.Append(raw);
                if (buffer.Length > GizmoGameCartridgeComponent.MaxSource)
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
