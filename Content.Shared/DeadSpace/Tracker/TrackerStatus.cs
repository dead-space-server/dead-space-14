using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Tracker;

[Serializable, NetSerializable]
public sealed class TrackerStatus
{
    public TrackerStatus(NetEntity trackerUid, string name)
    {
        TrackerUid = trackerUid;
        Name = name;
    }

    public bool NeedPing = false;
    public NetEntity TrackerUid;
    public TimeSpan Timestamp;
    public string Name;
    public NetCoordinates? Coordinates;
}

[Serializable, NetSerializable]
public sealed class TrackerSetupSetName : BoundUserInterfaceMessage
{
    public string Name { get; }

    public TrackerSetupSetName(string name)
    {
        Name = name;
    }
}