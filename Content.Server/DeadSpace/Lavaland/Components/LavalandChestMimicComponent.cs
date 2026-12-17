// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.EntityTable;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>A chest that, when it is a reward, may come with a mimic beside it (see LavalandChestMimicSystem.SpawnReward).</summary>
[RegisterComponent]
public sealed partial class LavalandMimicableChestComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Mimic;

    [DataField]
    public float Chance = 0.05f;
}

/// <summary>
/// A necropolis chest that is not one. Whoever tries to open it gets bitten in the leg, and it runs away with the
/// loot, leaping over lava. Killed, it spills the loot; out of everyone's sight for long enough, it is gone.
/// </summary>
[RegisterComponent]
public sealed partial class LavalandChestMimicComponent : Component
{
    /// <summary>What it spills when killed.</summary>
    [DataField(required: true)]
    public ProtoId<EntityTablePrototype> Loot;

    [DataField(required: true)]
    public DamageSpecifier BiteDamage = new();

    [DataField]
    public SoundSpecifier BiteSound = new SoundPathSpecifier("/Audio/Effects/bite.ogg");

    /// <summary>The bitten leg gives way for a while.</summary>
    [DataField]
    public EntProtoId BiteSlowEffect = "LavalandChestMimicBiteStatusEffect";

    [DataField]
    public TimeSpan BiteSlowTime = TimeSpan.FromSeconds(2);

    [DataField]
    public float BiteSlowMultiplier = 0.5f;

    /// <summary>How long it stands baring its teeth before it runs.</summary>
    [DataField]
    public TimeSpan OpenTime = TimeSpan.FromSeconds(1.1);

    /// <summary>Its speed when it starts running, and the least while the chase is close.</summary>
    [DataField]
    public float BaseSpeed = 4f;

    [DataField]
    public float MaxSpeed = 5.5f;

    /// <summary>It slows down to this once the chaser has fallen behind, to let them catch up.</summary>
    [DataField]
    public float SlowSpeed = 3f;

    /// <summary>How much faster than the chaser it tries to be.</summary>
    [DataField]
    public float SpeedLead = 0.3f;

    /// <summary>Speed gained or lost per second.</summary>
    [DataField]
    public float SpeedChange = 0.4f;

    /// <summary>The chaser farther than this: it slows down, until they are within <see cref="CaughtUpRange"/>.</summary>
    [DataField]
    public float FarRange = 7f;

    [DataField]
    public float CaughtUpRange = 3f;

    [DataField]
    public TimeSpan JumpWindup = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan JumpCooldown = TimeSpan.FromSeconds(8);

    /// <summary>The longest leap, in tiles.</summary>
    [DataField]
    public int JumpRange = 8;

    [DataField]
    public float JumpSpeed = 11f;

    /// <summary>How long it takes to gnaw through one tile of rock in its way.</summary>
    [DataField]
    public TimeSpan GnawTime = TimeSpan.FromSeconds(0.2);

    [DataField]
    public EntProtoId SnowEffect = "LavalandSnowPuff";

    [DataField]
    public TimeSpan SnowInterval = TimeSpan.FromSeconds(0.3);

    /// <summary>Out of every player's sight for this long, it is gone with the loot.</summary>
    [DataField]
    public TimeSpan VanishTime = TimeSpan.FromSeconds(15);

    /// <summary>Half of a player's screen, in tiles.</summary>
    [DataField]
    public Vector2 ScreenHalfSize = new(11f, 8f);

    [ViewVariables]
    public LavalandChestMimicState State = LavalandChestMimicState.Sleep;

    /// <summary>Who woke it: they are told when it gets away.</summary>
    [ViewVariables]
    public EntityUid? Victim;

    /// <summary>Who it runs from now.</summary>
    [ViewVariables]
    public EntityUid? Threat;

    [ViewVariables]
    public bool Slowed;

    [ViewVariables]
    public float Speed;

    [ViewVariables]
    public Vector2 Heading;

    [ViewVariables]
    public Vector2 Leap;

    public TimeSpan StateUntil;
    public TimeSpan NextGnaw;
    public TimeSpan NextJump;
    public TimeSpan NextSnow;
    public TimeSpan NextThink;
    public TimeSpan LastSeen;
}
