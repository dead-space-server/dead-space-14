// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow
{
    private sealed class Glyph : Control
    {
        private readonly string _kind;

        public Glyph(string kind, int size = 22)
        {
            _kind = kind;
            MinSize = SetSize = new Vector2(size, size);
            MouseFilter = MouseFilterMode.Ignore;
        }

        private static readonly string[] Nugget =
        [
            ".........44444......",
            "......4447777744....",
            "....4477766766674...",
            "...476666655666654..",
            "..47665566666656543.",
            ".476665666556666653.",
            ".466666656665656653.",
            "47565666656566666543",
            "46566565566665655543",
            "46665566665655555432",
            "45655556555555454432",
            ".345555555445444432.",
            "..3344544444344332..",
            "....3333333333322...",
            ".......22222222.....",
        ];

        private static readonly string[] Heart =
        [
            ".88...88.",
            "8888.8888",
            "888888888",
            "888888888",
            ".8888888.",
            "..88888..",
            "...888...",
            "....8....",
        ];

        private static readonly Color[] Palette = new[] { "#000000", "#532414", "#743113", "#aa4815", "#d56a16", "#ee9223",
            "#ffb638", "#ffdf80", "#ff855e" }.Select(c => Color.FromHex(c)).ToArray();

        private void DrawPixels(DrawingHandleScreen handle, string[] rows)
        {
            var step = Math.Max(1, PixelSize.X / rows[0].Length);
            var left = (PixelSize.X - rows[0].Length * step) / 2;
            var top = (PixelSize.Y - rows.Length * step) / 2;
            for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
            {
                var cell = rows[y][x];
                if (cell == '.')
                    continue;
                var start = x;
                while (x + 1 < rows[y].Length && rows[y][x + 1] == cell)
                    x++;
                handle.DrawRect(new UIBox2(left + start * step, top + y * step,
                    left + (x + 1) * step, top + (y + 1) * step), Palette[cell - '0']);
            }
        }

        protected override void Draw(DrawingHandleScreen h)
        {
            if (_kind is "lib" or "heart")
            {
                DrawPixels(h, _kind == "lib" ? Nugget : Heart);
                return;
            }
            var (color, rows) = _kind switch
            {
                "board" => ("#63dbac", "002020200/011111110/210000012/010222010/210222012/010222010/210000012/011111110/002020200"),
                "scheme" => ("#80cfff", "110000011/120011121/010010000/011110011/000000021/011111110/010000000/121111121/110000011"),
                "game" => ("#bd9afe", "000000000/011111110/110200011/102220201/100202001/110000011/011111110/000000000/000000000"),
                "code" => ("#ffae53", "000000000/000002000/001002100/010020010/100020001/010020010/001200100/000200000/000000000"),
                "ui" => ("#fa8dac", "000000000/111111111/100000001/102220201/100000001/102022201/100000001/111111111/000000000"),
                "map" => ("#e9df7b", "000000011/001100111/110111001/100101001/100101001/100101001/100111011/111001100/110000000"),
                _ => ("#ff9900", "111101111/111101111/111101111/111101111/000000000/111101111/111101111/111101111/111101111"),
            };
            var ink = Color.FromHex(color);
            var step = Math.Max(1, PixelSize.X / 10);
            var pad = (PixelSize.X - step * 9) / 2;
            for (var y = 0; y < 9; y++)
            for (var x = 0; x < 9; x++)
            {
                var cell = rows[y * 10 + x];
                if (cell == '0')
                    continue;
                var at = new Vector2(pad + step * x, pad + step * y);
                h.DrawRect(new UIBox2(at, at + new Vector2(step)), cell == '2' ? Paper : ink);
            }
        }
    }

    internal static Dictionary<string, string> SampleValues(GizmoLayout panel)
    {
        var values = new Dictionary<string, string>();
        void Populate(GizmoWidget widget)
        {
            if (widget.Binding != "")
            {
                values[widget.Binding] = widget.Kind switch
                {
                    "when" => widget.Match,
                    "lamp" or "switch" => "1",
                    "tabs" or "select" => widget.Choices.FirstOrDefault() ?? "",
                    "progress" or "slider" or "meter" or "readout" or "number" =>
                        ((int) (widget.Min * 0.3 + widget.Max * 0.7)).ToString(),
                    "list" => L("list"),
                    "chart" => "1,4,8,7,5,6,9,13,16",
                    _ => widget.Caption.Length > 0 ? widget.Caption : L("sample-value"),
                };
            }
            foreach (var child in widget.Children)
                Populate(child);
        }
        Populate(panel.Root);
        return values;
    }

    private void Preview(GizmoHubResult result, GizmoHubFile item)
    {
        var tabs = Row(_detail);
        var pane = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(Ink), HorizontalExpand = true, VerticalExpand = true, RectClipContent = true,
        };
        _detail.AddChild(pane);
        var views = new List<(string Title, Func<Control> Build)>();
        var caption = "";
        if (result.Layout is { } layout)
        {
            views.Add((L("scheme"), () => Circuit(layout)));
            caption = L("parts") + " " + layout.Parts.Count + "    /    " + L("wires") + " " + layout.Traces.Count;
        }
        var ui = item.Kind == "ui" ? result.Text : result.Panel;
        if (item.Kind is "game" or "map")
        {
            var stage = result.Text.Split(GizmoProject.Separator, 2, StringSplitOptions.None)[0];
            ui = GizmoProject.Separate(stage).Hud;
            if (GizmoMapDraft.TryRead(stage, out var map))
            {
                views.Add((L("map"), () => new GizmoMapCanvas
                {
                    Map = map, MouseFilter = MouseFilterMode.Ignore, VerticalExpand = true, HorizontalExpand = true,
                }));
                caption = map.Width + " × " + map.Height;
            }
        }
        if (ui.Length != 0 && GizmoLayout.TryParse(ui, out var panel, out _, true, item.Kind is "game" or "map"))
        {
            views.Add(("GizmoUI", () =>
            {
                var body = Column(4);
                body.VerticalExpand = true;
                var bar = Row(body);
                var widgets = new GizmoWidgetPane { Margin = new Thickness(6) };
                var sample = true;
                var page = panel.FirstPage;
                var values = SampleValues(panel);
                void DrawPage() => widgets.Display(new GizmoPanelView(ui, page, sample ? values : new(), false, 0), panel);
                if (values.Count != 0)
                {
                    var toggle = new CheckBox { Text = L("samples"), Pressed = true };
                    toggle.OnToggled += e =>
                    {
                        sample = e.Pressed;
                        DrawPage();
                    };
                    bar.AddChild(toggle);
                }
                if (panel.Pages.Count > 1)
                {
                    var pages = panel.Pages.ToArray();
                    var menu = new OptionButton { HorizontalExpand = true };
                    for (var i = 0; i < pages.Length; i++)
                        menu.AddItem(pages[i], i);
                    menu.SelectId(Math.Max(0, Array.IndexOf(pages, page)));
                    menu.OnItemSelected += e =>
                    {
                        menu.SelectId(e.Id);
                        page = pages[e.Id];
                        DrawPage();
                    };
                    bar.AddChild(menu);
                }
                DrawPage();
                body.AddChild(widgets);
                return body;
            }));
        }
        if (result.Text.Length != 0)
            views.Add((L("code"), () => SourceView(result.Text)));
        if (ui.Length > 0 && item.Kind == "board")
            views.Add(("XML", () => SourceView(ui)));
        if (caption.Length == 0)
            caption = item.Kind == "lib" ? "include " + item.Name : item.Size + " " + L("chars");
        void Show(int index)
        {
            tabs.RemoveAllChildren();
            pane.RemoveAllChildren();
            for (var i = 0; i < views.Count; i++)
            {
                var selected = i;
                Tab(tabs, views[i].Title, () => Show(selected), i == index);
            }
            tabs.AddChild(new Control { HorizontalExpand = true });
            tabs.AddChild(Line(caption, item.Kind == "lib" ? Orange : Soft, false, _mono));
            if (views.Count > 0)
                pane.AddChild(views[index].Build());
        }
        Show(0);
    }

    internal static PcbBoardControl Circuit(GizmoBoardLayout layout)
    {
        var proto = IoCManager.Resolve<IPrototypeManager>();
        var width = 12;
        var height = 8;
        void Fit(int x, int y)
        {
            width = Math.Max(width, x + 1);
            height = Math.Max(height, y + 1);
        }
        foreach (var part in layout.Parts)
        {
            var size = part.Size(proto.Index<GizmoPartPrototype>(part.Part));
            Fit(part.X + size.X, part.Y + size.Y);
        }
        foreach (var trace in layout.Traces)
        {
            Fit(trace.AX, trace.AY);
            Fit(trace.BX, trace.BY);
        }
        foreach (var via in layout.Vias)
            Fit(via.X, via.Y);
        var board = new PcbBoardControl
        {
            Editable = false, MinSize = new Vector2(200, 125), MouseFilter = MouseFilterMode.Ignore,
        };
        board.SetLayout(layout, Math.Min(32, width), Math.Min(24, height), 560, 32);
        return board;
    }

    private Control SourceView(string text)
    {
        var panel = new ScrollContainer { Margin = new Thickness(11), VerticalExpand = true, HorizontalExpand = true };
        var body = Column(1);
        panel.AddChild(body);
        var rows = text.Replace("\r", "").Split('\n');
        var at = 0;
        var pages = new BoxContainer();
        void Page(int offset)
        {
            at = offset;
            body.RemoveAllChildren();
            pages.RemoveAllChildren();
            if (rows.Length > 70)
            {
                if (at > 0)
                    Add(pages, "<", () => Page(at - 70));
                pages.AddChild(Line((at + 1) + " .. " + Math.Min(rows.Length, at + 70) + " / " + rows.Length, Soft));
                if (at + 70 < rows.Length)
                    Add(pages, ">", () => Page(at + 70));
                body.AddChild(pages);
            }
            for (var i = at; i < rows.Length && i < at + 70; i++)
            {
                var line = rows[i];
                var keyword = line.TrimStart().Split(' ', 2)[0];
                var color = keyword switch
                {
                    "on" or "function" or "end" => Green,
                    "if" or "else" or "return" => Color.FromHex("#c6a9ff"),
                    "import" or "include" or ":lib" or ":endlib" => Orange,
                    _ => Paper,
                };
                var row = Row(body, 12);
                row.AddChild(Line((i + 1).ToString().PadLeft(3), Soft, false, _mono));
                row.AddChild(Line(line.Length <= 240 ? line : line[..240] + "...", color, false, _mono));
            }
        }
        Page(0);
        return panel;
    }
}
