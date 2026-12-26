// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Humanoid;
using Robust.Shared.Map;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.Prototypes;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.StepTrigger.Components;
using Robust.Shared.Prototypes;
using System.Numerics;

namespace Content.Server.DeadSpace.Vampire;

[RegisterComponent]
public sealed partial class VampireRuleComponent : Component
{
    public EntityUid Station;
    [DataField] public bool ClanWar;
    [DataField] public bool ManualAssignment;
    public readonly Dictionary<VampireClan, EntityUid> Elders = new();
    public readonly Dictionary<VampireClan, float> BloodOfFallen = new();
    public readonly HashSet<EntityUid> Participants = new();
    public readonly Dictionary<int, EntityUid> SpawnPoints = new();
    public EntityUid? SelectedSpawnPoint;
    public EntityUid? Coffin;
}

[RegisterComponent]
public sealed partial class VampireSpawnPointComponent : Component
{
    public EntityUid Rule;
    public int Number;
}

[RegisterComponent]
public sealed partial class VampireComponent : Component
{
    public EntityUid? ReturnSigil;
    [DataField] public VampireClan Clan;
    [DataField] public float Blood = 35;
    public bool MidroundElder;
    public float PowerMultiplier => MidroundElder ? 1.5f : 1f;
    public int BloodCapacity
    {
        get
        {
            var capacity = ScaleWhole(Profile.Capacity);
            return MasqueradeBroken ? (int) MathF.Round(capacity * 0.8f) : capacity;
        }
    }
    public int ScaleWhole(float value) => (int) MathF.Round(value * PowerMultiplier, MidpointRounding.AwayFromZero);
    public EntityUid? ClanWar;
    public VampireClanPrototype Profile = default!;
    public readonly HashSet<EntityUid> Witnesses = new();
    public bool MasqueradeBroken;
    public EntityUid? Coffin;
    public EntityUid? Feed;
    public EntityUid? Codex;
    public TimeSpan HolyWaterUntil;
    public TimeSpan NextHolyWaterScream;
    public TimeSpan? HolyBlurUntil;
    public TimeSpan NextWeaknessTick;
    public TimeSpan NextThirstWarning;
    public EntityUid? RestCoffin;
    public int Insight;
    public int OrganTrophies;
    public TimeSpan BloodArmorUntil;
    public bool EmpoweredRest;
    public bool Honk;
    public EntityUid? Familiar;
    public EntityUid? FamiliarControl;
    public FixedPoint2 HumanBloodDrunk;
    public readonly Dictionary<ProtoId<SatiationTypePrototype>, (Satiation Need, float Value)> FormerSatiation = new();
    public bool AddedRespirationImmunity;
    public EntityUid? LastFedTarget;
    public TimeSpan BindingExpires;
    public readonly Dictionary<EntityUid, int> DonorInsight = new();
    public readonly Dictionary<ProtoId<VampireLessonPrototype>, EntityUid?> Learned = new();
    public readonly HashSet<EntityUid> BoundMinds = new();
    public readonly HashSet<EntityUid> BoundBodies = new();
    public readonly HashSet<EntityUid> EmbracedMinds = new();
    public readonly HashSet<EntityUid> DevouredMinds = new();
    public EntityUid? CommuneReply;
    public TimeSpan? BloodBondPulse;
    public TimeSpan? EternalDarknessPulse;
    public TimeSpan ClanProgressDue;
    public (int Thralls, int Followers, int PersonalThralls) DisplayedClanProgress;
    public EntityUid? Sire;
    public EntityUid? ClanFounder;
    public TimeSpan EmbraceRecoveryUntil;
    public bool Fledgling;
    public TimeSpan? HasteUntil;
    public float Haste = 1;
    public TimeSpan? EmergeAt;
    public TimeSpan? UncloakAt;
    public ProtectedFromStepTriggersComponent? ObfuscateProtection;
    public TimeSpan? FrenzyUntil;
    public TimeSpan BloodDue;
    public TimeSpan RestAvailable;
    public TimeSpan? RestEnds;
    public TimeSpan RestPulse;
    public TimeSpan ShadowCheckAt;
    public bool InShadow;
    public readonly List<EntityUid> ActiveWards = new();
    public EntityUid? DominatedTarget;
    public bool DominationViaFamiliar;
    public TimeSpan DominationEnds;
    public EntityUid? BrandedTarget;
    public TimeSpan BrandExpires;
}

[RegisterComponent]
public sealed partial class VampireThrallComponent : Component
{
    public EntityUid Sire;
    public EntityUid? Mind;
    public EntityUid? CommuneReply;
}

[RegisterComponent]
public sealed partial class VampireFamiliarComponent : Component
{
    public EntityUid Master;
    public EntityUid? PilotMind;
    public EntityUid? ReleaseAction;
    public float? LifetimeBeforeDeath;
}

[RegisterComponent]
public sealed partial class VampireRiteObjectiveComponent : Component
{
    [DataField] public VampireRite Rite;
    [DataField] public int Count = 1;
}

[RegisterComponent]
public sealed partial class VampireHavenComponent : Component
{
    public bool Disguised;
    public EntityUid? Master;
}

[RegisterComponent]
public sealed partial class VampireWardComponent : Component
{
    public EntityUid? Caster;
    public TimeSpan ArmsAt;
    public float KnockdownSeconds = 2.5f;
    public float BurstRadius;
}

[RegisterComponent]
public sealed partial class VampireMasqueradeObjectiveComponent : Component;

[RegisterComponent]
public sealed partial class VampireFlightEffectComponent : Component
{
    public Vector2 Velocity;
    public float Age;
}

[RegisterComponent]
public sealed partial class VampireCoffinObjectiveComponent : Component;

[RegisterComponent]
public sealed partial class VampireClanWarObjectiveComponent : Component;

[RegisterComponent]
public sealed partial class VampireTakeoverObjectiveComponent : Component
{
    [DataField] public bool Command;
    [DataField] public int Required = 4;
}

[RegisterComponent]
public sealed partial class NosferatuAppearanceComponent : Component
{
    public Color Skin;
    public CustomBaseLayerInfo? Head;
    public HumanoidVisualLayers[] NewlyHidden = [];
}

[RegisterComponent]
public sealed partial class VampireDevouredComponent : Component;

[RegisterComponent]
public sealed partial class VampireLoyaltyObjectiveComponent : Component;

[RegisterComponent]
public sealed partial class VampireClawsComponent : Component
{
    public EntityUid OwnerVampire;
}

[RegisterComponent]
public sealed partial class VampireHuntFormComponent : Component
{
    public EntityUid Vampire;
    public int Leaps;
    public TimeSpan NextLeap;
    public EntityUid? LandingTarget;
    public readonly HashSet<EntityUid> Hit = new();
}

[RegisterComponent]
public sealed partial class VampireDecoyComponent : Component
{
    public Vector2 Direction;
}

[RegisterComponent]
public sealed partial class VampireBloodPackComponent : Component;

[RegisterComponent]
public sealed partial class VampireCursedBloodComponent : Component
{
    public EntityUid Caster;
    public TimeSpan EndsAt;
    public float Power;
    public bool Triggered;
}

[RegisterComponent]
public sealed partial class VampireReturnSigilComponent : Component
{
    public EntityUid Caster;
    public EntityUid Action;
}

[RegisterComponent]
public sealed partial class VampireRamPayloadComponent : Component
{
    public EntityUid Caster;
    public float Impact;
    public bool Spent;
}

[RegisterComponent]
public sealed partial class VampireBloodChallengeComponent : Component
{
    public EntityUid Caster;
    public TimeSpan EndsAt;
    public float Multiplier;
}

[RegisterComponent]
public sealed partial class VampireDreadFlightComponent : Component
{
    public EntityUid Caster;
    public TimeSpan EndsAt;
    public float Speed;
    public bool Moving;
}

[RegisterComponent]
public sealed partial class VampireVeiledReflexComponent : Component
{
    public TimeSpan EndsAt;
    public int Evasions;
}
