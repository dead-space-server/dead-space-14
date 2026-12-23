// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.UserInterface;

/// <summary>A small arrow in the corner of buttons that open the browser.</summary>
public static class ExternalLinkMark
{
    public const string StyleClassMark = "DeadSpaceExternalLinkMark";

    public static void Add(params Button[] buttons)
    {
        foreach (var button in buttons)
        {
            button.AddChild(new TextureRect
            {
                TexturePath = "/Textures/Interface/VerbIcons/open.svg.192dpi.png",
                StyleClasses = { StyleClassMark },
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                SetSize = new Vector2(12, 12),
                HorizontalAlignment = Control.HAlignment.Right,
                VerticalAlignment = Control.VAlignment.Top,
                // Sits in the button's side padding, clear of the caption.
                Margin = new Thickness(0, 0, -12, 0),
            });
        }
    }
}
