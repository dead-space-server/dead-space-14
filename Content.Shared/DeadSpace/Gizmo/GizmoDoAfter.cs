// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DoAfter;

public abstract partial class SharedDoAfterSystem
{
    public ushort GizmoMarker(EntityUid uid) => TryComp<DoAfterComponent>(uid, out var comp) ? comp.NextId : (ushort) 0;

    public DoAfter? GizmoStarted(EntityUid uid, ushort marker) =>
        TryComp<DoAfterComponent>(uid, out var comp) && comp.NextId != marker ? comp.DoAfters.GetValueOrDefault(marker) : null;

    public DoAfterStatus GizmoProgress(DoAfter action) =>
        action.Cancelled ? DoAfterStatus.Cancelled : action.Completed ? DoAfterStatus.Finished : DoAfterStatus.Running;
}
