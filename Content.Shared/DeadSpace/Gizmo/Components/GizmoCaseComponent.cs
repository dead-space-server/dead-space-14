// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeviceLinking;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[Serializable, NetSerializable]
public enum GizmoCaseKind : byte
{
    Handheld,
    Mounted,
    Robot,
    Prosthetic,
    Airlock,
    Scanner,
    Gate,
    Dispenser,
    Wrist,
    Glasses,
    Earpiece,
    Pack,
    Embedded,
    Industrial,
    Boots,
    Mask,
    Cart,
    Ball,
    Cassette,
    Manipulator,
    Server,
    Implant,
    Gun,
    Grenade,
    Belt,
    Turret,
    DirectionalMine,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GizmoCaseComponent : Component
{
    [DataField]
    public GizmoCaseKind Kind = GizmoCaseKind.Handheld;

    [DataField]
    public int CargoSlots;

    [DataField] public Dictionary<string, int> Compartments = new();
    [DataField] public HashSet<string> Denied = new();
    [DataField] public List<Robust.Shared.Maths.Vector2i> Boundary = new();
    [DataField] public bool Fence;
    [DataField, AutoNetworkedField] public string Paint = "steel";
    [DataField, AutoNetworkedField] public string PanelColor = "steel";
    [DataField, AutoNetworkedField] public string Badge = "";
    [DataField, AutoNetworkedField] public int FleetNumber = -1;
    [AutoNetworkedField] public string[] Projections = ["", "", "", ""];
    [AutoNetworkedField] public int[] ProjectionX = new int[4];
    [AutoNetworkedField] public int[] ProjectionY = new int[4];
    [AutoNetworkedField] public int[] ProjectionAngle = new int[4];
    [DataField] public int VolumeLimit = 100;
    [AutoNetworkedField] public string SirenLights = "";
    [DataField] public string DefaultSirenLights = "medical";
    [DataField] public string DefaultSirenSound = "medical";
    [DataField] public int Curiosity = 50;
    [DataField] public int Kindness = 50;
    [DataField] public int Irritation;
    [DataField] public int Fatigue;
    [DataField] public int Boredom;
    [DataField] public int Loneliness;
    [AutoNetworkedField] public string Eyes = "";
    [AutoNetworkedField] public string Pose = "";
    [AutoNetworkedField] public string Grip = "";
    [AutoNetworkedField] public bool Guard;
    [DataField] public float Armor = 40;
    [DataField] public int Joy = 50;
    [DataField] public int Hunger;
    [DataField] public string Nick = "";
    [DataField] public EntityUid? FenceGrid;
    [DataField] public bool Magnetic;

    [DataField]
    public bool FlightEngine;

    [DataField]
    public float ChargeCapacity = 900;

    [DataField]
    public float ArmSeconds = 0.35f;

    [DataField]
    public int MaxBoard = 8;

    [DataField]
    public string BoardSlot = "gizmo_board";

    [DataField]
    public string CustomName = "";

    [DataField]
    public bool IndividualButtons;

    [AutoNetworkedField]
    public EntityUid? ServiceUser;

    [AutoNetworkedField]
    public EntityUid? ServiceCard;

    [DataField]
    public EntProtoId? Deploys;

    [DataField]
    public EntProtoId FoldsTo = "GizmoRobotChassis";

    [DataField, AutoNetworkedField]
    public string Display = "";

    [DataField]
    public SoundSpecifier BeepSound = new SoundPathSpecifier("/Audio/Machines/twobeep.ogg");

    [DataField]
    public SoundSpecifier ShortSound = new SoundCollectionSpecifier("sparks");

    [DataField]
    public string StorageContainer = "storagebase";

    [DataField]
    public string MmiSlot = "gizmo_mmi";

    [DataField]
    public ProtoId<SourcePortPrototype> PulsePort = "GizmoPulse";

    [DataField]
    public ProtoId<SinkPortPrototype> TriggerPort = "GizmoTrigger";

    [DataField, AutoNetworkedField]
    public int Facing;
    [DataField, AutoNetworkedField]
    public bool Loaded;
    [DataField, AutoNetworkedField]
    public bool Moving;
    [DataField, AutoNetworkedField]
    public string Hud = "";
    [DataField, AutoNetworkedField]
    public string HudColor = "#92FFB8";

    public EntityUid? Machine;
    public bool Locked;
    public string Label = "";

    [ViewVariables]
    public EntityUid? LinkedDoor;
}

[Serializable, NetSerializable]
public enum GizmoDiskKind : byte
{
    Empty,
    Antivirus,
    VirusSpider,
    VirusGlitch,
    VirusAdware,
    AntivirusSpider,
    AntivirusGlitch,
    AntivirusAdware,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GizmoDiskComponent : Component
{
    [DataField, AutoNetworkedField]
    public GizmoDiskKind Kind = GizmoDiskKind.Empty;

    public bool IsAntivirus => Kind is GizmoDiskKind.Antivirus or GizmoDiskKind.AntivirusSpider
        or GizmoDiskKind.AntivirusGlitch or GizmoDiskKind.AntivirusAdware;

    [DataField]
    public float UseDelay = 4f;

    [DataField]
    public string ProgramName = "";

    public readonly Dictionary<string, string> Data = new();

    [DataField]
    public string ProgramSource = "";

    [DataField]
    public bool ProgramGame;

    [DataField]
    public string ProgramBlocks = "";

    [DataField] public GizmoBoardLayout? Schematic;
}

[Serializable, NetSerializable]
public enum GizmoVisuals : byte
{
    Disk,
    Board,
}

[RegisterComponent]
public sealed partial class GizmoEmbeddedComponent : Component
{
}

[RegisterComponent]
public sealed partial class GizmoCassetteComponent : Component
{
}

[RegisterComponent]
public sealed partial class GizmoHostComponent : Component;
