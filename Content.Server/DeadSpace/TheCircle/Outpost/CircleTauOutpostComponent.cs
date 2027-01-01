// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.TheCircle.Outpost;

/// <summary>
/// A game rule whose loaded grids move to the very edge of Tau Volantis as soon as the planet is ready.
/// Without a planet they stay on the map they were loaded on.
/// </summary>
[RegisterComponent, Access(typeof(CircleTauOutpostSystem))]
public sealed partial class CircleTauOutpostComponent : Component
{
    /// <summary>
    /// Tiles left between the grids and the planet's boundary. A shuttle can only land eight tiles away from it.
    /// </summary>
    [DataField]
    public float EdgeGap = 10f;

    /// <summary>Grids still waiting for the planet.</summary>
    [ViewVariables]
    public List<EntityUid> Waiting = new();

    /// <summary>Grids already standing on the planet.</summary>
    [ViewVariables]
    public List<EntityUid> Moved = new();
}
