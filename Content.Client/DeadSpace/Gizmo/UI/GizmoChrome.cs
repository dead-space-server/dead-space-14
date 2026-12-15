// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public static class GizmoChrome
{
    public static readonly Color Gold = Color.FromHex("#d7b56d");
    public static readonly Color Panel = Color.FromHex("#1b1f26");

    public static Label Header(string text)
    {
        return new Label
        {
            Text = text,
            FontColorOverride = Gold,
            Margin = new Thickness(0, 2, 0, 4),
        };
    }

    public static PanelContainer Card(Color stripe, Control body)
    {
        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
        };
        row.AddChild(new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(stripe),
            MinWidth = 3,
            VerticalExpand = true,
        });
        var pad = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(8, 4, 8, 4),
            HorizontalExpand = true,
        };
        pad.AddChild(body);
        row.AddChild(pad);
        var card = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(Panel),
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 0, 4),
        };
        card.AddChild(row);
        return card;
    }
}
