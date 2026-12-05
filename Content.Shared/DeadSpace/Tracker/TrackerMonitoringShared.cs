using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Tracker;

[Serializable, NetSerializable]
public enum TrackerMonitoringUIKey
{
    Key
}

[Serializable, NetSerializable]
public sealed class TrackerMonitoringState : BoundUserInterfaceState
{
    public List<TrackerStatus> Trackers;

    public TrackerMonitoringState(List<TrackerStatus> trackers)
    {
        Trackers = trackers;
    }
}
