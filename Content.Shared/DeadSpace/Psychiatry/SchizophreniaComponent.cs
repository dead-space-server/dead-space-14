// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Neurology;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.DeadSpace.Psychiatry;

public enum PsychiatryIllnessKind : byte
{
    Schizophrenia = 0,
    Cyberpsychosis = 1,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class SchizophreniaComponent : Component
{
    [DataField, AutoNetworkedField]
    public PsychiatryIllnessKind Kind = PsychiatryIllnessKind.Schizophrenia;

    [DataField, AutoNetworkedField]
    public SchizophreniaStage Stage = SchizophreniaStage.Latent;

    [DataField, AutoNetworkedField]
    public float StageHealth = 1f;

    [DataField, AutoNetworkedField]
    public int Seed;

    [DataField, AutoNetworkedField]
    public bool PillForced;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoNetworkedField, AutoPausedField]
    public TimeSpan NextAutoEscalate;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoNetworkedField, AutoPausedField]
    public TimeSpan NextWhisper;

    [AutoNetworkedField] public bool Relieved;
    [AutoPausedField] public TimeSpan ReliefUntil;

    [DataField]
    public float CourseMetabolized;

    [DataField]
    public bool CourseSpoiled;

    [DataField]
    public TimeSpan NextUnrealSound;

    [AutoPausedField]
    public TimeSpan NextInkblotSpeech;

    public EntityUid? SpeakingCard;
    public readonly Dictionary<EntityUid, InkblotExposure> Inkblots = new();

    [DataField, AutoNetworkedField]
    public float PhantomAmount;

    [DataField, AutoNetworkedField]
    public string PhantomType = "";

    public TimeSpan NextPhantom;

    public TimeSpan PhantomUntil;
    public int Foci;

    [AutoNetworkedField] public int Symptoms;
    public bool Episode => Stage == SchizophreniaStage.Acute;

    public bool Affects(BrainFunction function) => !Relieved && (Symptoms & BrainMap.Bit((int) function)) != 0;
    public bool VisualEpisode => Episode && (Affects(BrainFunction.Vision) || Affects(BrainFunction.Fear));
    public bool Auditory => Affects(BrainFunction.Hearing) || Affects(BrainFunction.Memory) || Affects(BrainFunction.Voice);
    public bool Garble => Stage >= SchizophreniaStage.Simple && (Affects(BrainFunction.Hearing) || Affects(BrainFunction.Voice));
    public int GarblePeriod => Episode ? 2 : 5;
}

[RegisterComponent]
public sealed partial class SchizophreniaOnsetTrackerComponent : Component
{
    public TimeSpan NextAllowedOnset;

    public TimeSpan TreatmentHoldUntil;

    public TimeSpan NextAllowedGasOnset;

    public TimeSpan NextAsphyxiationRoll;

    public TimeSpan NextRadiationRoll;

    public TimeSpan NextShockRoll;

    public TimeSpan NextAlcoholRoll;

    public TimeSpan NextHarmStage;

    public HashSet<string> RolledMedicines = new();
}
