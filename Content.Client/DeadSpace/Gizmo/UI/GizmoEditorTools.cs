// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Text;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Client.DeadSpace.Gizmo.UI;

public static class GizmoEditorTools
{
    private static bool Fixed(string s) => GizmoParser.IsKeyword(s) || GizmoParser.Functions.Contains(s) ||
        GizmoParser.Extra.Contains(s) || s is "state" or "switch" or "case" or "config" or "emit" or "const" or "await" or "after" or "continue";

    public static string? Rename(string source, string old, string name, string[] parts)
    {
        if (old.Length == 0 || name.Length is 0 or > 32 || char.IsDigit(name[0]) ||
            !name.All(c => char.IsLetterOrDigit(c) || c == '_') || Fixed(name) || Fixed(old) ||
            parts.Contains(old) || parts.Contains(name))
            return null;

        var result = new StringBuilder();
        var last = 0;
        var collision = false;
        GizmoLexer.Lex(source, (start, end, word) =>
        {
            if (start > 0 && source[start - 1] == '.')
                return;
            collision |= word == name;
            if (word != old)
                return;
            result.Append(source, last, start - last).Append(name);
            last = end;
        });
        if (last == 0 || collision)
            return null;
        return result.Append(source, last, source.Length - last).ToString();
    }

    public static string[] Unused(string source)
    {
        var tokens = GizmoLexer.Lex(source);
        var writes = new Dictionary<string, int>();
        var reads = new HashSet<string>();
        for (var i = 0; i + 1 < tokens.Count; i++)
        {
            if (tokens[i] is not { Kind: GizmoTokenKind.Ident } token)
                continue;
            if (tokens[i + 1] is { Kind: GizmoTokenKind.Symbol, Value: "=" })
                writes.TryAdd(token.Value, token.Line);
            else
                reads.Add(token.Value);
        }
        return writes.Where(p => !reads.Contains(p.Key)).Select(p => $"{p.Value}    {p.Key}").ToArray();
    }

    public static (string Text, List<(int Start, int End)> Blocks) Format(string source)
    {
        var lines = source.Split('\n');
        var tokens = GizmoLexer.Lex(source)
            .Where(t => t.Kind == GizmoTokenKind.Ident)
            .GroupBy(t => t.Line)
            .ToDictionary(g => g.Key, g => g.ToArray());
        var blocks = new List<(int, int)>();
        var stack = new Stack<(int Start, string Name)>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (!tokens.TryGetValue(i + 1, out var words))
                continue;
            var head = words.FirstOrDefault().Value;
            var back = head is "elif" or "else" or "end" or "case";
            var indent = Math.Clamp(stack.Count - (back ? 1 : 0), 0, 24);
            if (head != null)
                lines[i] = new string(' ', 2 * indent) + lines[i].Trim();
            foreach (var token in words)
            {
                if (token.Value is "on" or "function" or "if" or "repeat" or "while" or "switch" or "state" or "after")
                    stack.Push((i, token.Value));
                else if (token.Value == "end" && stack.TryPop(out var start) && i > start.Start &&
                    start.Name is "function" or "on" or "state")
                    blocks.Add((start.Start, i));
            }
        }
        return (string.Join('\n', lines), blocks);
    }
}
