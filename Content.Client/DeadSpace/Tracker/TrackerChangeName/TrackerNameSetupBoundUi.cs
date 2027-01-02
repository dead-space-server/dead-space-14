using Content.Shared.DeadSpace.Tracker;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Tracker.TrackerChangeName;

public sealed class TrackerNameSetupBoundUi : BoundUserInterface
{
    [ViewVariables]
    private TrackerNameSetupWindow? _window;

    public TrackerNameSetupBoundUi(EntityUid component, Enum uiKey) : base(component, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<TrackerNameSetupWindow>();

        _window.OnNameConfirm += SendDeviceName;
    }

    private void SendDeviceName(string name)
    {
        SendMessage(new TrackerSetupSetName(name));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_window == null || state is not TrackerNameSetupState cast)
        {
            return;
        }

        _window.UpdateState(cast.Name);
    }
}
