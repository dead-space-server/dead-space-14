// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Buckle.Components;
using Robust.Shared.Maths;

namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    public void SetGizmoPatientPosition(EntityUid chair, EntityUid? patient, bool recline)
    {
        if (!TryComp<StrapComponent>(chair, out var strap))
            return;
        strap.Position = recline ? StrapPosition.Down : StrapPosition.Stand;
        Dirty(chair, strap);
        if (patient is not { } id || !strap.BuckledEntities.Contains(id))
            return;
        _rotationVisuals.SetHorizontalAngle(id, recline ? Angle.FromDegrees(90) : Angle.Zero);
        if (recline)
            _standing.Down(id, false, false, force: true);
        else
            _standing.Stand(id, force: true);
    }
}
