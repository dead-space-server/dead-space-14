using Content.Shared.DeadSpace.Tracker;

namespace Content.Server.DeadSpace.Tracker.TrackerMonitoring;

[RegisterComponent]
[Access(typeof(TrackerMonitoringSystem))]
public sealed partial class TrackerMonitoringComponent : Component
{
    /// <summary>
    ///     List of all currently connected trackers to this console.
    /// </summary>
    public Dictionary<string, TrackerStatus> ConnectedTrackers = new();

    /// <summary>
    ///     After what time tracker consider to be lost.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float TrackerTimeout = 10f;
}
