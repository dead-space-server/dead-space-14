// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>
/// Liquid plasma: whoever steps in catches fire. On Tau Volantis it is the violet plasma fire, elsewhere the ordinary one.
/// </summary>
[RegisterComponent, Access(typeof(LavalandPlasmaFireSystem))]
public sealed partial class LavalandPlasmaIgniterComponent : Component
{
    /// <summary>Stacks for whoever is not burning yet.</summary>
    [DataField]
    public float Stacks = 3.75f;

    /// <summary>Stacks added to whoever already burns.</summary>
    [DataField]
    public float StacksOnExisting = 0.75f;
}
