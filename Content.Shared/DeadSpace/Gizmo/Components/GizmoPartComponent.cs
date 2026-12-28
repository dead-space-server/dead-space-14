// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoPartComponent : Component
{
    [DataField(required: true)]
    public ProtoId<GizmoPartPrototype> Part;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoSolderingIronComponent : Component
{
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoSolderComponent : Component
{
}

[RegisterComponent]
public sealed partial class GizmoPrinterComponent : Component
{
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoCombatUpgradeComponent : Component
{
}
[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoChargingComponent : Component;
