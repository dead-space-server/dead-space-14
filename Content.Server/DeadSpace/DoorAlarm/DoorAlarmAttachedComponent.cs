using Robust.Shared.Containers;
namespace Content.Server.DeadSpace.DoorAlarm;

/// <summary>
/// Prevents the holder from attacking with another held weapon.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class DoorAlarmAttachedComponent : Component
{

    [ViewVariables(VVAccess.ReadOnly)]
    public Container DoorAlarmContainer = default!;

    public DoorAlarmComponent? Settings = null;

    public bool ReInstallNeeded = false;

    [DataField]
    [AutoPausedField]
    public TimeSpan NextNotification = TimeSpan.Zero;


    [DataField]
    [AutoPausedField]
    public TimeSpan NextReInstall = TimeSpan.Zero;
}