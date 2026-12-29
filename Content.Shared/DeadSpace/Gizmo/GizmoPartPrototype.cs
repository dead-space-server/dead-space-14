// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

[Serializable, NetSerializable]
public enum GizmoPinKind : byte
{
    Positive,
    Negative,
    Signal,
}

[Serializable, NetSerializable]
public enum GizmoPartRole : byte
{
    Battery,
    Processor,
    Button,
    Sensor,
    Microphone,
    Light,
    Speaker,
    Display,
    Motor,
    Shocker,
    Heater,
    Flasher,
    Charge,
    Gps,
    HealthScanner,
    AtmosSensor,
    ReagentScanner,
    MaterialScanner,
    SpeciesScanner,
    IdReader,
    Direction,
    ViewSensor,
    Radio,
    Wireless,
    Keyboard,
    StationLink,
    LaserPointer,
    SoundBank,
    Puller,
    Recorder,
    RemoteCamera,
    Mmi,
    Usb,
    Illuminance,
    Acoustic,
    Accelerometer,
    Gyroscope,
    Dosimeter,
    LiquidSensor,
    EmpSensor,
    Energy,
    FloorSensor,
    ItemScanner,
    Touch,
    Rangefinder,
    Diagnostics,
    PressurePlate,
    Contents,
    Presence,
    Magnet,
    Arm,
    Pump,
    Sprinkler,
    Doser,
    Vacuum,
    Pusher,
    Latch,
    Relay,
    Rotor,
    Printer,
    Projector,
    Collector,
    Fuse,
    Intake,
    Ejector,
    Sorter,
    Counter,
    Barcode,
    Marker,
    Eeprom,
    Ram,
    Clock,
    Logger,
    Disk,
    Oscillator,
    Mux,
    Adc,
    AndGate,
    OrGate,
    NotGate,
    XorGate,
    NandGate,
    FlipFlop,
    PulseCounter,
    Delay,
    DoorControl,
    Conveyor,
    Machine,
    StackControl,
    Hud,
    Peripheral,
    WeaponMount,
    Trigger,
    Ammo,
    Servo,
    Iff,
    Safety,
    FanCharge,
    MetalDetector,
    Pointer,
    StationRadio,
    SpeechSynthesizer,
    Charger,
    Automation,
    PowerFeed,
    AirFeed,
    SecurityFeed,
    ScienceFeed,
    CrewFeed,
    ShiftClock,
    Injector,
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class GizmoPinDef
{
    [DataField(required: true)]
    public string Name = "";

    [DataField(required: true)]
    public GizmoPinKind Kind;

    [DataField]
    public int X;

    [DataField]
    public int Y;
}

[Prototype]
public sealed partial class GizmoPartPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public string Prefix = "part";

    [DataField(required: true)]
    public EntProtoId Item;

    [DataField(required: true)]
    public GizmoPartRole Role;

    [DataField]
    public int Width = 2;

    [DataField]
    public int Height = 1;

    [DataField]
    public bool Harmful;

    [DataField]
    public Color Color = Color.FromHex("#3c4a3c");
    [DataField(required: true)]
    public List<GizmoPinDef> Pins = new();

    public bool IsInput => Role is GizmoPartRole.Button or GizmoPartRole.Sensor or GizmoPartRole.Microphone
        or GizmoPartRole.Radio or GizmoPartRole.Wireless or GizmoPartRole.Keyboard or GizmoPartRole.StationLink
        or GizmoPartRole.AtmosSensor or GizmoPartRole.Peripheral or GizmoPartRole.Oscillator or GizmoPartRole.Machine or GizmoPartRole.MetalDetector
        or GizmoPartRole.Pointer or GizmoPartRole.StationRadio
        or >= GizmoPartRole.Illuminance and <= GizmoPartRole.Presence;

    public bool IsLogic => Role is >= GizmoPartRole.Mux and <= GizmoPartRole.Delay;

    public static readonly IReadOnlyDictionary<string, EntProtoId> VoicePresets = new Dictionary<string, EntProtoId>
    {
        ["female"] = "AiHeld",
        ["male"] = "BorgChassisSecurity",
        ["robot"] = "BorgChassisGeneric",
    };

    public static readonly GizmoPartRole[] Readable = Array.FindAll(Enum.GetValues<GizmoPartRole>(),
        r => r is not (GizmoPartRole.Battery or GizmoPartRole.Processor));

    public static readonly GizmoPartRole[] Writable = Array.FindAll(Readable,
        r => r is >= GizmoPartRole.Illuminance and <= GizmoPartRole.Sorter or GizmoPartRole.Marker
            or GizmoPartRole.Eeprom or GizmoPartRole.Logger or GizmoPartRole.Disk or GizmoPartRole.Oscillator
            or >= GizmoPartRole.Delay and <= GizmoPartRole.Peripheral or GizmoPartRole.Light or GizmoPartRole.Usb or GizmoPartRole.Recorder
            or GizmoPartRole.RemoteCamera or GizmoPartRole.Display or GizmoPartRole.Radio or GizmoPartRole.Wireless or GizmoPartRole.StationRadio
            or GizmoPartRole.Keyboard or GizmoPartRole.Button or GizmoPartRole.Sensor or GizmoPartRole.Microphone
            or GizmoPartRole.Motor or GizmoPartRole.Gps or GizmoPartRole.StationLink or GizmoPartRole.AtmosSensor or GizmoPartRole.SpeechSynthesizer or GizmoPartRole.Automation or GizmoPartRole.Injector);
}
