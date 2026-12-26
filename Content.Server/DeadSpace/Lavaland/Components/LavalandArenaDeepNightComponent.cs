// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Lavaland;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>An arena grid where it is always the deep night: lights and night vision fail as they do then.</summary>
[RegisterComponent]
public sealed partial class LavalandArenaDeepNightComponent : Component
{
    [ViewVariables]
    public LavalandDeepNightConfig Config = new();
}
