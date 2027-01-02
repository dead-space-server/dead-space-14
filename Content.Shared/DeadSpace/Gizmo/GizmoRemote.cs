// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.CartridgeLoader;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoRemote
{
    public static readonly string[] Keys = ["w", "a", "s", "d", "space", "e", "q", "f", "1", "2", "3", "4", "mouse1", "mouse2"];
}

[Serializable, NetSerializable]
public sealed class GizmoProgramState(Dictionary<NetEntity, string> apps) : BoundUserInterfaceState
{
    public readonly Dictionary<NetEntity, string> Apps = apps;
}

[Serializable, NetSerializable]
public sealed class GizmoProgramMessage(NetEntity? device) : CartridgeMessageEvent
{
    public readonly NetEntity? Device = device;
}
