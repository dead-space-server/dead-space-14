// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Maps;
using Content.Shared.Polymorph;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>Mayhem in a bottle: everyone humanoid nearby gets a stuck weapon, a healing rush and a murderous frenzy.</summary>
[RegisterComponent]
public sealed partial class LavalandMayhemBottleComponent : Component
{
    [DataField]
    public float Range = 7f;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(2);

    [DataField]
    public EntProtoId Weapon = "Chainsaw";

    [DataField]
    public ProtoId<ReagentPrototype>? Reagent = "Omnizine";

    [DataField]
    public FixedPoint2 ReagentAmount = 25;

    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public EntProtoId Objective = "LavalandMayhemObjective";
}

/// <summary>A creature in a mayhem frenzy.</summary>
[RegisterComponent]
public sealed partial class LavalandMayhemAffectedComponent : Component
{
    [ViewVariables]
    public EntityUid? Weapon;

    /// <summary>The mind given the order to rip and tear.</summary>
    [ViewVariables]
    public EntityUid? Mind;

    public TimeSpan EndsAt;
}

/// <summary>Rip and tear: an order of the frenzy itself, done as long as it lasts.</summary>
[RegisterComponent]
public sealed partial class LavalandMayhemObjectiveComponent : Component;

public enum LavalandCrystalEffect : byte
{
    /// <summary>Fires a random projectile away from whoever touched it.</summary>
    Emitter,
    /// <summary>Revives dead humanoids nearby, optionally changing their species and outfit.</summary>
    Revive,
    /// <summary>Reshapes the floor around it into a theme.</summary>
    ThemeWarp,
}

/// <summary>Anomalous crystal from the colossus. Touch it to trigger its effect.</summary>
[RegisterComponent]
public sealed partial class LavalandAnomalousCrystalComponent : Component
{
    [DataField(required: true)]
    public LavalandCrystalEffect Effect;

    /// <summary>Shown only to ghosts and admins.</summary>
    [DataField]
    public LocId? ObserverDescription;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    /// <summary>Charging time between the touch and the effect.</summary>
    [DataField]
    public TimeSpan ChargeTime = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public List<EntProtoId> Projectiles = new();

    [DataField]
    public float ProjectileSpeed = 15f;

    [DataField]
    public float Range = 5f;

    [DataField]
    public ProtoId<SpeciesPrototype>? ReviveSpecies;

    [DataField]
    public ProtoId<StartingGearPrototype>? ReviveGear;

    [DataField]
    public List<ProtoId<ContentTileDefinition>> ThemeTiles = new();

    public TimeSpan NextUse;
    public TimeSpan? FireAt;
    public EntityUid? Activator;
}

/// <summary>Wendigo blood: drink it to gain the power to turn into a beast and back at will.</summary>
[RegisterComponent]
public sealed partial class LavalandShapeshiftBloodComponent : Component
{
    [DataField(required: true)]
    public ProtoId<PolymorphPrototype> Polymorph;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Items/drink.ogg");
}

/// <summary>
/// The beast someone turned into. It is in no faction, so the fauna leaves it be: except those it hits
/// and those that were already after its owner.
/// </summary>
[RegisterComponent]
public sealed partial class LavalandBeastFormComponent : Component;

/// <summary>The colossus' vocal cords: eat them to gain the voice of god.</summary>
[RegisterComponent]
public sealed partial class LavalandVoiceOfGodItemComponent : Component
{
    [DataField]
    public List<LavalandVoiceCommand> Commands = new();

    [DataField]
    public float Range = 7f;

    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>Speaks with the voice of god: keywords in speech command everyone nearby.</summary>
[RegisterComponent]
public sealed partial class LavalandVoiceOfGodComponent : Component
{
    [DataField]
    public List<LavalandVoiceCommand> Commands = new();

    [DataField]
    public float Range = 7f;

    [DataField]
    public SoundSpecifier? Sound;

    public TimeSpan NextCommand;
}

[DataDefinition]
public sealed partial class LavalandVoiceCommand
{
    /// <summary>Lower-case words that trigger the command.</summary>
    [DataField(required: true)]
    public List<string> Words = new();

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan Stun = TimeSpan.Zero;

    [DataField]
    public TimeSpan Knockdown = TimeSpan.Zero;

    [DataField]
    public DamageSpecifier? Damage;

    /// <summary>Throws listeners away from the speaker with this speed (the push horn uses 50).</summary>
    [DataField]
    public float Repel;

    /// <summary>How far (tiles) the listeners are thrown by <see cref="Repel"/>.</summary>
    [DataField]
    public float RepelDistance = 5f;
}

/// <summary>H.E.C.K. suit curse: every now and then whispers to its wearer.</summary>
[RegisterComponent]
public sealed partial class LavalandCursedWhispersComponent : Component
{
    [DataField]
    public List<LocId> Messages = new();

    [DataField]
    public TimeSpan MinInterval = TimeSpan.FromMinutes(1);

    [DataField]
    public TimeSpan MaxInterval = TimeSpan.FromMinutes(4);

    public EntityUid? Wearer;
    public TimeSpan NextWhisper;
}
