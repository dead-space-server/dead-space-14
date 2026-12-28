// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>
/// The shuttle can't be flown by hand and only travels between its station and the mining planet.
/// </summary>
[RegisterComponent, Access(typeof(LavalandShuttleSystem))]
public sealed partial class LavalandShuttleRouteComponent : Component
{
    [ViewVariables]
    public EntityUid Station;
}
