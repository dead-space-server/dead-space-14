// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Text;
using Content.Client.DeadSpace.Stylesheets;
using Content.Client.DeadSpace.UserInterface.Hologram.Lobby;
using Content.Client.DeadSpace.UserInterface.Hologram.Options;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.UserInterface.Library;

/// <summary>
/// Building blocks of the "Dead Space" hologram interface. Windows are assembled from these instead of creating their
/// own panels, headers and rows, so the look of a block is changed here once and every window follows. Colours and
/// frames come from the sheetlets through the style classes set here.
/// </summary>
public static class HoloUi
{
    /// <summary>Height of a secondary action; the main action of a panel keeps its own.</summary>
    public const float ActionHeight = 34f;

    /// <summary>Width of a side column of a full-screen layout.</summary>
    public const float SideWidth = 420f;

    public const int PanelSeparation = 10;

    public static BoxContainer Column(int separation = 0)
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = separation,
        };
    }

    public static BoxContainer Row(int separation = 0)
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = separation,
        };
    }

    /// <summary>A projected panel with a header bar (title, optional muted tag) over its content; no title, no bar.</summary>
    public static PanelContainer Panel(Control content, string? title = null, string? tag = null)
    {
        content.VerticalExpand = true;
        var panel = new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.Surface, HologramLobbyStyleClass.Panel },
        };

        if (title == null)
        {
            panel.AddChild(content);
            return panel;
        }

        var column = Column(PanelSeparation);
        column.AddChild(Header(title, tag));
        column.AddChild(content);
        panel.AddChild(column);
        return panel;
    }

    /// <summary>The header bar of a panel section: the title in capitals, an optional muted tag after it.</summary>
    public static PanelContainer Header(string title, string? tag = null)
    {
        var row = Row(12);
        row.AddChild(new Label
        {
            Text = title.ToUpperInvariant(),
            StyleClasses = { DeadSpaceStyleClass.Title, HologramLobbyStyleClass.Title },
            VerticalAlignment = Control.VAlignment.Center,
        });

        if (tag != null)
        {
            row.AddChild(new Label
            {
                Text = tag,
                StyleClasses = { HologramLobbyStyleClass.Caption },
                VerticalAlignment = Control.VAlignment.Center,
            });
        }

        return new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.SectionHeader, HologramLobbyStyleClass.Header },
            Children = { row },
        };
    }

    /// <summary>A value of a <see cref="StatRow"/>, right-aligned.</summary>
    public static Label Value()
    {
        return new Label
        {
            StyleClasses = { HologramLobbyStyleClass.Value },
            HorizontalAlignment = Control.HAlignment.Right,
        };
    }

    /// <summary>A caption on the left, its value on the right.</summary>
    public static BoxContainer StatRow(string caption, Label value)
    {
        var row = Row(10);
        row.AddChild(new Label
        {
            Text = caption,
            StyleClasses = { HologramLobbyStyleClass.Caption },
            HorizontalExpand = true,
            VerticalAlignment = Control.VAlignment.Center,
        });
        row.AddChild(value);
        return row;
    }

    public static PanelContainer Divider()
    {
        return new PanelContainer { StyleClasses = { DeadSpaceStyleClass.AccentDim } };
    }

    /// <summary>The big page title, in spaced capitals.</summary>
    public static Label BigTitle(string text)
    {
        return new Label
        {
            Text = Spaced(text.ToUpperInvariant()),
            StyleClasses = { HologramLobbyStyleClass.BigTitle },
        };
    }

    /// <summary>A one-line centred label. Clipped labels measure zero wide, so it stretches over its column.</summary>
    public static Label CenteredLine(string styleClass)
    {
        return new Label
        {
            StyleClasses = { styleClass },
            HorizontalAlignment = Control.HAlignment.Stretch,
            Align = Label.AlignMode.Center,
            ClipText = true,
        };
    }

    /// <summary>Hologram tabs with one titled page; more pages can be added later.</summary>
    public static TabContainer Tabs(string title, Control page)
    {
        var tabs = new TabContainer
        {
            StyleClasses = { HologramMenuStyleClass.Tabs },
            HorizontalExpand = true,
            VerticalExpand = true,
            Children = { page },
        };
        TabContainer.SetTabTitle(page, title.ToUpperInvariant());
        return tabs;
    }

    /// <summary>Makes a button a secondary action: full width of its slot, the lower fixed height.</summary>
    public static void Compact(Control control)
    {
        control.MinSize = new Vector2(0, ActionHeight);
    }

    /// <summary>Wide tracking: the engine has no letter spacing, so letters get spaces between them.</summary>
    public static string Spaced(string text)
    {
        var builder = new StringBuilder(text.Length * 2);
        foreach (var letter in text)
        {
            if (builder.Length > 0)
                builder.Append(' ');

            builder.Append(letter);
        }

        return builder.ToString();
    }
}
