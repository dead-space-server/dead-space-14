// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Atmos;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Lavaland.Components;

/// <summary>
/// Kinetic weapons are made for the thin lavaland air (Goob-Station PressureDamageChange):
/// outside of the pressure range their melee hits, projectiles and crusher mark detonations are weaker. On a boss a
/// detonated mark also adds the weapon's own blow. Worn clothing gives its speed modifiers only inside the range.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LavalandPressureDamageComponent : Component
{
    [DataField]
    public float LowerBound = Atmospherics.OneAtmosphere * 0.2f;

    [DataField]
    public float UpperBound = Atmospherics.OneAtmosphere * 0.5f;

    /// <summary>Damage multiplier outside of the range (on the station, in space...).</summary>
    [DataField]
    public float OutOfRangeModifier = 0.5f;

    [DataField]
    public bool ApplyToMelee = true;

    [DataField]
    public bool ApplyToProjectiles = true;

    /// <summary>Worn (boots): speed modifiers given only inside the pressure range.</summary>
    [DataField]
    public float WalkModifier = 1f;

    [DataField]
    public float SprintModifier = 1f;

    [DataField]
    public LocId ExamineText = "lavaland-pressure-damage-examine";

    /// <summary>A mark detonated on megafauna also deals this many of the weapon's blows.</summary>
    [DataField]
    public float BossMarkModifier = 1.5f;

    /// <summary>The same for the lesser bosses: the mad miner, the legion and the elites.</summary>
    [DataField]
    public float MinibossMarkModifier = 1f;

    /// <summary>
    /// Out of the pressure range when the server last looked. The client predicts melee blows with it; the server
    /// keeps it fresh.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool Weakened;

    [ViewVariables]
    public TimeSpan NextPressureCheck;
}
