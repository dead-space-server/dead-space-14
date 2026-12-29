// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWorkshop
{
    private GizmoTopCanvas? _topCanvas;

    private void BuildTopMap(string source)
    {
        var canvas = new GizmoTopCanvas(source);
        _topCanvas = canvas;
        var tools = Row(_maps);
        var layer = new OptionButton { MinWidth = 128 };
        var brush = new OptionButton { MinWidth = 150, HorizontalExpand = true };
        tools.AddChild(layer);
        tools.AddChild(brush);
        layer.AddItem(L("ground"), 0);
        layer.AddItem(L("structures"), 1);
        layer.AddItem(L("cargo"), 2);
        var rotate = Key(tools, "rotate", () => { });
        var pan = Key(tools, "pan", () => { });
        var only = Key(tools, "isolate", () => { });
        var arrows = new[] { ">", "v", "<", "^" };
        rotate.Text = L("rotate") + "  >";
        rotate.OnPressed += _ =>
        {
            canvas.Direction = (canvas.Direction + 1) % 4;
            rotate.Text = L("rotate") + "  " + arrows[canvas.Direction];
        };
        pan.OnPressed += _ => pan.Pressed = canvas.Pan = !canvas.Pan;
        only.OnPressed += _ =>
        {
            only.Pressed = canvas.OnlyLayer = !canvas.OnlyLayer;
            canvas.Refresh(false);
        };
        void Palette(int id)
        {
            layer.SelectId(id);
            canvas.Layer = id;
            brush.Clear();
            var names = id switch
            {
                0 => Enumerable.Range(0, GizmoTopPlan.Terrain.Length).Select(i => L("floor" + i)),
                1 => canvas.Plan.Parts.Select(p => $"{p.Name}   /   {p.Art}"),
                _ => canvas.Plan.Goods.AsEnumerable(),
            };
            var i = 0;
            foreach (var name in names)
                brush.AddItem(name, i++);
            canvas.Brush = 0;
            brush.SelectId(0);
            rotate.Disabled = id != 1;
            pan.Pressed = canvas.Pan = false;
            canvas.Refresh(false);
        }
        Palette(1);
        layer.OnItemSelected += e => Palette(e.Id);
        brush.OnItemSelected += e =>
        {
            brush.SelectId(e.Id);
            canvas.Brush = e.Id;
            pan.Pressed = canvas.Pan = false;
        };
        var settings = Row(_maps);
        var width = new LineEdit { Text = canvas.Columns.ToString(), MinWidth = 45, MaxWidth = 56 };
        var height = new LineEdit { Text = canvas.Rows.ToString(), MinWidth = 45, MaxWidth = 56 };
        settings.AddChild(width);
        settings.AddChild(Caption("x", Sky));
        settings.AddChild(height);
        Key(settings, "resize", () =>
        {
            if (int.TryParse(width.Text, out var w) && int.TryParse(height.Text, out var h))
                canvas.ResizeGrid(w, h);
            else
                Note(L("topbad"), true);
        });
        Key(settings, "backstep", () => canvas.Undo(false));
        Key(settings, "forwardstep", () => canvas.Undo(true));
        Key(settings, "minus", () => canvas.Zoom(-1));
        Key(settings, "plus", () => canvas.Zoom(1));
        Key(settings, "camstart", canvas.StartHere);
        var position = Caption("", Sky);
        position.HorizontalExpand = true;
        settings.AddChild(position);
        canvas.Hover = text => position.Text = text;
        canvas.Invalid = () => Note(L("topbad"), true);
        canvas.Changed = () =>
        {
            width.Text = canvas.Columns.ToString();
            height.Text = canvas.Rows.ToString();
            Capacity(string.Join(GizmoProject.Separator, _stages.Select((stage, i) => i == _stage ? canvas.Source : stage)));
            _confirm = "";
        };
        _maps.AddChild(canvas);
        _maps.AddChild(Caption(L("tophint"), Sky));
    }
}
