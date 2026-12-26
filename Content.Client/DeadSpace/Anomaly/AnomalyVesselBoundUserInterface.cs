// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Anomaly;
using Content.Shared.Research.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Anomaly;

[UsedImplicitly]
public sealed class AnomalyVesselBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private AnomalyVesselWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<AnomalyVesselWindow>();
        _window.OnMatch += (particle, effect) => SendMessage(new AnomalyVesselMatchMessage(particle, effect));
        _window.OnExtract += () => SendMessage(new AnomalyVesselExtractMessage());
        _window.OnServer += () => SendMessage(new ConsoleServerSelectionMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is AnomalyVesselBuiState cast)
            _window?.SetState(cast.HasAnomaly, cast.Matches);
    }
}
