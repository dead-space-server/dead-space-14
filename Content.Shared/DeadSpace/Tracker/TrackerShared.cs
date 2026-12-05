using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Tracker;

[Serializable, NetSerializable]
public enum TrackerNameSetupUIKey
{
    Key
}

[Serializable, NetSerializable]
public sealed class TrackerNameSetupState : BoundUserInterfaceState
{
    public string Name;

    public TrackerNameSetupState(string name)
    {
        Name = name;
    }
}