// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.DeadSpace.Gizmo.UI.GizmoWikiCatalog;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiWindow
{
    private void Home()
    {
        var hero = new BoxContainer { SeparationOverride = 0 };
        Surface(_body, hero, Color.FromHex("#103436"), Color.FromHex("#265755"));
        var intro = Column(4);
        intro.Margin = new Thickness(22, 16, 0, 17);
        hero.AddChild(intro);
        intro.AddChild(Line(L("starter"), Accent, _tag));
        intro.AddChild(Line(L("build"), Light, _title));
        Paragraph(intro, L("intro"), Color.FromHex("#c8e3e1"));
        var actions = Row(intro, 10);
        actions.Margin = new Thickness(0, 9, 0, 0);
        ActionKey(actions, "next", L("start"), () => Navigate("first"), primary: true);
        ActionKey(actions, "hardware", L("circuit"), () => Navigate("lesson-0-flashlight"), flat: true);
        hero.AddChild(new Illustration("hero", 168, Accent)
        {
            SetWidth = float.NaN, HorizontalExpand = true, SizeFlagsStretchRatio = 0.83f,
        });

        var picks = Column(10);
        _body.AddChild(picks);
        picks.AddChild(Line(L("choose"), Light, _heading));
        var cards = Row(picks, 12);
        foreach (var id in new[] { "controller", "panel", "game" })
        {
            var accent = id == "game" ? Gold : id == "controller" ? Sky : Violet;
            var fill = id == "game" ? "#30272a" : id == "controller" ? "#172c43" : "#28253f";
            var card = Key(cards, () => Navigate(id), Color.FromHex(fill), true);
            card.ToolTip = L(id);
            var col = Column(6);
            col.Margin = new Thickness(15, 12, 14, 14);
            card.AddChild(col);
            var art = Row(col, 0);
            art.AddChild(new Illustration(id, 64, accent));
            art.AddChild(new Control { HorizontalExpand = true });
            art.AddChild(new Symbol("next", accent) { VerticalAlignment = VAlignment.Top, Margin = new Thickness(0, 4) });
            col.AddChild(Line(L("pick-" + id), Light, _bold));
            col.AddChild(Line(L("note-" + id), accent, _small, true));
        }

        var bottom = Row(_body, 24);
        var popular = Column(3);
        bottom.AddChild(popular);
        popular.AddChild(Line(L("try"), Light, _heading));
        var lessons = Column(3);
        bottom.AddChild(lessons);
        var heading = Row(lessons, 8);
        heading.AddChild(Line(L("lessons"), Light, _heading, true));
        ActionKey(heading, "next", L("all"), () => Navigate("lessons"), flat: true);
        foreach (var id in new[] { "editor", "wifi", "access", "problems" })
            Entry(popular, _catalog.Pages[id], L("question-" + id));
        foreach (var id in new[] { "lesson-0-flashlight", "lesson-1-remote", "lesson-1-air", "lesson-2-snake" })
            Entry(lessons, _catalog.Pages[id]);
    }

    private void Entry(Control parent, Page page, string? caption = null, bool preview = false)
    {
        var group = page.Category switch { 0 => "hardware", 1 => "ui", 2 => "games", _ => page.Group };
        if (group == "")
            group = page.Id;
        var key = Key(parent, () => Navigate(page.Id), Color.Transparent, true);
        key.ToolTip = page.Title;
        var list = Column(0);
        key.AddChild(list);
        list.AddChild(Rule());
        var row = Row(list, 10);
        row.Margin = new Thickness(3, 8, 6, 8);
        if (page.Component is { } component)
            row.AddChild(PartIcon(component, 48));
        else
            row.AddChild(new Symbol(group, Tint(group)));
        var title = Column(4);
        row.AddChild(title);
        title.AddChild(Line(caption ?? page.Title, Light, preview ? _bold : _normal, true));
        if (page.Component != null && !preview)
            title.AddChild(Line(page.Component.Name, Gold, _mono, true));
        if (preview)
        {
            var summary = page.Body.Split('\n', 2)[0];
            if (summary.Length > 90)
                summary = summary[..87] + "...";
            title.AddChild(Line(summary, Soft, _small, true));
            if (page.Family == "")
                row.AddChild(Line(page.Category < 0 ? L(group) : L("lessons"), page.Category < 0 ? Tint(group) : Gold, _small));
        }
        row.AddChild(new Symbol("more", Muted));
    }

    private void Links(Control parent, IEnumerable<Page> pages)
    {
        var list = Column(2);
        parent.AddChild(list);
        BoxContainer? row = null;
        foreach (var page in pages)
        {
            if (row == null)
            {
                row = Row(list, 20);
                Entry(row, page);
            }
            else
            {
                Entry(row, page);
                row = null;
            }
        }
        row?.AddChild(new Control { HorizontalExpand = true });
    }

    private void Results(Page[] pages, bool saved)
    {
        var row = Row(_body, 10);
        row.AddChild(Line(L(saved ? "saved" : "matches"), Light, _title));
        row.AddChild(Line(pages.Length.ToString(), Accent, _heading));
        if (pages.Length == 0)
        {
            Paragraph(_body, L(saved ? "no-saved" : "empty"), Soft);
            Links(_body, new[] { "first", "editor", "controller", "wall" }.Select(id => _catalog.Pages[id]));
            return;
        }

        if (!saved)
        {
            _topResult = pages[0].Id;
            row.AddChild(new Control { HorizontalExpand = true });
            row.AddChild(Line(L("enter"), Muted, _small, true));
        }
        var results = Column(2);
        _body.AddChild(results);
        var limit = _history[_position].Results;
        foreach (var page in pages.Take(limit))
            Entry(results, page, preview: true);
        if (limit < pages.Length)
            ActionKey(_body, "next", L("more"), () =>
            {
                Remember();
                _history[_position] = _history[_position] with { Results = limit + 24 };
                Display();
            });
    }

    private void Section(Page page)
    {
        var title = Row(_body, 12);
        title.AddChild(new Symbol(page.Id, Tint(page.Id), 27));
        title.AddChild(Line(page.Title, Light, _title));
        Paragraph(_body, page.Body, Soft);
        var items = _catalog.In(page.Id).ToArray();
        if (page.Id == "lessons")
        {
            for (var i = 0; i < GizmoHubWindow.LessonTabs.Length; i++)
            {
                _body.AddChild(Line(Loc.GetString("gizmo-hub-" + GizmoHubWindow.LessonTabs[i]), Gold, _heading));
                Links(_body, items.Where(p => p.Category == i));
            }
        }
        else if (items.Length > 15)
        {
            if (page.Id == "parts" && _parts.Count > 0)
            {
                var installed = items.Where(p => p.Component?.Installed.Length > 0).ToArray();
                if (installed.Length > 0)
                {
                    _body.AddChild(Line(L("installed"), Accent, _heading));
                    Links(_body, installed);
                    _body.AddChild(Line(L("parts"), Light, _heading));
                }
            }
            Links(_body, items);
        }
        else
        {
            var list = Column(1);
            _body.AddChild(list);
            foreach (var item in items)
                Entry(list, item, preview: true);
        }
    }

    private void Article(Page page)
    {
        var path = Row(_body, 8);
        ActionKey(path, "home", L("home"), () => Navigate("home"), flat: true);
        path.AddChild(new Symbol("more", Muted));
        ActionKey(path, "", L(page.Group), () => Navigate(page.Group), flat: true);
        if (page.Family != "")
        {
            path.AddChild(new Symbol("more", Muted));
            ActionKey(path, "", L(page.Family), () => Navigate(page.Family), flat: true);
        }
        path.AddChild(new Control { HorizontalExpand = true });
        var marked = Bookmarks.Contains(page.Id);
        ActionKey(path, marked ? "saved" : "save", L(marked ? "remove" : "save"), () =>
        {
            if (!Bookmarks.Remove(page.Id))
                Bookmarks.Insert(0, page.Id);
            Remember();
            Display();
        }, L("session"));

        var step = Array.IndexOf(Walkthrough, page.Id);
        if (step >= 0)
        {
            var steps = Row(_body, 3);
            for (var i = 0; i < Walkthrough.Length; i++)
            {
                var id = Walkthrough[i];
                var button = Key(steps, () => Navigate(id), Nav, true);
                button.Active = step == i;
                button.Underline = true;
                button.Refresh();
                button.ToolTip = L(id);
                var line = Row(button, 8);
                line.Margin = new Thickness(11, 8);
                line.AddChild(Line((i + 1).ToString("00"), step == i ? Accent : Muted, _mono));
                line.AddChild(Line(L("step-" + id), step == i ? Light : Soft, _bold, true));
            }
        }

        var title = Row(_body, 10);
        if (step >= 0)
            title.AddChild(new Illustration(page.Id, 40, Accent));
        if (page.Component is { } part)
        {
            title.AddChild(PartIcon(part, 96));
            var label = Column(6);
            label.VerticalAlignment = VAlignment.Center;
            title.AddChild(label);
            label.AddChild(Line(page.Title, Light, _title, true));
            label.AddChild(Line($"{part.Name}    {part.Type.Width} × {part.Type.Height}", Gold, _mono, true));
        }
        else
        {
            title.AddChild(Line(page.Title, Light, _title, true));
            if (page.Signature.Length is > 0 and <= 36)
                title.AddChild(Line(page.Signature, Violet, _mono));
        }
        if (page.Id == "first")
            Materials();
        else if (page.Component != null)
            ComponentPage(page, page.Component);
        else if (page.Family != "")
            FunctionPage(page);
        else if (page.Group == "functions")
        {
            Paragraph(_body, page.Body, Soft);
            var list = Column(2);
            _body.AddChild(list);
            foreach (var function in _catalog.In(page.Id))
                Entry(list, function, preview: true);
        }
        else if (page.Category >= 0)
            Lesson(page);
        else
        {
            var paragraphs = page.Body.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < paragraphs.Length; i++)
            {
                if (step >= 0 && paragraphs.Length > 1)
                {
                    var item = Row(_body, 14);
                    var number = Line((i + 1).ToString("00"), Accent, _mono);
                    number.VerticalAlignment = VAlignment.Top;
                    item.AddChild(number);
                    Paragraph(item, paragraphs[i], Light);
                }
                else
                    Paragraph(_body, paragraphs[i], Light);
            }
            if (page.Id == "wiring")
                Scheme(GizmoHubWindow.Flashlight());
            var showFirst = page.Group is "widgets" or "ui";
            if (showFirst && page.Layout != "")
                Preview(page.Layout);
            Code(page.Source, page.Layout, page.Id == "gamekeys");
            if (_nuggets != null && page.Id is "nuggets" or "include" or "versions")
                ActionKey(_body, "open", L("open-nuggets"), () =>
                {
                    Close();
                    _nuggets();
                }, primary: true);
            if (!showFirst && page.Layout != "")
                Preview(page.Layout);
        }
        var links = Column(8);
        links.AddChild(Line(L("see"), Soft, _bold));
        Links(links, page.Links.Select(id => _catalog.Pages[id]));
        _body.AddChild(links);
        Footer(page, step);
    }

    private void Materials()
    {
        var materials = new[] { ("battery", "bat"), ("processor", "cpu"), ("button", "button"), ("light", "light") };
        var parts = Row(_body, 7);
        foreach (var (name, prefix) in materials)
        {
            var part = _catalog.Pages["part-" + prefix];
            var key = Key(parts, () => Navigate(part.Id), Tile, true);
            key.ToolTip = part.Title;
            var detail = Column(2);
            detail.Margin = new Thickness(6, 4, 6, 9);
            key.AddChild(detail);
            detail.AddChild(new Illustration(name, 44, Accent) { HorizontalAlignment = HAlignment.Center });
            var label = Line(L("need-" + name), Light, _bold);
            label.HorizontalAlignment = HAlignment.Center;
            detail.AddChild(label);
        }
        Paragraph(_body, L("tools"), Light);
        Paragraph(_body, L("place"), Light);
        Scheme(GizmoHubWindow.Flashlight());
        ActionKey(_body, "hardware", L("template"), () => Navigate("lesson-0-flashlight"));
    }

    private void Lesson(Page page)
    {
        Paragraph(_body, page.Body, Light);
        var row = new BoxContainer { SeparationOverride = 12, Margin = new Thickness(12, 10) };
        Surface(_body, row, Color.FromHex("#29241e"));
        row.AddChild(new Symbol("lessons", Gold));
        var info = Column(2);
        row.AddChild(info);
        var category = Loc.GetString("gizmo-hub-" + GizmoHubWindow.LessonTabs[page.Category]);
        info.AddChild(Line("GizmoHub  /  " + Loc.GetString("gizmo-hub-learn") + "  /  " + category, Gold, _bold, true));
        if (page.Category == 1)
            info.AddChild(Line(":example " + page.Lesson, Soft, _mono, true));
        row.ToolTip = page.Tags;
        if (_lesson != null)
            ActionKey(row, "open", L("open"), () =>
            {
                Close();
                _lesson(page.Category, page.Lesson);
            }, primary: true);
        var data = GizmoHubWindow.LessonData(page.Category, page.Lesson, _parts);
        if (data.Layout is { } layout)
            Scheme(layout);
        if (data.Panel != "")
            Preview(data.Panel);
        Code(data.Text, data.Panel, page.Category == 2);
    }

    private void Footer(Page page, int step)
    {
        _footer.Parent!.Visible = true;
        var ids = step >= 0 ? Walkthrough : _catalog.In(page.Family == "" ? page.Group : page.Family).Select(p => p.Id).ToArray();
        var index = Array.IndexOf(ids, page.Id);
        if (index > 0)
        {
            var prev = _catalog.Pages[ids[index - 1]];
            ActionKey(_footer, "back", prev.Title, () => Navigate(prev.Id), prev.Title, expand: true);
        }
        else
            _footer.AddChild(new Control { HorizontalExpand = true });
        _footer.AddChild(Line($"{index + 1} / {ids.Length}", Soft, _mono));
        if (index + 1 < ids.Length)
        {
            var next = _catalog.Pages[ids[index + 1]];
            ActionKey(_footer, "next", next.Title, () => Navigate(next.Id), next.Title, primary: step >= 0, expand: true);
        }
        else
            ActionKey(_footer, "home", L("home"), () => Navigate("home"), expand: true);
    }

    private void Code(string source, string layout, bool game = false)
    {
        if (source.Length == 0 && layout.Length == 0)
            return;
        var block = Column(0);
        Surface(_body, block, Color.FromHex("#0a1019"), Edge);
        var bar = new BoxContainer { SeparationOverride = 4, Margin = new Thickness(6, 4) };
        Surface(block, bar, Nav);
        var scroll = new ScrollContainer { HorizontalExpand = true };
        block.AddChild(scroll);
        var tabs = new List<LinkButton>();
        Listing? listing = null;
        var current = "";
        var copy = new LinkButton(Tile);
        var caption = Line(L("copy"), Light, _normal);
        void Select(int index, string text)
        {
            current = text.Replace("\r", "");
            caption.Text = L("copy");
            for (var i = 0; i < tabs.Count; i++)
            {
                tabs[i].Active = i == index;
                tabs[i].Refresh();
            }
            if (listing != null)
                scroll.RemoveChild(listing);
            listing = new Listing(current, _mono, scroll);
            scroll.SetHeight = Math.Min(242, listing.SetHeight + 10);
            scroll.AddChild(listing);
            scroll.SetScrollValue(Vector2.Zero);
        }
        void Tab(string text, string name, string command)
        {
            if (text == "")
                return;
            var index = tabs.Count;
            var tab = Key(bar, () => Select(index, text), Color.Transparent);
            tab.Underline = true;
            tabs.Add(tab);
            var row = Row(tab, 9);
            row.Margin = new Thickness(10, 7);
            row.AddChild(Line(L(name), Light, _bold));
            row.AddChild(Line(command, Accent, _mono));
        }
        Tab(source, game ? "game-code" : "program", game ? ":game" : ":board");
        Tab(layout, "layout", ":ui");
        bar.AddChild(new Control { HorizontalExpand = true });
        copy.Refresh();
        var action = Row(copy, 8);
        action.Margin = new Thickness(9, 6);
        action.AddChild(new Symbol("copy", Soft));
        action.AddChild(caption);
        copy.OnPressed += _ =>
        {
            IoCManager.Resolve<IClipboardManager>().SetText(current);
            caption.Text = L("copied");
        };
        bar.AddChild(copy);
        Select(0, source == "" ? layout : source);
    }

    private sealed class Listing : Control
    {
        private readonly string[] _lines;
        private readonly VectorFont _font;
        private readonly ScrollContainer _scroll;
        private readonly int _digits;

        public Listing(string text, VectorFont font, ScrollContainer scroll)
        {
            _lines = text.Split('\n');
            _font = font;
            _scroll = scroll;
            _digits = _lines.Length.ToString().Length;
            SetWidth = (_digits + _lines.Max(s => s.Length) + 6) * Advance(1);
            SetHeight = _lines.Length * (font.GetLineHeight(1) + 2) + 18;
            HorizontalAlignment = HAlignment.Left;
            VerticalAlignment = VAlignment.Top;
            MouseFilter = MouseFilterMode.Ignore;
        }

        private float Advance(float scale) =>
            _font.TryGetCharMetrics(new Rune('M'), scale, out var metrics) ? metrics.Advance : 9 * scale;

        private static Color Palette(GizmoInk ink) => ink switch
        {
            GizmoInk.Keyword => Violet,
            GizmoInk.Strings => Accent,
            GizmoInk.Numbers => Gold,
            GizmoInk.Comments => Muted,
            _ => Light,
        };

        protected override void Draw(DrawingHandleScreen h)
        {
            var step = _font.GetLineHeight(UIScale) + 2 * UIScale;
            var advance = Advance(UIScale);
            var gutter = MathF.Round((_digits + 2.8f) * advance);
            h.DrawRect(new UIBox2(0, 0, gutter, PixelSize.Y), Ink);
            h.DrawRect(new UIBox2(gutter, 0, gutter + 1, PixelSize.Y), Edge);
            var start = Math.Max(0, (int) (_scroll.GetScrollValue().Y * UIScale / step) - 1);
            var end = Math.Min(_lines.Length, start + (int) (_scroll.PixelSize.Y / step) + 4);
            for (var i = start; i < end; i++)
            {
                var y = 10 * UIScale + i * step;
                h.DrawString(_font, new Vector2(advance * 1.5f, y), (i + 1).ToString().PadLeft(_digits), UIScale, Muted);
                GizmoCodeEdit.DrawLine(h, _font, _lines[i], (_digits + 4) * advance, y, advance, Palette, UIScale);
            }
        }
    }
}
