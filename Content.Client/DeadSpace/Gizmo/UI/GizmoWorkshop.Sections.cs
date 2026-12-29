// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWorkshop
{
    private readonly List<GizmoLabButton> _choices = new();
    private readonly List<string> _snippets = new();
    private readonly OptionButton _events = new() { HorizontalExpand = true };
    private BoxContainer _selector = default!;
    private BoxContainer _examples = default!;
    private int _section;
    private string _body = "";
    private static readonly string[] Names = ["logic", "actors", "terrain", "source"];

    private void BuildSections(BoxContainer column)
    {
        _selector = Row(column);
        for (var i = 0; i < Names.Length; i++)
        {
            var id = i;
            _choices.Add(Key(_selector, Names[id], () => SelectSection(id), fill: true));
        }
        _examples = Row(column);
        _examples.AddChild(_events);
        _events.OnItemSelected += e => _events.SelectId(e.Id);
        Key(_examples, "addexample", () =>
        {
            if ((uint) _events.SelectedId >= _snippets.Count)
                return;
            var extra = _snippets[_events.SelectedId];
            var newText = _lastCode.TrimEnd() + (_lastCode.Trim().Length > 0 ? "\n" : "") + extra;
            if (newText.Length > GizmoProject.MaxSource)
            {
                Note(L("limit"), true);
                return;
            }
            _busy = true;
            Set(_code, newText);
            _busy = false;
            Edited();
            ShowExamples();
        });
    }

    private static bool IsMap(string source) => GizmoArcadeLevel.Editable(source) ||
        GizmoArcadeLevel.Identify(source) is GizmoArcadeMap.Hangar or GizmoArcadeMap.Castle;

    private (int Start, int End) Bounds(string[] lines)
    {
        if (_section == 3)
            return (0, lines.Length);
        var rules = Array.FindIndex(lines, line => line.Trim() == ":rules");
        var script = Array.FindIndex(lines, line => line.Trim() == ":script");
        if (rules < 0)
            rules = lines.Length;
        if (script < 0)
            script = lines.Length;
        if (_section == 2)
            return (0, Math.Min(rules, script));
        var index = _section == 0 ? script : rules;
        var other = _section == 0 ? rules : script;
        return (index + 1, index < other ? other : lines.Length);
    }

    internal void SelectSection(int index)
    {
        _section = index;
        var lines = _body.Split('\n');
        var (start, end) = Bounds(lines);
        _lastCode = start >= end ? "" : string.Join("\n", lines, start, end - start);
        _busy = true;
        Set(_code, _lastCode);
        _busy = false;
        Highlight(_choices, index);
        UpdateSections();
    }

    internal string ReplaceSection(string content)
    {
        if (_section == 3)
            return content;
        var lines = _body.Split('\n');
        var (start, end) = Bounds(lines);
        var replacement = content.Length == 0 ? Array.Empty<string>() : content.Split('\n');
        if (start > lines.Length)
        {
            var at = _section == 1 ? Array.FindIndex(lines, l => l.Trim() == ":script") : -1;
            start = end = at < 0 ? lines.Length : at;
            replacement = [_section == 0 ? ":script" : ":rules", .. replacement];
        }
        return string.Join("\n", lines.Take(start).Concat(replacement).Concat(lines.Skip(end)));
    }

    private void Capacity(string source)
    {
        var lines = source.Count(c => c == '\n') + 1;
        _size.Text = $"{source.Length}/{GizmoProject.MaxSource}   {lines}/{GizmoProject.MaxLines}" +
            (source != _clean ? " *" : "");
        _size.ToolTip = L("limits");
        _size.FontColorOverride = source.Length > GizmoProject.MaxSource || lines > GizmoProject.MaxLines ? Coral : GizmoChrome.Dim;
    }

    private void UpdateSections()
    {
        _selector.Visible = _page == 0 && (_section != 3 || IsMap(_body));
        _examples.Visible = _selector.Visible && _section is 0 or 1;
        _soundTools.Visible = _page == 0 && _section is 0 or 3;
        _codeTools.Visible = _page == 0 && _section != 0;
        if (_page != 0)
            return;
        _editorTitle.Text = _selector.Visible ? L(Names[_section] + "title") : L("program");
        _context.Text = L(_selector.Visible ? Names[_section] + "tip" : "codehelp");
        if (GizmoTopPlan.Supports(_body))
            _context.Text = L("topcode");
        _code.Placeholder = new Robust.Shared.Utility.Rope.Leaf(L(_section == 0 ? "logicempty" : "codehelp"));
        if (_examples.Visible)
            ShowExamples();
    }

    private void ShowExamples()
    {
        _snippets.Clear();
        _events.Clear();
        void Add(string name, string sample)
        {
            if (_snippets.Count >= 96)
                return;
            _events.AddItem(name, _snippets.Count);
            _snippets.Add(sample);
        }
        if (GizmoTopPlan.Supports(_body))
        {
            if (_section == 1)
            {
                Add("title", "title Factory");
                Add("global", "global credits");
            }
            else
            {
                var declared = _body.Split('\n').Select(l => l.Trim()).ToHashSet();
                void Offer(string name, string sample)
                {
                    if (!declared.Contains("on " + name))
                        Add("on " + name, $"on {name}\n  {sample}\nend");
                }
                if (declared.Any(line => line.StartsWith("squad ", StringComparison.Ordinal)))
                {
                    Offer("select", "n = squadsize");
                    Offer("order", "x = orderx\n  y = ordery");
                }
                Offer("delivery", "score batch * 10\n  checkpoint");
                Offer("built", "sound fx_double_beep 50");
                Offer("sold", "sound fx_metal_slam1 35");
                Offer("tap", "message partat(selfx,selfy)");
                Offer("tick", "elapsed = ticks");
                foreach (var line in declared)
                {
                    var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (fields.Length >= 4 && fields[0] == "part" && fields[2] == "actor")
                        Offer("work " + fields[1], "moveunit selfx selfy selfdir");
                }
                Add(L("newlib"), "import helpers\n:lib helpers\nfunction bonus(n)\n  return n * 2\nend\n:endlib");
            }
        }
        else if (_section == 1)
        {
            if (_body.Contains("theme side", StringComparison.Ordinal))
            {
                Add("boss", "object king 4 3 boss medibot 180\nenemy king 440 3 10 54 12 hunt");
                foreach (var role in new[] { "platform", "vehicle", "pet", "flier", "turret", "trap", "actor" })
                    Add(role, $"object unit 4 3 {role} medibot 100");
            }
            Add(L("newenemy"), "put bot 4 3 guard crew_security\nenemy bot 100 4 7 260 12 hunt");
            Add(L("newitem"), "put fuse 3 3 item battery");
            Add(L("newpanel"), "put console 5 3 button terminal");
            Add(L("newwall"), "wall passage 7 3");
            Add(L("newlamp"), "lamp beacon 4 3 192 85 mint");
            Add(L("newzone"), "zone lab 3 2 2 2");
        }
        else
        {
            var lines = _body.Split('\n');
            var events = lines.Select(l => l.Trim()).Where(l => l.StartsWith("on ", StringComparison.Ordinal)).ToHashSet();
            void Hook(string key, string example)
            {
                if (!events.Contains("on " + key))
                    Add("on " + key, "on " + key + "\n  " + example + "\nend");
            }
            foreach (var line in lines)
            {
                var a = line.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length < 2)
                    continue;
                var id = a[1];
                if (a[0] == "wall")
                {
                    Hook("hit " + id, "open " + id);
                    Hook("interact " + id, "message \"LOCKED\"");
                }
                else if (a[0] == "zone")
                {
                    Hook("enter " + id, "light " + id + " 50");
                    Hook("leave " + id, "light " + id + " 100");
                }
                else if (a[0] == "object" && a.Length >= 6)
                {
                    Hook("touch " + id, "sound fx_double_beep 65");
                    Hook("interact " + id, "sound fx_sparks1 55");
                    if (a[4] is "boss" or "flier" or "turret")
                    {
                        Hook("think " + id, $"if sees and ticks % 30 == 0 then\n    attack {id} projectile 400 10\n  end");
                        Hook("hit " + id, "hp = selfhp");
                        Hook("death " + id, "sound fx_explosion_small1 70");
                    }
                    else
                        Hook("think " + id, $"steer {id} 5 3");
                }
                else if (a[0] == "put" && a.Length >= 6)
                {
                    switch (a[4])
                    {
                        case "guard" or "dog" or "elite" or "imp":
                            Hook("think " + id, $"if selfhp < 30 then\n    behave {id} flee\n  else\n    behave {id} hunt\n  end");
                            Hook("hit " + id, "sound alarm");
                            Hook("death " + id, "score 50");
                            break;
                        case "key" or "potion" or "item" or "shield":
                            Hook("pickup " + id, "sound pickup");
                            Hook("use " + id, "heal 10\n  take " + id);
                            break;
                        case "npc" or "decor" or "button":
                            Hook("interact " + id, "message \"OK\"");
                            Hook("hit " + id, "hide " + id);
                            break;
                    }
                }
            }
            Hook("start", "message \"READY\"");
            Hook("tick", "elapsed = ticks");
            if (!_body.Contains(":lib helpers", StringComparison.Ordinal))
                Add(L("newlib"), "import helpers\n:lib helpers\nfunction bonus(n)\n  return n * 2\nend\n:endlib");
            Add(L("newtimer"), "on timer pulse\n  sound beep\nend");
        }
        _events.SelectId(0);
    }
}
