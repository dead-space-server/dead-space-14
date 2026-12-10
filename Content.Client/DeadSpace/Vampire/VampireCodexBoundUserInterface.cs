// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Vampire;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Vampire;

[UsedImplicitly]
public sealed class VampireCodexBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private VampireCodexWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<VampireCodexWindow>();
        _window.Choose += clan => SendMessage(new VampireChooseClanMessage(clan));
        _window.Learn += lesson => SendMessage(new VampireLearnMessage(lesson));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is VampireCodexState codex)
            _window?.Present(codex);
    }
}
