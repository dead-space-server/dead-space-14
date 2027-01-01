using Robust.Shared.GameStates;

namespace Content.Shared.Weapons.Misc;

/// <summary>
/// Added to entities tethered by a tethergun.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)] //DS14
public sealed partial class TetheredComponent : Component
{
    [DataField("tetherer"), AutoNetworkedField]
    public EntityUid Tetherer;

    [ViewVariables(VVAccess.ReadWrite), DataField("originalAngularDamping"), AutoNetworkedField]
    public float OriginalAngularDamping;

    //DS14-start
    [ViewVariables(VVAccess.ReadWrite)]
    public Color OriginalColor = Color.White;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool ColorChanged = false;
    //DS14-end
}
