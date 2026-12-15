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
        or GizmoPartRole.Radio or GizmoPartRole.Wireless or GizmoPartRole.Keyboard or GizmoPartRole.StationLink;

    public static readonly GizmoPartRole[] Readable =
    {
        GizmoPartRole.Button, GizmoPartRole.Sensor, GizmoPartRole.Microphone, GizmoPartRole.Light,
        GizmoPartRole.Gps, GizmoPartRole.HealthScanner, GizmoPartRole.AtmosSensor, GizmoPartRole.ReagentScanner,
        GizmoPartRole.MaterialScanner, GizmoPartRole.SpeciesScanner, GizmoPartRole.IdReader, GizmoPartRole.Direction,
        GizmoPartRole.ViewSensor, GizmoPartRole.Usb, GizmoPartRole.Radio, GizmoPartRole.Keyboard,
    };
}
