using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Medical.BloodPacks;

[RegisterComponent, NetworkedComponent]
public sealed partial class DrawableBloodPackStackComponent : Component
{
    [DataField(required: true)]
    public EntProtoId OpenedPack;
}
