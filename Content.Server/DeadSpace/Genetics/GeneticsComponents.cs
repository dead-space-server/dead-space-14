// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Body.Part;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class PlantGenomeComponent : Component
{
    public Guid Round;
    public uint[] Codes = [];
    public int[] KnownLines = [];
    public PlantProbe? Probe;
    public int MatchedProbes;
}

[RegisterComponent]
public sealed partial class GeneticsWorkbenchComponent : Component
{
    [DataField] public bool Botanical;
    public EntityUid? ChamberEntity;
    public EntityUid? Incubator;
    public GeneticsIncubatorInfo? LastIncubator;
    public EntityUid? BufferedVoice;
    public readonly GeneticLabSession Public = new();
    public readonly GeneticLabSession Covert = new();
    [DataField] public int Syringes = 3;
    [DataField] public int Disks = 1;
    public GeneticSpecimen? LastSpecimen;
    public ForensicSample? FirstSample;
    public ForensicSample? SecondSample;
    public EntityUid? Reconstructor;
    public bool ProjectorOnline;
    public GeneticsMedication LastMedication;
    public EntityUid? Operator;
    public TimeSpan NextComparison;
    public TimeSpan NextPrint;
    public GeneticsVitals? LastVitals;
    public LocId? LastChamberStatus;
    public int Upgrades;
    public int ResonanceCharges;
    public int Revision;
    public (GeneticPulseAimEvent Job, EntityUid Patient, GeneticsMessage Command, DoAfterId? Id)? PendingPulse;
    public TimeSpan PulseCooledAt;
    public int LastPulseHeat;
    public readonly GenomeRecord?[] Records = new GenomeRecord?[3];
    public readonly GenomeRecord?[] CovertRecords = new GenomeRecord?[3];
}

[RegisterComponent]
public sealed partial class GeneticsIncubatorLinkComponent : Component
{
    public EntityUid? Console;
}

[RegisterComponent]
public sealed partial class GeneticsChamberComponent : Component
{
    public const string Slot = "subject";
    public bool Locked;
    public bool Remodeling;
    public EntityUid? Console;
}

public sealed class GeneticLabSession
{
    public GeneticsPulseFeedback? Pulse;
    public EntityUid? Inspected;
    public string? Isolated;
    public LocId Status = "genetics-ready";
}

[RegisterComponent]
public sealed partial class GeneticsResearchComponent : Component
{
    public readonly Dictionary<string, GeneticLineage> Samples = new();
    public readonly Dictionary<string, GenomeRecord> Profiles = new();
    public readonly HashSet<string> Adaptations = new();
    public int RequestNumber;
    public readonly Dictionary<int, GeneticRequest> Requests = new();
    public readonly HashSet<string> Achievements = new();
    public readonly int[] Deliveries = new int[3];
    public string? VenusSample;
    public readonly HashSet<string> RegulatorSources = new();
}

[RegisterComponent]
public sealed partial class GenomeComponent : Component
{
    [DataField] public int Tolerance;
    [DataField] public GeneticLineage Affinity;
    [DataField] public GeneticLineage Sensitivity;

    [DataField] public HashSet<ProtoId<GeneticTraitPrototype>> Active = new();

    [DataField] public Dictionary<ProtoId<GeneticTraitPrototype>, TimeSpan> Latent = new();
    [DataField] public Dictionary<ProtoId<GeneticTraitPrototype>, GeneCircuit> Circuits = new();
    [DataField] public GenomeLineage Lineage;
    [DataField] public string Barcode = string.Empty;
    [DataField] public Guid? SequenceLayoutSeed;
    public GenomeRecord? DormantHumanoid;
    public GeneticInjuries? DormantInjuries;
    public readonly HashSet<(BodyPartType Type, BodyPartSymmetry Side)> MissingParts = new();
    public GenomeRecord? StoredMimicGenome;
    public string? MimicRoot;
    public string? MimicPhase;
    public bool MorphogenicConversion;
    public byte FormVariant;
    public bool NativeLociInitialized;
    public TimeSpan BufferUntil;
    public TimeSpan NextOverloadRoll;
    public TimeSpan? ConversionAt;
    public bool InfectorRupture;

    public Guid Recipient = Guid.NewGuid();
    public readonly Dictionary<ProtoId<GeneticTraitPrototype>, TimeSpan> Temporary = new();
    public (string Prototype, string Name)? AnimalIdentity;
    public readonly List<(TimeSpan Time, ProtoId<GeneticTraitPrototype> Gene)> Trials = new();
    public HashSet<ProtoId<GeneticTraitPrototype>> Conflict = new();
    public TimeSpan? ConflictSince;
    public TimeSpan NextConflictDamage;
    public readonly HashSet<ProtoId<GeneticTraitPrototype>> GraftTraits = new();
    public bool HasGraft;
    public bool Modified;
    public bool OnStone;
    public Color? TerrainColor;
    public Robust.Shared.Map.MapCoordinates? LastPosition;
    public bool WasMoving;
    public TimeSpan DashUntil;
    public TimeSpan DashReady;
    public bool Dashing;
    public readonly Dictionary<ProtoId<GeneticTraitPrototype>, GeneticExposureHistory> Boosts = new();
    public TimeSpan ReliefUntil;
    public TimeSpan ClarityUntil;
    public TimeSpan NextWithdrawal;
    public float WithdrawalBlur;
    public int TissueAge;
    public int Generation;
    public int Drift;
    public ThermalHistory? Climate;
    public readonly Dictionary<string, EntityUid> Traces = new();
    public readonly HashSet<string> Identified = new();
    public TimeSpan? LumenUntil;
    public bool LowLumen;
    public readonly List<ProtoId<GeneticTraitPrototype>> PrimaryAdvantages = new();
    public readonly List<ProtoId<GeneticTraitPrototype>> Suppressed = new();
    public TimeSpan? Stopwatch;
    public Color? Expression;
    public TimeSpan ExpressionEnds;
    public TimeSpan NextOrganShift;
    public TimeSpan NextReaction;
    public TimeSpan NextTic;
    public TimeSpan NextEcho;
    public TimeSpan ForgetUntil;
    public string? Forgotten;
    public EntityUid? Pocket;
    public readonly HashSet<ProtoId<GeneticTraitPrototype>> InheritedConditions = new();
    public int Load;
    public Vector2 MetabolicDemand = Vector2.One;
    public TimeSpan NextReflexHonk;
    public readonly Dictionary<ProtoId<GeneticTraitPrototype>, TimeSpan> ExpressionUntil = new();
    public readonly HashSet<ProtoId<GeneticTraitPrototype>> Phenotypes = new();
    public readonly HashSet<ProtoId<GeneticTraitPrototype>> ObservedCircuits = new();
    public readonly Dictionary<ProtoId<GeneticTraitPrototype>, EntityUid> SwitchActions = new();
    public bool EnvironmentalSwitches;
    public TimeSpan NextEnvironment;
    public string? RogueHand;
    public TimeSpan NextGlare;
    public TimeSpan NextPulse;
    public float Regrowth;
    public float BurnRegrowth;
    public float OrganRegrowth;
    public int Strain;
    public EntityUid? Light;
    public readonly Dictionary<EntProtoId, EntityUid?> Actions = new();
    public readonly Dictionary<EntProtoId, EntityUid> Auras = new();
    public readonly Dictionary<string, IComponent> ManifestComponents = new();
    [DataField] public GenomeAnatomy? AnatomyProgram;
    public readonly Dictionary<(BodyPartType Type, int Index), EntityUid> ExtraParts = new();
    public readonly Dictionary<EntityUid, (EntityUid Parent, string Slot, BodyPartType Type)> SuspendedParts = new();
    public readonly Dictionary<EntityUid, List<Content.Shared.Humanoid.HumanoidVisualLayers>> SuspendedLayers = new();
    public readonly Dictionary<EntityUid, EntityUid> HeadBrains = new();
    public readonly HashSet<EntityUid> InactiveHeads = new();
    public bool RewritingAnatomy;
    public readonly Dictionary<ProtoId<GeneticTraitPrototype>, EntityUid> Receivers = new();
    public readonly Dictionary<int, (uint Raw, uint Canonical)> SequenceVariants = new();

}

[RegisterComponent]
public sealed partial class GeneticDoseComponent : Component
{
    [DataField] public ProtoId<GeneticTraitPrototype>[] Traits = [];
    [DataField] public Dictionary<ProtoId<GeneticTraitPrototype>, GeneCircuit> Circuits = new();
    [DataField] public bool GuideSequence;
    public int TemporaryMinutes;
    public EntityUid? Transmitter;
    public (EntProtoId Body, ProtoId<SpeciesPrototype>? Species)? Form;
    public (GenomeRecord Record, GenomeTransfer Transfer, bool Covert)? GenomeGraft;
    public bool Used;
}

[RegisterComponent]
public sealed partial class GeneticMorphogenicSourceComponent : Component
{
    public string? Trait;
}

[RegisterComponent]
public sealed partial class GeneticFormEffectComponent : Component
{
    public EntityUid? Patient;
}

[RegisterComponent]
public sealed partial class GenomeCassetteComponent : Component
{
    public GenomeRecord? Record;
}

[RegisterComponent]
public sealed partial class GeneticsTransmitterComponent : Component
{
    public EntityUid? Target;
    public bool Used;
}

