// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow
{
    internal IReadOnlyList<GizmoTerminalPartInfo> Parts = [];

    internal static readonly string[] LessonTabs = ["basic", "panels", "games"];

    internal static List<(string Key, string Title, string Kind, int Mode)> Lessons(int category)
    {
        var entries = new List<(string Key, string Title, string Kind, int Mode)>();
        switch (category)
        {
            case 0:
                foreach (var key in GizmoBlockEditor.Templates)
                    entries.Add((key, Loc.GetString("gizmo-template-" + key), "board", -1));
                entries.Add(("beacon", L("title-beacon"), "ui", -1));
                break;
            case 1:
                foreach (var key in GizmoExamples.Library.Keys)
                    entries.Add((key, L("title-" + key), "ui", -1));
                break;
            default:
                for (var mode = 0; mode < GizmoWorkshop.Templates.Length; mode++)
                {
                    foreach (var key in GizmoWorkshop.Templates[mode])
                    {
                        if (key is not ("blank3" or "blankside" or "topblank"))
                            entries.Add((key, Loc.GetString("gizmo-work-" + key), "game", mode));
                    }
                }
                break;
        }
        return entries;
    }

    internal static string LessonDescription(int category, string key) =>
        L("lesson-" + (category == 1 && key == "flashlight" ? "embedded" : key));

    internal static GizmoHubResult LessonData(int category, string key, IReadOnlyList<GizmoTerminalPartInfo> parts)
    {
        var data = new GizmoHubResult("learn");
        if (category == 2)
            data.Text = GizmoWorkshop.LessonTemplate(key);
        else if (key == "beacon")
            (data.Text, data.Panel) = (GizmoExamples.BeaconProgram, GizmoExamples.BeaconPanel);
        else if (category == 1)
            (data.Text, data.Panel) = GizmoExamples.Library[key];
        else
        {
            var blocks = GizmoBlockEditor.Template(key, parts);
            data.Text = GizmoBlocks.Generate(blocks);
            data.Blocks = GizmoBlocks.Serialize(blocks);
        }
        if (category == 0)
        {
            data.Layout = LessonCircuit(key, parts);
            if (key == "beacon")
                data.Text = data.Text.Replace("button1", data.Layout.Parts[2].Name).Replace("siren1", data.Layout.Parts[3].Name);
        }
        return data;
    }

    internal void Learn(int category = -1, string lesson = "")
    {
        if (_pending != null)
            return;
        Navigation("learn");
        if (category < 0)
            category = _mode is "pixel" or "" or "map" ? 2 : 0;
        var tabs = LessonTabs;
        for (var i = 0; i < tabs.Length; i++)
        {
            var index = i;
            Tab(_filters, L(tabs[i]), () => Learn(index), index == category);
        }
        var entries = Lessons(category);
        var selected = entries.FindIndex(e => e.Key == lesson);
        if (selected < 0)
            selected = 0;
        var menu = Column();
        menu.SetWidth = 315;
        _main.AddChild(menu);
        var choices = Column();
        choices.HorizontalExpand = true;
        var scroll = Scroll(menu, choices);
        var last = -2;
        for (var i = 0; i < entries.Count; i++)
        {
            var (key, title, kind, mode) = entries[i];
            if (mode >= 0 && last != mode)
                choices.AddChild(Line(Loc.GetString("gizmo-work-demo" + mode), Soft));
            last = mode;
            var button = new ContainerButton { HorizontalExpand = true };
            button.StyleBoxOverride = new Robust.Client.Graphics.StyleBoxFlat(i == selected ? Color.FromHex("#382a17") : Tile);
            var row = Row(button, 10);
            row.Margin = new Thickness(12, 10, 12, 10);
            row.AddChild(new Glyph(kind));
            row.AddChild(Line(title, i == selected ? Orange : Paper, true, _bold));
            button.OnPressed += _ => Learn(category, key);
            choices.AddChild(button);
        }
        if (selected > 7)
            scroll.SetScrollValue(new System.Numerics.Vector2(0, (selected - 6) * 48));
        Surface(_main, _detail, Tile, 16, true);
        _confirm = "";
        var entry = entries[selected];
        var head = Row(_detail);
        head.AddChild(Line(entry.Title, Paper, true, _heading));
        head.AddChild(Line((selected + 1) + " / " + entries.Count, Orange, false, _mono));
        var data = LessonData(category, entry.Key, Parts);
        var item = new GizmoHubFile(entry.Kind == "game" ? "game" : "board", entry.Key, 1, data.Text.Length);
        data.Item = item;
        Paragraph(_detail, LessonDescription(category, entry.Key), Paper);
        Preview(data, item);
        var actions = Row(_detail);
        var bench = _mode == "scheme";
        var pixel = _mode is "pixel" or "" or "map";
        if (bench ? data.Layout != null : pixel == (entry.Kind == "game") && _mode != "map")
        {
            Add(actions, L(bench ? "usepcb" : pixel ? "try-game" : data.Blocks != "" ? "try-blocks" : "try-code"), () =>
            {
                if (!Confirm("lesson", "replace"))
                    return;
                if (_load(data))
                    Close();
                else
                    _status.Text = L("incompatible");
            }, true);
        }
        else
            actions.AddChild(Line(L(entry.Kind == "game" ? "in-pixel" : "terminal"), Soft));
        actions.AddChild(new Control { HorizontalExpand = true });
        if (selected > 0)
            Add(actions, L("prev-lesson"), () => Learn(category, entries[selected - 1].Key));
        if (selected + 1 < entries.Count)
            Add(actions, L("next-lesson"), () => Learn(category, entries[selected + 1].Key));
        _status.Text = L("try-hint");
    }
}
