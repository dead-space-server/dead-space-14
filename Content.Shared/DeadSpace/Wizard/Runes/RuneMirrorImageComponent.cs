// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Wizard.Runes;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RuneMirrorImageComponent : Component
{
    [AutoNetworkedField]
    public EntityUid? Source;

    [AutoNetworkedField]
    public bool ShowEquipment;

    public Color? HiddenColor;
}
