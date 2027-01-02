// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public static class GizmoProject
{
    public const int MaxStages = 16;

    public static string LevelTitle(string source)
    {
        var rules = false;
        foreach (var raw in source.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith(':'))
                rules = line == ":rules";
            else if (rules && line.StartsWith("title ", StringComparison.Ordinal))
                return line.Length <= 54 ? line[6..].Trim() : "";
        }
        return "";
    }

    public const int MaxLines = 1600;
    public const int MaxSource = GizmoGameCartridgeComponent.MaxSource;
    public const string Separator = "\n:next\n";

    public static bool Fits(string text)
    {
        if (text.Length is 0 or > GizmoGameCartridgeComponent.MaxSource || string.IsNullOrWhiteSpace(text))
            return false;
        var rows = 1;
        var column = 0;
        var stages = 1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                continue;
            if (c == '\n')
            {
                if (++rows > MaxLines)
                    return false;
                column = 0;
            }
            else if (++column > 200 || c < ' ' && c != '\t')
                return false;
        }
        foreach (var row in text.Split('\n'))
        {
            if (row.Trim() == ":next" && ++stages > MaxStages)
                return false;
        }
        return true;
    }

    public static string Check(string source, IPrototypeManager prototypes)
    {
        if (!Fits(source))
            return Loc.GetString("gizmo-work-limit");
        var map = GizmoArcadeLevel.Editable(source) || GizmoArcadeLevel.Identify(source) != GizmoArcadeMap.None;
        var pictures = map ? null : GizmoGamePictures.Collect(prototypes);
        var program = GizmoParser.Parse(source, new Dictionary<string, GizmoPartRole>(),
            new Dictionary<string, bool>(), out var errors, true, pictures);
        if (errors.Count != 0)
            return string.Join("   ", errors.Take(3));
        if (program.Harmful)
            return Loc.GetString("gizmo-terminal-safety");
        return "";
    }

    public static (string Body, string Hud) Separate(string stage)
    {
        var lines = stage.Split('\n');
        var start = Array.FindIndex(lines, l => l.Trim() == ":hud");
        if (start == -1)
            return (stage, "");
        var end = Array.FindIndex(lines, start + 1, l => l.Trim() is ":rules" or ":script");
        if (end == -1)
            end = lines.Length;
        var body = string.Join("\n", lines.Take(start).Concat(lines.Skip(end)));
        return (body, string.Join("\n", lines, start + 1, end - start - 1));
    }

    public static string Combine(string body, string hud) =>
        string.IsNullOrWhiteSpace(hud) ? body : body + (body.EndsWith('\r') ? "\n:hud\r\n" : "\n:hud\n") + hud;
}
