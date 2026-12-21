// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Alert;
using Content.Shared.Damage;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.Lavaland;

/// <summary>
/// How a plasma fire (<see cref="Components.LavalandPlasmaFireComponent"/>) burns, goes out and looks.
/// </summary>
[Prototype]
public sealed partial class LavalandPlasmaFirePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public float MaxStacks = 10f;

    /// <summary>Damage per stack, dealt every <see cref="Interval"/>.</summary>
    [DataField]
    public DamageSpecifier Damage = new() { DamageDict = { ["Heat"] = 1 } };

    /// <summary>Heat (joules) per stack given to the body every <see cref="Interval"/>. The ordinary fire gives 12500.</summary>
    [DataField]
    public float HeatPerStack = 12500f;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>Stacks it loses by itself every <see cref="Interval"/>.</summary>
    [DataField]
    public float Fade = 0.1f;

    /// <summary>This many units of water poured over oneself put out a full fire.</summary>
    [DataField]
    public float WaterToExtinguish = 15f;

    /// <summary>Full turns on the spot that put out any fire.</summary>
    [DataField]
    public float SpinsToExtinguish = 2f;

    /// <summary>The turns must follow each other no slower than this.</summary>
    [DataField]
    public TimeSpan SpinGap = TimeSpan.FromSeconds(1);

    /// <summary>Turning faster than this (turns per second) counts as this: a flick of the mouse is no rolling. 0: no limit.</summary>
    [DataField]
    public float MaxSpinsPerSecond = 1f;

    [DataField]
    public bool SpinRequiresCombatMode = true;

    /// <summary>Only turns made lying on the ground count: a little turn while walking puts out nothing.</summary>
    [DataField]
    public bool SpinRequiresLying = true;

    [DataField]
    public ProtoId<AlertPrototype> Alert = "LavalandPlasmaFire";

    /// <summary>Shader prototype of the flame drawn over the burning mob (client-only prototypes, hence a string).</summary>
    [DataField]
    public string? Shader;

    /// <summary>Tint of the flame, applied after <see cref="Shader"/>.</summary>
    [DataField]
    public Color Color = Color.White;

    /// <summary>Flame sprite for mobs that have no fire visuals of their own.</summary>
    [DataField]
    public ResPath Rsi = new("Mobs/Effects/onfire.rsi");

    [DataField]
    public string State = "Generic_mob_burning";

    [DataField]
    public Color LightColor = Color.FromHex("#c070ff");

    [DataField]
    public float LightRadius = 1.5f;

    [DataField]
    public float LightRadiusPerStack = 0.3f;

    [DataField]
    public float LightMaxRadius = 4f;

    [DataField]
    public float LightEnergy = 1f;

    [DataField]
    public float LightEnergyPerStack = 0.5f;

    [DataField]
    public float LightMaxEnergy = 5f;
}
