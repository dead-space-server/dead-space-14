// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DoAfter;
using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class MalfunctionableComponent : Component
{
    [DataField]
    public ProtoId<ToolQualityPrototype> RepairTool = "Pulsing";

    [DataField]
    public float RepairDelay = 6f;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MachineMalfunctionComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool WasPowerDisabled;
}

[Serializable, NetSerializable]
public sealed partial class MachineRepairDoAfterEvent : SimpleDoAfterEvent
{
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoInfectableComponent : Component
{
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GizmoVirusComponent : Component
{
    [DataField, AutoNetworkedField]
    public GizmoDiskKind Kind = GizmoDiskKind.VirusSpider;

    [DataField]
    public TimeSpan ContagiousAt;
}

[RegisterComponent]
public sealed partial class GizmoVirusImmuneComponent : Component
{
    [DataField]
    public TimeSpan Until;
}

[Serializable, NetSerializable]
public sealed partial class GizmoDiskDoAfterEvent : SimpleDoAfterEvent
{
}

[Serializable, NetSerializable]
public sealed partial class GizmoTerminalPanelDoAfterEvent : SimpleDoAfterEvent
{
}
