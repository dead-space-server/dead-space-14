// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Alert;
using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Lavaland.Components;

/// <summary>
/// The violet plasma fire of Tau Volantis. It clings to whoever steps into the liquid plasma or is caught by the fire of
/// the plasma drake and its whelps, and burns with no air at all. Water poured over oneself puts it out, and so do two
/// full turns on the spot in combat mode.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class LavalandPlasmaFireComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Stacks;

    [DataField]
    public float MaxStacks = 10f;

    /// <summary>Damage per stack, dealt every <see cref="Interval"/>.</summary>
    [DataField]
    public DamageSpecifier Damage = new() { DamageDict = { ["Heat"] = 1 } };

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>Stacks it loses by itself every <see cref="Interval"/>.</summary>
    [DataField]
    public float Fade = 0.1f;

    /// <summary>This many units of water poured over oneself put out a full fire.</summary>
    [DataField]
    public float WaterToExtinguish = 15f;

    /// <summary>Full turns on the spot in combat mode that put out any fire.</summary>
    [DataField]
    public float SpinsToExtinguish = 2f;

    /// <summary>The turns must follow each other no slower than this.</summary>
    [DataField]
    public TimeSpan SpinGap = TimeSpan.FromSeconds(1);

    [DataField]
    public ProtoId<AlertPrototype> Alert = "LavalandPlasmaFire";

    [ViewVariables]
    public TimeSpan NextTick;

    /// <summary>Signed sum of the turns in a row, in radians.</summary>
    [ViewVariables]
    public double SpinAngle;

    [ViewVariables]
    public TimeSpan LastSpinStep;
}
