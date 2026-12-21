// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.OrganPrinter;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable]
public enum GeneticsUiKey : byte
{
    Laboratory,
    Covert,
}

[Serializable, NetSerializable]
public enum GeneticsVisuals : byte
{
    Occupied,
}

[Serializable, NetSerializable]
public enum GeneticsAction : byte
{
    Snapshot,
    Grow = 12,
    Pigment = 15,
    Shape,
    Contour,
    Eject = 19,
    ScanGenome,
    ClearGenome,
    ExportGenome,
    RewriteGenome,
    Proportions = 25,
    SkinPigment,
    HairGradient,
    PulseSegment,
    PrintGenomeGraft = 34,
    InjectMedication,
    DepositProfile,
    RecallProfile,
    RemoveTrophy,
    PrintTemporary,
    DeliverCrop = 41,
    PrintTrace,
    GrowShell,
    AwakenPet,
    AdvanceRequest,
    CancelRequest,
    ExtractVoice,
    GrowVoiceBrain,
    GrowTissue,
    EjectBiomass,
    CorrectDependence,
    ProjectSample,
    ClearSamples,
    CompareSamples,
    SeparateSamples,
    AlignFragment,
    CheckAlignment,
    PairPlantFragment,
    SetRegulation,
    ExamineRegulation,
}

[Serializable, NetSerializable]
public enum GeneticsBeamMode : byte
{
    Scattered = 1,
    Focused = 4,
}

[Serializable, NetSerializable]
public sealed class GeneticsMessage(
    int revision,
    GeneticsAction action,
    string? trait = null,
    HumanoidVisualLayers layer = default,
    string? pigment = null,
    int shape = 0,
    string? contour = null,
    int dose = 0,
    int buffer = 0,
    GenomeTransfer transfer = GenomeTransfer.Appearance,
    int height = 100,
    int build = 100,
    int segment = -1,
    int digit = -1,
    int strength = 1,
    GeneticsBeamMode focus = GeneticsBeamMode.Focused,
    bool reverse = false,
    bool resonance = false,
    Guid pulseRequest = default,
    GeneticsTissue? tissue = null,
    GeneDriver driver = GeneDriver.Continuous,
    bool hidden = false) : BoundUserInterfaceMessage
{
    public readonly int Revision = revision;
    public readonly GeneticsAction Action = action;
    public readonly string? Trait = trait;
    public readonly HumanoidVisualLayers Layer = layer;
    public readonly string? Pigment = pigment;
    public readonly int Shape = shape;
    public readonly string? Contour = contour;
    public readonly int Dose = dose;
    public readonly int Buffer = buffer;
    public readonly GenomeTransfer Transfer = transfer;
    public readonly int Height = height;
    public readonly int Build = build;
    public readonly int Segment = segment;
    public readonly int Digit = digit;
    public readonly int Strength = strength;
    public readonly GeneticsBeamMode Focus = focus;
    public readonly bool Reverse = reverse;
    public readonly bool Resonance = resonance;
    public readonly Guid PulseRequest = pulseRequest;
    public readonly GeneticsTissue? Tissue = tissue;
    public readonly GeneDriver Driver = driver;
    public readonly bool Hidden = hidden;
}

[Serializable, NetSerializable]
public enum GeneticsResonancePhase : byte
{
    None,
    Exposure,
    Aggression,
    Conversion,
    Necromorph,
}

[Serializable, NetSerializable]
public readonly record struct GeneticsVitals(MobState State, float? Health, float? MaxHealth, float? Radiation,
    float? Cellular, float? Blood, bool Bleeding, float? Brain, GeneticsResonancePhase Phase, int ConversionSeconds);

public static class GeneticsPulseRules
{
    public const int MaximumHeat = 100;

    public static int Step(int strength, bool resonance) => resonance ? 2 * strength + 1 : 1 << (strength - 1);
    public static float AimSeconds(GeneticsBeamMode mode) => mode == GeneticsBeamMode.Focused ? 1.25f : 0.2f;

    public static int HeatPerPulse(int strength, GeneticsBeamMode mode, bool resonance) =>
        (mode == GeneticsBeamMode.Focused ? 8 : 5) + 3 * strength + (resonance ? 4 : 0);

    public static int DeviationChance(int heat, GeneticsBeamMode mode)
    {
        var (threshold, maximum) = mode == GeneticsBeamMode.Focused ? (70, 20) : (25, 80);
        var range = MaximumHeat - threshold;
        var deviation = Math.Max(0, heat - threshold) * maximum;
        return (deviation + range - 1) / range;
    }

    public static float Radiation(int strength, GeneticsBeamMode mode) =>
        (mode == GeneticsBeamMode.Focused ? 4 : 1) * (strength switch { 1 => 0.25f, 2 => 0.75f, 3 => 1.5f, _ => 3f });

    public static float ResonanceScale(GeneticsBeamMode mode) => mode == GeneticsBeamMode.Focused ? 1f : 0.625f;
    public static float Cellular(int strength, GeneticsBeamMode mode) => (5 + strength * 2) * ResonanceScale(mode);
}

[Serializable, NetSerializable]
public readonly record struct GeneticsPulseFeedback(Guid Request, bool Aiming, int Hit = -1, int Contacts = 0,
    string? Locus = null);

[Serializable, NetSerializable]
public readonly record struct GeneticsMedication(string Reservoir, string Circulating, float Available, bool Injectable);

[Serializable, NetSerializable]
public readonly record struct GeneticsTissue(string Product, OrganSpeciesGroup Group);

[Serializable, NetSerializable]
public readonly record struct GeneticsIncubatorInfo(int Biomass, bool Online, bool Busy, int Seconds,
    string? Catalogue = null, string? Product = null, bool Catalyst = false,
    TimeSpan Duration = default, TimeSpan EndsAt = default, TimeSpan? PausedRemaining = null)
{
    public const int BrainCost = 30;
    public const int BrainSeconds = 27;

    public float ProgressAt(TimeSpan now)
    {
        if (!Busy || Duration <= TimeSpan.Zero)
            return 0f;
        var remaining = PausedRemaining ?? (EndsAt - now);
        return (float) Math.Clamp(1 - remaining / Duration, 0, 1);
    }
}

[Serializable, NetSerializable]
public readonly record struct GeneticsVoiceInfo(int Address, int[] Numbers, bool Printing);

[Serializable, NetSerializable]
public readonly record struct PlantGenomeInfo(NetEntity Packet, string Name, int ActiveLine, int[] KnownLines,
    PlantProbe? Probe = null, CropSurvey? Survey = null);

[Serializable, NetSerializable]
public sealed class GeneticsState(
    int revision,
    string? patient,
    int load,
    int tolerance,
    LocId status,
    bool canGrow,
    bool canPrint,
    GeneticLineage affinity,
    GeneticLineage sensitivity,
    GeneticLineage[] samples,
    int donors,
    int strain,
    GenomeRecordInfo?[]? records = null,
    string barcode = "",
    GenomeAnatomy anatomy = default,
    bool canEditAnatomy = false,
    NetEntity? specimen = null,
    string[]? segments = null,
    GeneticsVitals? vitals = null,
    int resonanceCharges = 0,
    bool canResonate = false,
    int bufferSeconds = 0,
    int overloadSeconds = 0,
    int sequenceLayoutTag = 0,
    GeneticsPulseFeedback? pulse = null,
    int pulseHeat = 0,
    int syringes = 0,
    int disks = 0,
    GeneticsMedication medication = default,
    string? isolated = null,
    string[]? bankIds = null,
    string[]? bankLabels = null,
    string[]? trophies = null,
    string? incident = null,
    int adaptations = 0,
    bool conflict = false, string[]? trials = null,
    int[]? deliveries = null, int upgrades = 0, GeneticSpecimen? bloodReport = null, string[]? suppressed = null,
    string[]? traces = null, int unknown = 0, int generation = 0, int drift = 0, int achievements = 0, bool pet = false, int tissueAge = 0,
    GeneticsRequestInfo[]? requests = null, PlantGenomeInfo? plant = null,
    GeneticsVoiceInfo? voices = null, GeneticsIncubatorInfo? incubator = null,
    GeneticDependenceInfo[]? dependence = null, GeneticForensicsInfo? forensics = null, bool botanical = false, string? venusSample = null,
    GeneticSwitchInfo[]? switches = null, GeneDriver[]? drivers = null, bool inspected = false) : BoundUserInterfaceState
{
    public readonly bool Botanical = botanical;
    public readonly GeneticDependenceInfo[] Dependence = dependence ?? [];
    public readonly GeneticForensicsInfo? Forensics = forensics;
    public readonly int Revision = revision;
    public readonly string? Patient = patient;
    public readonly int Load = load;
    public readonly int Tolerance = tolerance;
    public readonly LocId Status = status;
    public readonly bool CanGrow = canGrow;
    public readonly bool CanPrint = canPrint;
    public readonly GeneticLineage Affinity = affinity;
    public readonly GeneticLineage Sensitivity = sensitivity;
    public readonly GeneticLineage[] Samples = samples;
    public readonly int Donors = donors;
    public readonly int Strain = strain;
    public readonly GenomeRecordInfo?[] Records = records ?? [null, null, null];
    public readonly string Barcode = barcode;
    public readonly int SequenceLayoutTag = sequenceLayoutTag;
    public readonly GeneticsPulseFeedback? Pulse = pulse;
    public readonly int PulseHeat = pulseHeat;
    public readonly int Syringes = syringes;
    public readonly int Disks = disks;
    public readonly GeneticsMedication Medication = medication;
    public readonly string? Isolated = isolated;
    public readonly string? VenusSample = venusSample;
    public readonly GeneticSwitchInfo[] Switches = switches ?? [];
    public readonly GeneDriver[] Drivers = drivers ?? [];
    public readonly bool Inspected = inspected;
    public readonly string[] BankIds = bankIds ?? [];
    public readonly string[] BankLabels = bankLabels ?? [];
    public readonly string[] Trophies = trophies ?? [];
    public readonly string? Incident = incident;
    public readonly int Adaptations = adaptations;
    public readonly int[] Deliveries = deliveries ?? [0, 0, 0];
    public readonly string[] Traces = traces ?? [];
    public readonly int Unknown = unknown;
    public readonly int Generation = generation;
    public readonly int Drift = drift;
    public readonly int Achievements = achievements;
    public readonly bool Pet = pet;
    public readonly int TissueAge = tissueAge;
    public readonly PlantGenomeInfo? Plant = plant;
    public readonly GeneticsVoiceInfo? Voices = voices;
    public readonly GeneticsIncubatorInfo? Incubator = incubator;
    public readonly GeneticsRequestInfo[] Requests = requests ?? [];
    public readonly string[] Suppressed = suppressed ?? [];
    public readonly GeneticSpecimen? BloodReport = bloodReport;
    public readonly int Upgrades = upgrades;
    public readonly bool Conflict = conflict;
    public readonly string[] Trials = trials ?? [];
    public readonly GenomeAnatomy Anatomy = anatomy;
    public readonly bool CanEditAnatomy = canEditAnatomy;
    public readonly NetEntity? Specimen = specimen;
    public readonly string[] Segments = segments ?? [];
    public readonly GeneticsVitals? Vitals = vitals;
    public readonly int ResonanceCharges = resonanceCharges;
    public readonly bool CanResonate = canResonate;
    public readonly int BufferSeconds = bufferSeconds;
    public readonly int OverloadSeconds = overloadSeconds;
}

[Serializable, NetSerializable]
public sealed class GeneticsPrivateStateMessage(GeneticsState state) : BoundUserInterfaceMessage
{
    public readonly GeneticsState State = state;
}

[Serializable, NetSerializable]
public readonly record struct GeneticsRequestInfo(int Number, string Summary, int Stage);

[Serializable, NetSerializable]
public readonly record struct GeneticDependenceInfo(string Gene, int Stage, string Symptom, bool Active,
    int Relief, int Correction, int Remaining);
