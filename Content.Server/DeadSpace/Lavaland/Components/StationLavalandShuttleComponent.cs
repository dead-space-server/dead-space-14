// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>
/// Spawns a small shuttle docked to the station that only flies to the mining planet and back.
/// </summary>
[RegisterComponent, Access(typeof(LavalandShuttleSystem))]
public sealed partial class StationLavalandShuttleComponent : Component
{
    [DataField(required: true)]
    public ResPath Path;

    /// <summary>
    /// When the map has no dedicated dock, ordinary docks closer than this to the evacuation and arrivals docks
    /// are used only as a last resort.
    /// </summary>
    [DataField]
    public float ReservedDockClearance = 20f;

    [ViewVariables]
    public EntityUid? Shuttle;
}
