// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.UserInterface.Library;

/// <summary>The page behind a full-screen hologram layout: one flat colour, the one the scenes fade into.</summary>
public sealed class HoloPage : Control
{
    public HoloPage()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        handle.DrawRect(PixelSizeBox, DeadSpaceStylePalette.SurfaceDark.WithAlpha(1f));
    }
}
