// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public sealed class GizmoGameHud
{
    public readonly GizmoLayout Layout;
    public readonly string Text;
    public readonly string[] Fields;
    public readonly GizmoWidget? Grid;

    public GizmoGameHud(string text, int line)
    {
        if (text.Length > 5000 || !GizmoLayout.TryParse(text, out var layout, out var at, game: true))
            throw new GizmoScriptException(line + 1, Loc.GetString("gizmo-map-error-format"));
        if (layout.Bindings.Count > 20 || layout.Inputs.Count > 24 || layout.Pages.Count > 0 ||
            layout.Inputs.Values.Count(w => w.Kind == "cells") > 1)
            throw new GizmoScriptException(line + at, Loc.GetString("gizmo-map-error-budget"));
        Grid = layout.Inputs.Values.FirstOrDefault(widget => widget.Kind == "cells");
        Text = text;
        Layout = layout;
        Fields = layout.Bindings.Order(StringComparer.Ordinal).ToArray();
    }

    public static GizmoGameHud? Split(ref string source)
    {
        if (!source.Contains(":hud", StringComparison.Ordinal))
            return null;
        var lines = source.Replace("\r", "").Split('\n');
        var at = Array.FindIndex(lines, l => l.Trim() == ":hud");
        if (at < 0)
            return null;
        if (lines.Length > GizmoProject.MaxLines || lines.Any(l => l.Length > 200))
            throw new GizmoScriptException(at + 1, Loc.GetString("gizmo-map-error-size"));
        source = string.Join("\n", lines, 0, at);
        return new GizmoGameHud(string.Join("\n", lines, at + 1, lines.Length - at - 1), at + 1);
    }

    public string[] Values(GizmoInterpreter? vm, int score, Func<string, string?>? special = null)
    {
        var values = new string[Fields.Length];
        for (var i = 0; i < Fields.Length; i++)
        {
            var name = Fields[i];
            var value = name is "score" or "points" ? score.ToString(CultureInfo.InvariantCulture) :
                special?.Invoke(name) ?? vm?.Variables.GetValueOrDefault(name).ToString() ?? "";
            var limit = name == Grid?.Binding ? 256 : 96;
            if (value.Length > limit)
                value = value[..limit];
            values[i] = GizmoLayout.PlainText(value) ? value : "";
        }
        return values;
    }

    public bool Input(GizmoInterpreter? vm, string id, string value, string[] fields)
    {
        if (vm == null || !Layout.Inputs.TryGetValue(id, out var widget) || fields.Length != Fields.Length ||
            !vm.Has(GizmoEventKind.Click, id) || !widget.Accepts(value, key =>
                Array.IndexOf(Fields, key) is var i && i >= 0 ? fields[i] : ""))
            return false;
        vm.Variables["uivalue"] = new GizmoValue(value);
        if (widget.Kind == "cells")
        {
            var i = int.Parse(value, CultureInfo.InvariantCulture);
            vm.Variables["uicell"] = new GizmoValue(i);
            vm.Variables["uix"] = new GizmoValue(i % widget.Columns + 1);
            vm.Variables["uiy"] = new GizmoValue(i / widget.Columns + 1);
        }
        return true;
    }
}
