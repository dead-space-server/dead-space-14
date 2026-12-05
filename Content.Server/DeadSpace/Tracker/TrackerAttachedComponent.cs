using Robust.Shared.Containers;

namespace Content.Server.DeadSpace.Tracker;

[RegisterComponent]
public sealed partial class TrackerAttachedComponent : Component
{
    [ViewVariables(VVAccess.ReadOnly)]
    public Container TrackerContainer = default!;
}