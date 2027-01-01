// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoHubButton : ContainerButton
{
    public GizmoHubButton(Action open, bool compact = false)
    {
        var font = new VectorFont(IoCManager.Resolve<IResourceCache>().GetResource<FontResource>(
            "/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf"), compact ? 11 : 13);
        MinHeight = compact ? 24 : 34;
        var line = new BoxContainer
        {
            SeparationOverride = 2,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            Margin = new Thickness(9, 1, 9, 1),
        };
        line.AddChild(new Label { Text = "Gizmo", FontOverride = font, FontColorOverride = Color.White });
        var tag = new PanelContainer { PanelOverride = new StyleBoxFlat(Color.FromHex("#ff9900")) };
        tag.AddChild(new Label { Text = " HUB ", FontOverride = font, FontColorOverride = Color.Black });
        line.AddChild(tag);
        AddChild(line);
        OnPressed += _ => open();
        DrawModeChanged();
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        var over = DrawMode is DrawModeEnum.Pressed or DrawModeEnum.Hover;
        StyleBoxOverride = new StyleBoxFlat(Color.FromHex(over ? "#382a17" : "#101113"))
        {
            BorderColor = Color.FromHex(over ? "#ff9900" : "#634421"),
            BorderThickness = new Thickness(1),
        };
        Modulate = Disabled ? Color.Gray : Color.White;
    }
}
