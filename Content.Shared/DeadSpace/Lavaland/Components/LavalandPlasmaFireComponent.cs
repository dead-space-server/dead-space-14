// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Lavaland.Components;

/// <summary>
/// The violet plasma fire of Tau Volantis. It clings to whoever steps into the liquid plasma or is caught by the fire of
/// the plasma drake and its whelps, and burns with no air at all. Water poured over oneself puts it out, and so do full
/// turns on the spot. How it burns is in <see cref="Fire"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class LavalandPlasmaFireComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Stacks;

    [DataField, AutoNetworkedField]
    public ProtoId<LavalandPlasmaFirePrototype> Fire = "LavalandPlasmaFire";

    [ViewVariables]
    public TimeSpan NextTick;

    /// <summary>Signed sum of the turns in a row, in radians.</summary>
    [ViewVariables]
    public double SpinAngle;

    [ViewVariables]
    public TimeSpan LastSpinStep;
}
