// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.TheCircle.Mor;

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

    /// <summary>Health restored each second at the edge of critical state.</summary>
    [DataField]
    public float MaxRegen = 5f;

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
[RegisterComponent]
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

    [DataField]
    public float Range = 8f;

    [DataField]
    public float Speed = 15f;

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("NecroScreams");

    [DataField]
    public SoundSpecifier HitSound = new SoundPathSpecifier("/Audio/Effects/hit_kick.ogg");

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

public sealed partial class MorChargeActionEvent : InstantActionEvent;
