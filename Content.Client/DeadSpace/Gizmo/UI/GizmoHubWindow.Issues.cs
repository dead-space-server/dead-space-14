// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow
{
    private static void Paragraph(Control parent, string body, Color color)
    {
        var label = new RichTextLabel { HorizontalExpand = true };
        label.SetMessage(body, color);
        parent.AddChild(label);
    }

    private TextEdit Compose(string value)
    {
        var label = Row(_detail);
        label.AddChild(Line(L("body"), Paper, true, _bold));
        var counter = Line("", Soft, false, _mono);
        label.AddChild(counter);
        var field = new TextEdit { TextRope = new Rope.Leaf(value), VerticalExpand = true, HorizontalExpand = true };
        void Count()
        {
            counter.Text = field.TextLength + " / " + GizmoHubRequest.MaxDescription;
            counter.FontColorOverride = field.TextLength <= GizmoHubRequest.MaxDescription ? Soft : Orange;
        }
        field.OnTextChanged += _ => Count();
        Count();
        Surface(_detail, field, Ink, 12, true);
        return field;
    }

    private void SubmitText(GizmoHubRequest request, TextEdit field)
    {
        if (field.TextLength > GizmoHubRequest.MaxDescription)
        {
            _status.Text = L("names");
            return;
        }
        request.Description = Rope.Collapse(field.TextRope).Replace("\r", "").Trim();
        if (request.Action == "report" && (request.Name.Length == 0 || request.Description.Length == 0))
        {
            _status.Text = L("report-hint");
            return;
        }
        Ask(request);
    }

    private void Sections(GizmoHubCard card, GizmoHubResult result, string section)
    {
        var nav = Row(_detail, 2);
        Tab(nav, L("contents"), () =>
        {
            if (result.Action is "issues" or "resolve" or "report")
                Ask(new("open") { Repo = card.Id, Kind = _category });
            else
                Details(card, result);
        }, section == "files");
        Tab(nav, L("body"), () => Description(card, result), section == "about");
        Tab(nav, "Issues   " + card.OpenIssues, () => Ask(new("issues") { Repo = card.Id }), section == "issues");
    }

    private void SectionHeader(GizmoHubCard card, GizmoHubResult result, string section)
    {
        _detail.RemoveAllChildren();
        _confirm = "";
        var top = Row(_detail);
        top.AddChild(Line(card.Title, Paper, true, _heading));
        top.AddChild(Line(card.Author + "    /    r" + card.Version, Soft));
        Sections(card, result, section);
        _status.Text = L(card.Shared ? "publichint" : "privacy");
    }

    private void Description(GizmoHubCard card, GizmoHubResult result, bool edit = false)
    {
        SectionHeader(card, result, "about");
        if (edit)
        {
            var body = Compose(card.Description);
            var buttons = Row(_detail);
            Add(buttons, L("save"), () => SubmitText(new("describe") { Repo = card.Id, Version = card.Version }, body), true);
            Add(buttons, L("back"), () => Description(card, result));
            return;
        }
        var content = Column(12);
        var box = Column();
        box.HorizontalExpand = true;
        Scroll(_detail, content);
        Surface(content, box, Ink, 18);
        Paragraph(box, card.Description == "" ? L("no-description") : card.Description, Paper);
        if (card.Mine)
            Add(Row(_detail), L("edit-description"), () => Description(card, result, true), true);
    }

    private void Issues(GizmoHubCard card, GizmoHubResult result, int page)
    {
        SectionHeader(card, result, "issues");
        void Turn(int next) => Ask(new("issues") { Repo = card.Id, Page = next });
        void Report()
        {
            SectionHeader(card, result, "issues");
            _detail.AddChild(Line(L("new-issue"), Orange, false, _bold));
            var title = new LineEdit { PlaceHolder = L("subject"), HorizontalExpand = true };
            _detail.AddChild(title);
            var field = Compose("");
            var submit = Row(_detail);
            Add(submit, L("submit"), () => SubmitText(new("report") { Repo = card.Id, Name = title.Text.Trim() }, field), true);
            Add(submit, L("back"), () => Issues(card, result, page));
            _status.Text = L("report-hint");
        }
        var menu = Row(_detail);
        Add(menu, "+  " + L("new-issue"), Report, true);
        menu.AddChild(Line(L("issue-count") + " " + card.OpenIssues, Green, true, _bold));
        if (page > 0)
            Add(menu, "<", () => Turn(page - 1));
        menu.AddChild(Line(L("page") + " " + (page + 1), Soft));
        if (result.More)
            Add(menu, ">", () => Turn(page + 1));
        Add(menu, L("refresh"), () => Turn(page));
        var list = Column(10);
        list.HorizontalExpand = true;
        Scroll(_detail, list);
        if (result.Issues.Length == 0)
            Paragraph(list, L("no-issues"), Soft);
        foreach (var issue in result.Issues)
        {
            var block = Column(7);
            Surface(list, block, Ink, 13);
            var row = Row(block, 9);
            row.AddChild(Line("#" + issue.Number, Soft, false, _mono));
            var subject = Line(issue.Title, Paper, true, _bold);
            subject.ToolTip = issue.Title;
            row.AddChild(subject);
            var accent = issue.State switch { "open" => Green, "closed" => Color.FromHex("#b9a1ff"), _ => Orange };
            row.AddChild(Line(L("state-" + issue.State), accent, false, _bold));
            Paragraph(block, issue.Body, Paper);
            var controls = Row(block);
            controls.AddChild(Line(issue.Author, Soft, true));
            if (!card.Mine && !card.CanResolve)
                continue;
            foreach (var state in new[] { "open", "closed", "rejected" })
            {
                if (state == issue.State)
                    continue;
                Add(controls, L("set-" + state), () => Ask(new("resolve")
                {
                    Repo = card.Id, Page = page, State = state, Number = issue.Number, Version = issue.Version,
                }));
            }
        }
        _status.Text = L("issues-hint");
    }
}
