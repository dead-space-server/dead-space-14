// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Stylesheets;
using Content.Client.DeadSpace.UserInterface.Hologram.Lobby;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.UserInterface.Library;

/// <summary>A character portrait in a projected frame, the name and a caption (the job) under it.</summary>
public sealed class HoloPortraitCard : BoxContainer
{
    private readonly HologramLobbyPortrait _portrait = new();
    private readonly Label _name = HoloUi.CenteredLine(HologramLobbyStyleClass.CharacterName);
    private readonly Label _caption = HoloUi.CenteredLine(HologramLobbyStyleClass.Caption);

    public HoloPortraitCard()
    {
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 4;
        MinWidth = 180;
        MaxWidth = 200;

        AddChild(new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.Inset, HologramLobbyStyleClass.Inset },
            HorizontalAlignment = HAlignment.Center,
            Children = { _portrait },
        });
        AddChild(_name);
        AddChild(_caption);
    }

    public void SetEntity(EntityUid? uid)
    {
        _portrait.SetEntity(uid);
    }

    public void SetText(string name, string caption)
    {
        _name.Text = name;
        _caption.Text = caption.ToUpperInvariant();
    }
}
