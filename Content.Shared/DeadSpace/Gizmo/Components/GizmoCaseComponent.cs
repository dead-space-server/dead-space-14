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
    Bank,
    Server,
    Implant,
    Gun,
    Grenade,
    Belt,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GizmoCaseComponent : Component
{
    [DataField]
    public GizmoCaseKind Kind = GizmoCaseKind.Handheld;

    [DataField]
    public int MaxBoard = 8;

    [DataField]
    public string BoardSlot = "gizmo_board";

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
    public EntProtoId Projectile = "BulletPistol";

    [DataField]
    public ProtoId<SourcePortPrototype> PulsePort = "GizmoPulse";

    [DataField]
    public ProtoId<SinkPortPrototype> TriggerPort = "GizmoTrigger";

    [DataField, AutoNetworkedField]
    public int Balance;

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

    [DataField]
    public float UseDelay = 4f;

    [DataField]
    public string ProgramName = "";

    [DataField]
    public string ProgramSource = "";

    [DataField]
    public bool ProgramGame;
}

[Serializable, NetSerializable]
public enum GizmoVisuals : byte
{
    Disk,
    Board,
}
