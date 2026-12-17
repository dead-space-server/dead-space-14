using Robust.Shared.GameStates;

namespace Content.Shared.Emp;

/// <summary>
/// Protects a battery-powered weapon's ammo from EMP pulses, but the weapon cannot fire for <see cref="DisableDuration"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class EmpBatteryShieldComponent : Component
{
    [DataField]
    public TimeSpan DisableDuration = TimeSpan.FromSeconds(40);

    [DataField]
    public TimeSpan PopupCooldown = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan NextPopup;
}
