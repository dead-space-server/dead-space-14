// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research;
using Content.Shared.Research.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Research;

[UsedImplicitly]
public sealed class ReverseEngineeringBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ReverseEngineeringWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<ReverseEngineeringWindow>();
        _window.OnStart += dismantle => SendMessage(new ReverseEngineeringStartMessage(dismantle));
        _window.OnServer += () => SendMessage(new ConsoleServerSelectionMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is ReverseEngineeringBuiState cast)
            _window?.Update(cast);
    }
}
