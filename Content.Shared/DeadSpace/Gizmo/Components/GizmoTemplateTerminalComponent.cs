// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoTemplateTerminalComponent : Component;

[Serializable, NetSerializable]
public enum GizmoTemplateUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class GizmoTemplateList(Dictionary<string, int> names) : BoundUserInterfaceState
{
    public readonly Dictionary<string, int> Names = names;
}

[Serializable, NetSerializable]
public sealed class GizmoTemplateSave(string name) : BoundUserInterfaceMessage
{
    public readonly string Name = name;
}

[Serializable, NetSerializable]
public sealed class GizmoTemplatePrint(string name) : BoundUserInterfaceMessage
{
    public readonly string Name = name;
}
