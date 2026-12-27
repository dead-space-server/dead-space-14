// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Research;

[UsedImplicitly]
public sealed class ResearchMosaicBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ResearchMosaicWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<ResearchMosaicWindow>();
        _window.OnSubmit += () => SendMessage(new MosaicSubmitMessage());
        _window.OnClear += () => SendMessage(new MosaicClearMessage());
        _window.OnPlaceRequest += (cell, field) => SendMessage(new MosaicPlaceMessage(cell, field));
        _window.OnRemoveRequest += cell => SendMessage(new MosaicRemoveMessage(cell));
        _window.OnCombine += (a, b, amount) => SendMessage(new MosaicCombineMessage(a, b, amount));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is ResearchMosaicBuiState cast)
            _window?.Update(cast);
    }
}
