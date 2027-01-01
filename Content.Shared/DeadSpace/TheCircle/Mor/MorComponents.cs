// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.TheCircle.Mor;

public enum MorVisualLayers : byte
{
    /// <summary>The body once more, above the bag.</summary>
    OverBag,
}

/// <summary>
/// The Circle's lone necromorph. The closer to death, the faster it strikes and heals; living fighters and slaves
/// of the Circle nearby take that strength away, necromorphs do not.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MorComponent : Component
{
    /// <summary>Attack speed added at the edge of critical state: 1 means twice as fast.</summary>
    [DataField]
    public float MaxAttackRateBonus = 1f;

    /// <summary>Health restored each second while unhurt.</summary>
    [DataField]
    public float MinRegen = 0.5f;

    /// <summary>What <see cref="MinRegen"/> grows to with wounds, not counting <see cref="FastRegen"/>.</summary>
    [DataField]
    public float MaxRegen = 5f;

    /// <summary>Below this share of health its flesh knits much faster.</summary>
    [DataField]
    public float FastRegenShare = 0.35f;

    /// <summary>
    /// Health restored each second at the edge of critical state. 90 holds three Lecters that hit half the time,
    /// five of them still bring it down.
    /// </summary>
    [DataField]
    public float FastRegen = 90f;

    /// <summary>Share of healing that works when it comes from anything but its own flesh.</summary>
    [DataField]
    public float OutsideHealing = 0.25f;

    [DataField]
    public float AllyRange = 7f;

    /// <summary>How many allies nearby bring it to <see cref="CrowdedPower"/>.</summary>
    [DataField]
    public int AlliesToWeaken = 4;

    /// <summary>Attack speed and leap damage multiplier left when crowded by allies.</summary>
    [DataField]
    public float CrowdedPower = 0.4f;

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>Current attack speed multiplier, recounted by the server.</summary>
    [ViewVariables, AutoNetworkedField]
    public float AttackRate = 1f;

    /// <summary>1 when alone, 0 when crowded by allies.</summary>
    [ViewVariables]
    public float Solitude = 1f;

    [ViewVariables]
    public TimeSpan NextUpdate;
}

/// <summary>Leaps onto a chosen enemy, paying with a share of the health it has left.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MorLeapComponent : Component
{
    [DataField]
    public EntProtoId Action = "ActionMorLeap";

    [DataField]
    public EntityUid? ActionEntity;

    [DataField]
    public DamageSpecifier Damage = new() { DamageDict = { ["Slash"] = 68 } };

    /// <summary>The leap never deals less than this share of <see cref="Damage"/> because of its own wounds.</summary>
    [DataField]
    public float MinDamageShare = 0.3f;

    /// <summary>Share of the remaining health spent on every leap.</summary>
    [DataField]
    public float HealthCost = 0.2f;

    [DataField]
    public ProtoId<DamageTypePrototype> CostType = "Cellular";

    [DataField, AutoNetworkedField]
    public float Range = 8f;

    [DataField, AutoNetworkedField]
    public float Speed = 12f;

    /// <summary>A short leap is slowed down to last at least this many seconds, or it looks like a teleport.</summary>
    [DataField, AutoNetworkedField]
    public float MinFlightTime = 0.25f;

    /// <summary>Closer than this there is no room to be thrown: the leap connects at once.</summary>
    [DataField, AutoNetworkedField]
    public float PointBlank = 1f;

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("NecroScreams");

    [DataField]
    public SoundSpecifier HitSound = new SoundCollectionSpecifier("splinter-blade-attack");

    [DataField]
    public EntProtoId Particle = "EffectMorBlood";

    /// <summary>Particles thrown out at the start of the leap and by its blow.</summary>
    [DataField]
    public int BurstParticles = 10;

    [DataField]
    public TimeSpan ParticleInterval = TimeSpan.FromSeconds(0.04);

    [ViewVariables]
    public TimeSpan NextParticle;

    [ViewVariables]
    public bool Flying;

    [ViewVariables]
    public EntityUid? Target;

    /// <summary>Share of <see cref="Damage"/> the current leap deals.</summary>
    [ViewVariables]
    public float HitShare = 1f;
}

/// <summary>Runs forward carrying everyone in the way until stopped or until it hits a wall.</summary>
[RegisterComponent]
public sealed partial class MorChargeComponent : Component
{
    [DataField]
    public EntProtoId Action = "ActionMorCharge";

    [DataField]
    public EntityUid? ActionEntity;

    [DataField]
    public float Speed = 11f;

    [DataField]
    public float CatchRange = 1f;

    [DataField]
    public TimeSpan MaxDuration = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(20);

    /// <summary>Dealt to everyone crushed against a wall.</summary>
    [DataField]
    public DamageSpecifier CrushDamage = new() { DamageDict = { ["Blunt"] = 30 } };

    [DataField]
    public int VictimFractures = 2;

    [DataField]
    public int SelfFractures = 1;

    [DataField]
    public TimeSpan StunTime = TimeSpan.FromSeconds(1);

    /// <summary>How long a crushed victim stays on the floor.</summary>
    [DataField]
    public TimeSpan KnockdownTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan SlowTime = TimeSpan.FromSeconds(5);

    [DataField]
    public float SlowModifier = 0.5f;

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("NecroScreams");

    [DataField]
    public SoundSpecifier CrashSound = new SoundPathSpecifier("/Audio/_DeadSpace/Necromorfs/bone.ogg");

    /// <summary>Left behind while running.</summary>
    [DataField]
    public EntProtoId Particle = "EffectMorDust";

    /// <summary>Thrown out by the blow against a wall.</summary>
    [DataField]
    public EntProtoId CrashParticle = "EffectMorDebris";

    /// <summary>Thrown out of whoever is caught on the run or crushed.</summary>
    [DataField]
    public EntProtoId HitParticle = "EffectMorBlood";

    [DataField]
    public int BurstParticles = 10;

    [DataField]
    public TimeSpan ParticleInterval = TimeSpan.FromSeconds(0.08);

    [ViewVariables]
    public TimeSpan NextParticle;

    [ViewVariables]
    public TimeSpan? EndsAt;

    [ViewVariables]
    public Vector2 Direction;

    /// <summary>Set once somebody was crushed against a wall, so the charger itself is spared.</summary>
    [ViewVariables]
    public bool Crushed;

    [ViewVariables]
    public HashSet<EntityUid> Carried = new();
}

public sealed partial class MorLeapActionEvent : EntityTargetActionEvent;

/// <summary>Raised on the leaper right before it takes off.</summary>
[ByRefEvent]
public readonly record struct MorLeapStartedEvent(EntityUid Target, bool PointBlank);

public sealed partial class MorChargeActionEvent : InstantActionEvent;

/// <summary>Throws particles out to all sides. Every client makes its own, so a lag cannot eat their short life.</summary>
[Serializable, NetSerializable]
public sealed class MorParticlesEvent(NetCoordinates coordinates, EntProtoId particle, int count, float spread) : EntityEventArgs
{
    public readonly NetCoordinates Coordinates = coordinates;
    public readonly EntProtoId Particle = particle;
    public readonly int Count = count;

    /// <summary>How far they fly, in tiles.</summary>
    public readonly float Spread = spread;
}
