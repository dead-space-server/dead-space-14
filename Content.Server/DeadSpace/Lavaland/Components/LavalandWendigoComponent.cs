// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>
/// The wendigo: every step of it shakes the ground and throws those next to it, it slams the ground, jumps around its
/// prey, or goes to the middle of the arena, screams and fills it with curving shockwaves. Faster below half health.
/// </summary>
[RegisterComponent]
public sealed partial class LavalandWendigoComponent : Component
{
    /// <summary>Between two attacks; the shockwaves from the middle have their own, counted from their end.</summary>
    [DataField]
    public TimeSpan AttackCooldown = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan ShockwaveCooldown = TimeSpan.FromSeconds(1.5);

    /// <summary>It stands still this long after the shockwaves: the time to strike it.</summary>
    [DataField]
    public TimeSpan ShockwaveRest = TimeSpan.FromSeconds(3);

    /// <summary>Below this share of its health it is enraged.</summary>
    [DataField]
    public float EnrageHealthFraction = 0.5f;

    [DataField]
    public float EnragedSpeedMultiplier = 1.3f;

    /// <summary>How far to each side of the middle of its tile a step reaches: less than a blade does.</summary>
    [DataField]
    public float StompRange = 1.2f;

    [DataField]
    public int SlamRange = 4;

    /// <summary>The slam spreads by a tile this often.</summary>
    [DataField]
    public TimeSpan SlamStep = TimeSpan.FromSeconds(0.3);

    [DataField]
    public DamageSpecifier SlamDamage = new()
    {
        DamageDict = new() { { "Blunt", 20 } },
    };

    [DataField]
    public float ThrowDistance = 10f;

    [DataField]
    public float ThrowSpeed = 14f;

    /// <summary>Those thrown lie on the ground this long.</summary>
    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(1.5);

    /// <summary>The blizzard along the walls bites and throws back towards the middle, this often.</summary>
    [DataField]
    public TimeSpan EdgeInterval = TimeSpan.FromSeconds(0.5);

    [DataField]
    public DamageSpecifier EdgeDamage = new()
    {
        DamageDict = new() { { "Cold", 5 } },
    };

    [DataField]
    public float EdgeThrowDistance = 6f;

    /// <summary>It comes out of nowhere this far from its prey.</summary>
    [DataField]
    public int TeleportRadius = 6;

    /// <summary>Where it comes out of nowhere is marked this long before: a moment to get out of the line of fire.</summary>
    [DataField]
    public TimeSpan TeleportWarning = TimeSpan.FromSeconds(0.5);

    [DataField]
    public EntProtoId TeleportMarker = "LavalandWendigoTeleportMarker";

    /// <summary>From the jump to the middle to the scream, and from the scream to the first shockwave.</summary>
    [DataField]
    public TimeSpan ScreamDelay = TimeSpan.FromSeconds(0.5);

    [DataField]
    public TimeSpan ScreamDuration = TimeSpan.FromSeconds(1);

    [DataField]
    public float ScreamRange = 7f;

    /// <summary>Emote (its animation) those who hear the scream up close play.</summary>
    [DataField]
    public string ScreamEmote = "EmoteShiver";

    /// <summary>Chance for each of them to drop what is in the active hand.</summary>
    [DataField]
    public float ScreamDropChance = 0.1f;

    [DataField]
    public EntProtoId Shockwave = "LavalandWendigoShockwave";

    [DataField]
    public EntProtoId SpiralShockwave = "LavalandWendigoShockwaveSpiral";

    [DataField]
    public EntProtoId StompEffect = "LavalandWendigoStomp";

    [DataField]
    public EntProtoId SlamEffect = "LavalandWendigoSlamDust";

    /// <summary>Tiles per second; the aimed shots and the pinwheel are slower.</summary>
    [DataField]
    public float ShockwaveSpeed = 7f;

    [DataField]
    public float SlowShockwaveSpeed = 5.5f;

    /// <summary>How much the shockwaves turn on their way, degrees per tile.</summary>
    [DataField]
    public float ShockwaveCurve = 6f;

    [DataField]
    public float WaveCurve = 4f;

    [DataField]
    public SoundSpecifier SlamSound = new SoundPathSpecifier("/Audio/_DeadSpace/Lavaland/wendigo_slam.ogg");

    [DataField]
    public SoundSpecifier ScreamSound = new SoundPathSpecifier("/Audio/Effects/demon_dies.ogg");

    [DataField]
    public SoundSpecifier TeleportSound = new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg");

    [ViewVariables]
    public TimeSpan NextAttack;

    /// <summary>It stands still until then.</summary>
    [ViewVariables]
    public TimeSpan RootedUntil;

    [ViewVariables]
    public TimeSpan NextEdge;

    [ViewVariables]
    public TimeSpan? ScreamAt;

    [ViewVariables]
    public LavalandWendigoPendingTeleport? PendingTeleport;

    [ViewVariables]
    public bool Fighting;

    [ViewVariables]
    public bool Rooted;

    [ViewVariables]
    public bool Enraged;

    /// <summary>The tile it stood on: entering another one is a step.</summary>
    [ViewVariables]
    public Vector2i? LastTile;

    [ViewVariables]
    public LavalandWendigoSlam? Slam;

    [ViewVariables]
    public readonly List<LavalandWendigoPendingShot> PendingShots = new();
}

/// <summary>A slam spreading from its middle ring by ring.</summary>
public sealed class LavalandWendigoSlam
{
    public Vector2i Center;
    public int Ring;
    public TimeSpan NextRing;
    public readonly HashSet<EntityUid> Hit = new();
}

/// <summary>A jump to <see cref="Tile"/> next to <see cref="Target"/>, marked on the floor until then.</summary>
public readonly record struct LavalandWendigoPendingTeleport(TimeSpan At, Vector2i Tile, EntityUid Target);

public readonly record struct LavalandWendigoPendingShot(
    TimeSpan FireAt,
    Angle Angle,
    EntProtoId Prototype,
    float Speed,
    float Curve);

/// <summary>A shockwave of the wendigo: flies along a curve.</summary>
[RegisterComponent]
public sealed partial class LavalandWendigoShockwaveComponent : Component
{
    [ViewVariables]
    public EntityUid Boss;

    /// <summary>Radians per second.</summary>
    [ViewVariables]
    public float TurnRate;
}
