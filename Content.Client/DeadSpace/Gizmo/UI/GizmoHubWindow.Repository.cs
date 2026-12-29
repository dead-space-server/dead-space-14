// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow
{
    private void Details(GizmoHubCard card, GizmoHubResult result)
    {
        _detail.RemoveAllChildren();
        _confirm = "";
        GizmoHubRequest Query(string action) => new(action) { Repo = card.Id, Version = card.Version, Kind = _category };
        var row = Row(_detail, 10);
        if (result.Item?.Kind == "lib")
            row.AddChild(new Glyph("lib", 60));
        var heading = Column(2);
        heading.HorizontalExpand = true;
        row.AddChild(heading);
        Row(heading).AddChild(Line(card.Title, Paper, true, _heading));
        var meta = Row(heading);
        meta.AddChild(Line(card.Author + "    /    " + L(card.Featured ? "featured" : card.Shared ? "public" : "closed") +
            "    /    r" + card.Version, Soft, true));
        if (card.Mine)
        {
            row.AddChild(new Glyph("heart", 16) { VerticalAlignment = VAlignment.Center });
            row.AddChild(Line(card.Likes.ToString(), Soft));
            Add(row, L("manage"), Manage).VerticalAlignment = VAlignment.Center;
        }
        else
        {
            Add(row, L(card.Liked ? "unlike" : "like") + "  " + card.Likes, () =>
                Ask(Query(card.Liked ? "unlike" : "like")), card.Liked).VerticalAlignment = VAlignment.Center;
            Add(row, L("fork"), () => Create(card)).VerticalAlignment = VAlignment.Center;
        }

        Sections(card, result, "files");
        if (card.Description.Length > 0)
            Row(_detail).AddChild(Line(card.Description.Split('\n')[0], Soft, true));
        _status.Text = L(card.Shared ? "publichint" : "privacy");

        void File(string action, GizmoHubFile f, bool replace = false)
        {
            var q = Query(action);
            q.Kind = f.Kind;
            q.Name = f.Name;
            q.Revision = f.Revision;
            q.Replace = replace;
            Ask(q);
        }

        void Manage()
        {
            _detail.RemoveAllChildren();
            _confirm = "";
            _detail.AddChild(Line(card.Title, Paper, false, _heading));
            _detail.AddChild(Line(L(card.Shared ? "publichint" : "privacy"), Soft));
            var buttons = Row(_detail);
            Add(buttons, L(card.Shared ? "private" : "publish"), () =>
            {
                if (card.Shared || Confirm("pub", "expose"))
                    Ask(Query(card.Shared ? "private" : "publish"));
            }, true);
            Add(buttons, L("refresh"), () => Ask(Query("open")));
            Add(buttons, L("back"), () => Details(card, result));
            var files = Column(7);
            Scroll(_detail, files);
            foreach (var f in result.Files.DistinctBy(f => (f.Name, f.Kind)))
            {
                var file = Row(files, 10);
                file.AddChild(new Glyph(f.Kind) { VerticalAlignment = VAlignment.Center });
                file.AddChild(Line(f.Name, Paper, true));
                file.AddChild(Line("v" + f.Revision, Soft));
                Add(file, L("remove"), () =>
                {
                    if (Confirm("remove/" + f.Name + "/" + f.Kind, "erase"))
                        File("remove", f);
                });
            }
            Add(_detail, L("delete-repo"), () =>
            {
                if (Confirm("delete", "erase"))
                    Ask(Query("delete"));
            });
            _status.Text = L("limits");
        }

        void Save()
        {
            _detail.RemoveAllChildren();
            _confirm = "";
            _detail.AddChild(Line(L("saveas") + "    /    " + card.Title, Orange, false, _heading));
            _detail.AddChild(_file);
            _status.Text = L("limits");
            void Choice(string kind, string title, string hint)
            {
                var block = Row(_detail, 12);
                block.AddChild(new Glyph(kind, 40));
                block.AddChild(Line(L(hint), Soft, true));
                Add(block, L(title), () =>
                {
                    var name = _file.Text.Trim();
                    var q = _capture(kind);
                    if (q == null || kind == "lib" && !GizmoLibrary.Nugget(name, q.Text))
                    {
                        _status.Text = L(kind == "lib" ? "liberror" : "invalid");
                        return;
                    }
                    if (card.Shared && !Confirm(kind + ":" + name, "expose"))
                        return;
                    q.Name = name;
                    q.Kind = kind;
                    q.Version = card.Version;
                    q.Repo = card.Id;
                    Ask(q);
                }, true);
            }
            var current = _mode == "pixel" ? "game" : _mode;
            Choice(current, "save-" + current, "hint-" + current);
            if (_mode is "code" or "ui")
                Choice("board", "chip", "hint-board");
            if (_mode is "code" or "game" or "pixel")
                Choice("lib", "publishlib", "hint-lib");
            _detail.AddChild(Line(L(card.Shared ? "publichint" : "privacy"), Soft));
            Add(_detail, L("back"), () => Details(card, result));
        }

        if (result.Item is not { } item)
        {
            if (_mode != "" && card.Mine)
            {
                var create = Row(_detail);
                Add(create, "+  " + L("addfile"), Save, true);
            }
            _detail.AddChild(new Control { VerticalExpand = true });
            _detail.AddChild(Line(L("nofiles"), Soft));
            _detail.AddChild(new Control { VerticalExpand = true });
            return;
        }

        var select = Row(_detail, 8);
        var entries = result.Files.DistinctBy(f => (f.Name, f.Kind)).ToArray();
        var options = new OptionButton { HorizontalExpand = true, RectClipContent = true };
        for (var i = 0; i < entries.Length; i++)
            options.AddItem(L(entries[i].Kind) + "   /   " + entries[i].Name, i);
        options.SelectId(Array.FindIndex(entries, f => f.Kind == item.Kind && f.Name == item.Name));
        options.OnItemSelected += e => File("preview", entries[e.Id]);
        select.AddChild(options);
        var history = result.Files.Where(f => f.Kind == item.Kind && f.Name == item.Name).ToArray();
        var versions = new OptionButton { MinWidth = 136 };
        for (var i = 0; i < history.Length; i++)
            versions.AddItem("v" + history[i].Revision + (i == 0 ? "   " + L("latest") + "    " : ""), i);
        versions.SelectId(Array.FindIndex(history, f => f.Revision == item.Revision));
        versions.OnItemSelected += e => File("preview", history[e.Id]);
        select.AddChild(versions);
        Preview(result, item);
        var actions = Row(_detail, 10);
        var compatible = _mode switch
        {
            "scheme" => item.Kind is "board" or "scheme",
            "map" => item.Kind == "map",
            "pixel" or "" => item.Kind is "game" or "map",
            _ => item.Kind != "scheme",
        };
        if (item.Kind == "lib")
        {
            var previous = _packages.FirstOrDefault(p => p.Name == item.Name);
            var installed = previous?.Repo == card.Id && previous.Revision == item.Revision;
            if (installed)
                Add(actions, L("installed"), () => Installed(item.Name), true);
            else
                Add(actions, "pull   " + item.Name + "   v" + item.Revision, () =>
                {
                    if (previous != null && !Confirm("substitute", "swap"))
                        return;
                    File("pull", item, previous != null);
                }, true);
            _status.Text = L(installed ? "howpull" : "pullhint");
        }
        if (compatible)
        {
            var label = item.Kind switch
            {
                "board" => _mode == "scheme" ? "usepcb" : "usecode",
                "lib" => "source",
                "scheme" => "usepcb",
                _ => "take",
            };
            Add(actions, L(label), () =>
            {
                if (Confirm("take", "replace"))
                    File("take", item);
            }, item.Kind != "lib");
        }
        else if (item.Kind != "lib")
            actions.AddChild(Line(L(item.Kind is "scheme" or "board" ? "bench" : "terminal"), Soft));
        actions.AddChild(new Control { HorizontalExpand = true });
        if (_curator && card.Shared)
            Add(actions, L(card.Featured ? "unfeature" : "feature"), () =>
            {
                if (Confirm("feature", card.Featured ? "unfeature-ask" : "feature-ask"))
                    File(card.Featured ? "unfeature" : "feature", item);
            });
        if (card.Mine && _mode != "")
            Add(actions, "+  " + L("addfile"), Save);
    }
}
