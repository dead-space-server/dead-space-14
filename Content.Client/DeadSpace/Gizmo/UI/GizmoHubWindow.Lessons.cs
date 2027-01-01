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

    internal static GizmoBoardLayout Flashlight()
    {
        var board = new GizmoBoardLayout();
        board.Parts.Add(new("Battery", "bat1", 2, 1));
        board.Parts.Add(new("Processor", "cpu1", 2, 3));
        board.Parts.Add(new("Light", "light1", 8, 4));
        board.Parts.Add(new("Button", "button1", 8, 7));
        void Track(int x, int y, int endX, int endY)
        {
            while (x != endX || y != endY)
            {
                var nextX = x + Math.Sign(endX - x);
                var nextY = y + Math.Sign(endY - y);
                board.Traces.Add(new GizmoTrace(0, x, y, nextX, nextY));
                (x, y) = (nextX, nextY);
            }
        }
        Track(2, 3, 2, 0);
        Track(2, 0, 11, 0);
        Track(11, 0, 11, 6);
        Track(11, 6, 8, 6);
        Track(8, 6, 8, 7);
        Track(9, 6, 9, 4);
        Track(3, 1, 10, 1);
        Track(10, 1, 10, 4);
        Track(4, 1, 4, 3);
        Track(4, 4, 8, 4);
        Track(4, 5, 5, 5);
        Track(5, 5, 5, 9);
        Track(5, 9, 9, 9);
        Track(9, 9, 9, 8);
        return board;
    }

    private void Learn(int category = -1, string lesson = "")
    {
        if (_pending != null)
            return;
        Navigation("learn");
        if (category < 0)
            category = _mode is "pixel" or "" or "map" ? 2 : 0;
        var tabs = new[] { "basic", "panels", "games" };
        for (var i = 0; i < tabs.Length; i++)
        {
            var index = i;
            Tab(_filters, L(tabs[i]), () => Learn(index), index == category);
        }
        var entries = new List<(string Key, string Title, string Kind, int Mode)>();
        switch (category)
        {
            case 0:
                foreach (var key in GizmoBlockEditor.Templates)
                    entries.Add((key, Loc.GetString("gizmo-template-" + key), key == "flashlight" ? "board" : "code", -1));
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
        var data = new GizmoHubResult("learn");
        if (entry.Kind == "game")
            data.Text = GizmoWorkshop.LessonTemplate(entry.Key);
        else if (entry.Key == "beacon")
            (data.Text, data.Panel) = (GizmoExamples.BeaconProgram, GizmoExamples.BeaconPanel);
        else if (category == 1)
            (data.Text, data.Panel) = GizmoExamples.Library[entry.Key];
        else
        {
            var blocks = GizmoBlockEditor.Template(entry.Key, Parts);
            data.Text = GizmoBlocks.Generate(blocks);
            data.Blocks = GizmoBlocks.Serialize(blocks);
            if (entry.Key == "flashlight")
                data.Layout = Flashlight();
        }
        var item = new GizmoHubFile(entry.Kind == "game" ? "game" : "board", entry.Key, 1, data.Text.Length);
        data.Item = item;
        Paragraph(_detail, L("lesson-" + entry.Key), Paper);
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
