// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Gizmo;

internal readonly record struct GizmoControlGrant(EntityUid Target, EntityUid Card, EntityUid User, bool Bolts);

[RegisterComponent]
public sealed partial class GizmoRuntimeComponent : Component
{
    internal GizmoWeaponScan WeaponScan;
    internal GizmoControlGrant? DoorGrant;
    internal GizmoControlGrant? PowerGrant;
    internal (EntityUid Host, EntityUid User, TimeSpan Time)? PendingInstall;

    public EntityUid Board;
    public GizmoNetlist Net = default!;
    public GizmoInterpreter? Vm;
    public bool Unlocked;

    public readonly Dictionary<string, int> Parts = new();
    public readonly Dictionary<string, double> Inputs = new();
    public readonly Dictionary<string, TimeSpan> Timers = new();
    public readonly Dictionary<string, TimeSpan> Cooldowns = new();

    public TimeSpan Started;
    public TimeSpan NextTick;
    public TimeSpan NextSense;
    public TimeSpan NextDrive;
    public TimeSpan NextSpeak;
    public int Faults;

    public readonly Dictionary<string, double> Frequencies = new();
    public readonly Dictionary<string, string> Clips = new();
    public EntityUid? Target;
    public EntityUid? Pointed;
    public bool AddedPuller;
    public bool AddedKeyHolder;
    public bool AddedRadio;
    public bool AddedSpeech;
    public readonly HashSet<string> ExtraChannels = new();
    public TimeSpan NextSend;
    public string Typed = "";

    public GizmoDriveMode Drive = GizmoDriveMode.Stop;
    public EntityUid? Operator;
    public EntityCoordinates Home;
    public string Motor = "";
    public EntityUid? Selected;
    public EntityUid? Observed;
    public EntityUid? Bound;
    public EntityUid? NearestMob;
    public EntityCoordinates? PointLocation;
    public const int MaxBeacons = 16;
    public Dictionary<int, EntityCoordinates> Beacons = new();
    public int MissedStops;
    public bool OperatorLost;
    public bool Suspended;
    public bool OutOfPower;
    public string LastError = "";
    public EntityCoordinates? ReceivedPosition;
    public TimeSpan NextDrain;
    public int BeaconIndex;
    public EntityCoordinates? Beacon => Beacons.TryGetValue(BeaconIndex, out var point) ? point : null;
    public readonly List<EntityUid> Visible = new();
    public readonly Dictionary<(string Part, string Field), GizmoValue> Samples = new();
    public readonly Dictionary<string, GizmoValue> Settings = new();
    public readonly Dictionary<(int Part, int Pin), double> Levels = new();
    public readonly Dictionary<int, (TimeSpan Due, double Value)> Delays = new();
    public readonly Dictionary<string, TimeSpan> Pulses = new();
    public readonly Dictionary<string, string> Lines = new();
    public readonly Dictionary<GizmoPartRole, List<string>> Roles = new();
    public readonly Queue<string> Journal = new();
    public TimeSpan NextView;
    public TimeSpan NextBudget;
    public TimeSpan NextSample;
    public TimeSpan NextPanel;
    public TimeSpan FinishArm;
    public TimeSpan NextBlink;
    public TimeSpan LastNoise;
    public string ArmAction = "";
    public string ArmName = "";
    public string Error = "";
    public string Noise = "";
    public float NoiseAngle;
    public float NoiseLevel;
    public float Emp;
    public int EmpCount;
    public int LogicSteps;
    public int Budget = 4000;
    public int WorldBudget = 32;
    public int Dropped;
    public int Queued;
    public bool IntakeOpen = true;
    public string Filter = "";
    public readonly HashSet<EntityUid> Contacts = new();
    public TimeSpan NextNearest;
    public int Depth;
    public bool Discharged;
    public bool Tripped;
    public bool PendingStart;
    public TimeSpan NextPresence;
    public bool HasTick;
    public bool HasSensors;
    public bool Arrived;
    public bool PanelPending;
    public float Dose;
    public float Acceleration;
    public float LastSpeed;
    public float Impact;
    public int Thrown;
    public float Blink;
    public string Address = "";
    public string Recipient = "";
    public string Channel = "";
    public string Sender = "";
    public string Prompt = "";
    public string TouchUser = "";
    public string TouchItem = "";
    public string Message = "";
    public string KeyboardStatus = "";
    public int Sent;
    public int ReceivedSequence;
    public readonly Queue<string> Tones = new();
    public TimeSpan NextTone;
    public bool Armed;
    public bool SafetyReleased;
    public bool FanArmed;
    public string HudColor = "#92FFB8";
}
