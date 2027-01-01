// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.TheCircle.Obelisk;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.TheCircle.Obelisk;

[UsedImplicitly]
public sealed class CircleObeliskBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CircleObeliskWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<CircleObeliskWindow>();
        _window.Craft += recipe => SendMessage(new CircleObeliskCraftMessage(recipe));
        _window.Smelt += resource => SendMessage(new CircleObeliskSmeltMessage(resource));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is CircleObeliskState obelisk)
            _window?.Present(obelisk);
    }
}
