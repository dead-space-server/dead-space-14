// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Hands.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Surgery;

[RegisterComponent]
public sealed partial class SurgerySupportComponent : Component
{
    public LimbOrganMask Connected;
    public EntityUid? Ventilator;
    public bool Oxygenated;
    public LimbOrganMask Supported => Oxygenated ? Connected | LimbOrganMask.Lungs : Connected;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SurgerySupportHoseComponent : Component
{
    [AutoNetworkedField] public EntityUid Target;
    [AutoNetworkedField] public LimbOrganMask Organ;
    [AutoNetworkedField] public bool Connected;
    [AutoNetworkedField] public bool Portable;
    [AutoNetworkedField] public HandLocation Hand;
}

[Serializable, NetSerializable]
public enum SurgerySupportVisuals : byte
{
    Display,
    Reserve,
    Secondary,
}
