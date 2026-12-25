using Content.Shared.DeadSpace.Tracker;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Tracker.TrackerMonitoring;

public sealed class TrackerMonitoringBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private TrackerMonitoringWindow? _menu;

    public TrackerMonitoringBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        EntityUid? gridUid = null;

        if (EntMan.TryGetComponent<TransformComponent>(Owner, out var xform))
        {
            gridUid = xform.GridUid;
        }

        _menu = this.CreateWindow<TrackerMonitoringWindow>();
        _menu.Set(gridUid);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        switch (state)
        {
            case TrackerMonitoringState st:
                EntMan.TryGetComponent<TransformComponent>(Owner, out var xform);
                _menu?.ShowTrackers(st.Trackers, Owner, xform?.Coordinates);
                break;
        }
    }
}
