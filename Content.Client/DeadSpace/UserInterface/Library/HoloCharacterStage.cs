// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.UserInterface.Hologram.Lobby;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.UserInterface.Library;

/// <summary>
/// The centre piece of a page: a big title over the shuttle cabin with the character buckled into a seat and other
/// players walking past. Give it a character with <see cref="SetCharacter"/>; <see cref="Release"/> when the page goes
/// away deletes the dolls the cabin spawned.
/// </summary>
public sealed class HoloCharacterStage : BoxContainer
{
    private readonly HologramShuttleCabin _cabin;

    public HoloCharacterStage(string title)
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        VerticalExpand = true;
        SeparationOverride = 2;

        var label = HoloUi.BigTitle(title);
        label.HorizontalAlignment = HAlignment.Center;
        AddChild(label);

        _cabin = new HologramShuttleCabin
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        AddChild(_cabin);
    }

    /// <summary>The doll in the player's seat; null leaves the seat empty.</summary>
    public void SetCharacter(EntityUid? uid)
    {
        _cabin.SetSeated(uid);
    }

    /// <summary>Respawns the walkers from the latest lobby snapshot.</summary>
    public void Refresh()
    {
        _cabin.Refresh();
    }

    public void Release()
    {
        _cabin.SetSeated(null);
        _cabin.ReleaseDolls();
    }
}
