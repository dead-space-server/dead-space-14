// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Genetics;

[UsedImplicitly]
public sealed class GeneticsBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GeneticsWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GeneticsWindow>();
        _window.Initialize(UiKey.Equals(GeneticsUiKey.Covert));
        _window.Command += SendMessage;

        if (UiKey.Equals(GeneticsUiKey.Covert))
            SendMessage(new GeneticsMessage(0, GeneticsAction.Snapshot));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is GeneticsState lab)
            _window?.UpdateState(lab);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        if (message is GeneticsPrivateStateMessage snapshot)
            _window?.UpdateState(snapshot.State);
    }
}
