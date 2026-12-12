using Content.Shared.Radio;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.DoorAlarm;

[RegisterComponent]
public sealed partial class DoorAlarmComponent : Component
{
    public const string DoorAlarmSlotId = "DoorAlarm";

    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;

    public string? ConnectedServer;

    [DataField]
    public ProtoId<RadioChannelPrototype> RadioChannel = "Security";

    [DataField]
    public TimeSpan NotificationInterval = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan ReInstallInterval = TimeSpan.FromSeconds(100);
}