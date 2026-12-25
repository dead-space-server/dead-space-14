// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoTemplateBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GizmoTemplateWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GizmoTemplateWindow>();
        _window.Save += name => SendMessage(new GizmoTemplateSave(name));
        _window.Print += name => SendMessage(new GizmoTemplatePrint(name));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GizmoTemplateList list)
            _window?.Populate(list);
    }
}

public sealed class GizmoTemplateWindow : DefaultWindow
{
    public event Action<string>? Save;
    public event Action<string>? Print;
    private readonly BoxContainer _list = new() { Orientation = BoxContainer.LayoutOrientation.Vertical };

    public GizmoTemplateWindow()
    {
        Title = Loc.GetString("gizmo-template-title");
        MinSize = SetSize = new Vector2(560, 400);
        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8 };
        Contents.AddChild(root);
        root.AddChild(new Label { Text = Loc.GetString("gizmo-template-hint") });
        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        var name = new LineEdit { HorizontalExpand = true, PlaceHolder = Loc.GetString("gizmo-template-name") };
        var save = new Button { Text = Loc.GetString("gizmo-template-save") };
        save.OnPressed += _ => Save?.Invoke(name.Text);
        row.AddChild(name);
        row.AddChild(save);
        root.AddChild(row);
        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_list);
        root.AddChild(scroll);
    }

    public void Populate(GizmoTemplateList state)
    {
        _list.RemoveAllChildren();
        if (state.Names.Count == 0)
            _list.AddChild(new Label { Text = Loc.GetString("gizmo-template-empty") });
        foreach (var (name, count) in state.Names.OrderBy(p => p.Key))
        {
            var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
            row.AddChild(new Label { Text = name, ToolTip = name, ClipText = true, HorizontalExpand = true });
            row.AddChild(new Label { Text = Loc.GetString("gizmo-template-count", ("count", count)) });
            var button = new Button { Text = Loc.GetString("gizmo-template-print") };
            button.OnPressed += _ => Print?.Invoke(name);
            row.AddChild(button);
            _list.AddChild(row);
        }
    }
}
