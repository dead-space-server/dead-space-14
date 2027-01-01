// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.RoundEnd;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[Serializable, NetSerializable]
public sealed class GizmoCrewRequest(uint? record = null, int ticket = 0) : BoundUserInterfaceMessage
{
    public readonly uint? Record = record;
    public readonly int Ticket = ticket;
}

[Serializable, NetSerializable]
public sealed record GizmoCrewChoice(uint Record, string Name, string Job);

[Serializable, NetSerializable]
public sealed class GizmoCrewMenu(int ticket, GizmoCrewChoice[] choices, string[] saved, string result = "", string error = "")
    : BoundUserInterfaceMessage
{
    public readonly int Ticket = ticket;
    public readonly GizmoCrewChoice[] Choices = choices;
    public readonly string[] Saved = saved;
    public readonly string Result = result;
    public readonly string Error = error;
}

[Serializable, NetSerializable]
public sealed class GizmoPortraitRequest(string key) : EntityEventArgs
{
    public readonly string Key = key;
}

[Serializable, NetSerializable]
public sealed class GizmoPortraitReply(string key, RoundEndDollData? doll) : EntityEventArgs
{
    public readonly string Key = key;
    public readonly RoundEndDollData? Doll = doll;
}
