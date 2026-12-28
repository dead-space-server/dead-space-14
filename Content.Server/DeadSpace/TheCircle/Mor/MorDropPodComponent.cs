// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.TheCircle.Mor;
using Content.Shared.Explosion;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.TheCircle.Mor;

/// <summary>Takes the Mor, and nobody else, to a spot on the station it chooses itself. Works once.</summary>
[RegisterComponent, Access(typeof(MorDropPodSystem))]
public sealed partial class MorDropPodComponent : Component
{
    public const string ContainerId = "mor_pod";

    /// <summary>Time since the start of the round before the pod lets the Mor in.</summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromMinutes(20);

    /// <summary>From leaving the base to hitting the station.</summary>
    [DataField]
    public TimeSpan FlightTime = TimeSpan.FromSeconds(5);

    /// <summary>The last part of the flight, when the pod is seen falling.</summary>
    [DataField]
    public TimeSpan FallTime = TimeSpan.FromSeconds(1);

    /// <summary>From the landing to the Mor getting out, so that its own explosion spares it.</summary>
    [DataField]
    public TimeSpan ExitDelay = TimeSpan.FromSeconds(1.5);

    [DataField]
    public float FallHeight = 12f;

    /// <summary>Sideways tiles per tile of height: the pod comes from the upper left, as its sprite is drawn.</summary>
    [DataField]
    public float FallSlant = -1.64f;

    /// <summary>How far past the edges of the station the eye may go, in tiles.</summary>
    [DataField]
    public float EyeMargin = 10f;

    [DataField]
    public EntProtoId Eye = "MorDropPodEye";

    [DataField]
    public EntProtoId Mark = "MorDropPodMark";

    [DataField]
    public EntProtoId LandAction = "ActionMorDropPodLand";

    [DataField]
    public EntProtoId LeaveAction = "ActionMorDropPodLeave";

    [DataField]
    public ProtoId<ExplosionPrototype> Explosion = "Default";

    [DataField]
    public float ExplosionTotal = 800f;

    [DataField]
    public float ExplosionSlope = 5f;

    [DataField]
    public float ExplosionMax = 50f;

    /// <summary>What the announcement says at first.</summary>
    [DataField]
    public LocId FalseAnnouncement = "blob-alert-detect";

    /// <summary>What it turns into.</summary>
    [DataField]
    public LocId Announcement = "mor-drop-pod-announcement";

    [DataField]
    public SoundSpecifier AnnouncementSound =
        new SoundPathSpecifier("/Audio/_DeadSpace/Necromorfs/TheCircle/mor-announcement.ogg");

    /// <summary>When the screech starts in <see cref="AnnouncementSound"/>.</summary>
    [DataField]
    public TimeSpan GlitchDelay = TimeSpan.FromSeconds(2.85);

    [DataField]
    public TimeSpan GlitchDuration = TimeSpan.FromSeconds(2.6);

    [ViewVariables]
    public MorDropPodState State = MorDropPodState.Open;

    /// <summary>When the flight, the fall or the wait after landing is over.</summary>
    [ViewVariables]
    public TimeSpan StateEnds;

    [ViewVariables]
    public EntityUid? EyeEntity;

    [ViewVariables]
    public EntityUid? LandActionEntity;

    [ViewVariables]
    public EntityUid? LeaveActionEntity;
}

/// <summary>What the Mor sees through while it chooses a landing spot.</summary>
[RegisterComponent, Access(typeof(MorDropPodSystem))]
public sealed partial class MorDropPodEyeComponent : Component
{
    /// <summary>The station's grid the eye must stay near.</summary>
    [ViewVariables]
    public EntityUid Grid;

    [ViewVariables]
    public float Margin;

    [ViewVariables]
    public bool Reverting;
}
