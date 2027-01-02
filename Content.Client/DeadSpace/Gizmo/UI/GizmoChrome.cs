// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public abstract class GizmoLabWindow : DefaultWindow
{
    protected GizmoLabWindow()
    {
        Contents.Margin = new Thickness(10);
        foreach (var child in Children)
        {
            if (child is PanelContainer panel)
                panel.PanelOverride = GizmoChrome.Frame(GizmoChrome.Shell, GizmoChrome.Edge);
        }

        WindowHeader.PanelOverride = new StyleBoxFlat(GizmoChrome.Inset)
        {
            BorderColor = GizmoChrome.Mint,
            BorderThickness = new Thickness(4, 0, 0, 1),
        };
        TitleLabel.Margin = new Thickness(10, 0, 0, 0);
        TitleLabel.FontColorOverride = GizmoChrome.Mint;
    }
}

public static class GizmoChrome
{
    public static readonly Color Mint = Color.FromHex("#80e6c9");
    public static readonly Color Gold = Color.FromHex("#ffbf78");
    public static readonly Color Shell = Color.FromHex("#1b242e");
    public static readonly Color Inset = Color.FromHex("#101b23");
    public static readonly Color Edge = Color.FromHex("#435262");
    public static readonly Color Text = Color.FromHex("#eff5f5");
    public static readonly Color Dim = Color.FromHex("#b1c6cc");

    public static StyleBoxFlat Frame(Color face, Color edge) => new(face)
    {
        BorderColor = edge,
        BorderThickness = new Thickness(1),
    };

    public static Label Header(string text) => new()
    {
        Text = text,
        FontColorOverride = Gold,
        Margin = new Thickness(0, 2, 0, 4),
    };

    public static PanelContainer Card(Color stripe, Control body, Color? surface = null)
    {
        var card = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat(surface ?? Inset)
            {
                BorderColor = stripe,
                BorderThickness = new Thickness(3, 0, 0, 0),
            },
            HorizontalExpand = true,
        };
        body.Margin = new Thickness(9, 6, 9, 6);
        card.AddChild(body);
        return card;
    }
}

public sealed class GizmoLabButton : Button
{
    private static readonly StyleBoxFlat Neutral = GizmoChrome.Frame(Color.FromHex("#283340"), GizmoChrome.Edge);
    private static readonly StyleBoxFlat Hover = GizmoChrome.Frame(Color.FromHex("#405163"), GizmoChrome.Dim);
    private static readonly StyleBoxFlat Active = GizmoChrome.Frame(Color.FromHex("#143932"), GizmoChrome.Mint);
    private static readonly StyleBoxFlat Inactive = GizmoChrome.Frame(GizmoChrome.Shell, GizmoChrome.Edge);
    private static readonly StyleBoxFlat Confirm = GizmoChrome.Frame(GizmoChrome.Mint, GizmoChrome.Mint);
    private static readonly StyleBoxFlat ConfirmHover = GizmoChrome.Frame(Color.FromHex("#afffea"), GizmoChrome.Mint);
    private readonly bool _primary;
    private readonly GizmoPanelSkin? _skin;

    internal GizmoLabButton(bool primary, GizmoPanelSkin? skin) : this(primary)
    {
        _skin = skin;
        if (skin == null)
            return;
        Label.Margin = new Thickness(8, 7);
        DrawModeChanged();
    }

    public GizmoLabButton(bool primary = false)
    {
        _primary = primary;
        Label.Margin = new Thickness(8, 4, 8, 4);
        DrawModeChanged();
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        if (Label == null)
            return;
        if (_skin != null)
        {
            _skin.PaintKey(this, _primary, DrawMode);
            return;
        }

        StyleBoxOverride = DrawMode switch
        {
            DrawModeEnum.Disabled => Inactive,
            DrawModeEnum.Pressed => Active,
            DrawModeEnum.Hover => _primary ? ConfirmHover : Hover,
            _ => _primary ? Confirm : Neutral,
        };
        Label.FontColorOverride = DrawMode switch
        {
            DrawModeEnum.Disabled => GizmoChrome.Dim,
            DrawModeEnum.Pressed => GizmoChrome.Mint,
            _ => _primary ? GizmoChrome.Inset : GizmoChrome.Text,
        };
    }
}
