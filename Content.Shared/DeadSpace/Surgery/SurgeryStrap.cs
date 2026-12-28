// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Maths;
using Content.Shared.Buckle.Components;

namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    public void SetSurgeryPosition(EntityUid table, bool raised)
    {
        if (!TryComp<StrapComponent>(table, out var strap))
            return;

        strap.Position = raised ? StrapPosition.Stand : StrapPosition.Down;
        Dirty(table, strap);
        foreach (var patient in strap.BuckledEntities)
        {
            _transform.SetLocalRotation(patient, raised ? Direction.West.ToAngle() : Angle.Zero);
            _rotationVisuals.SetHorizontalAngle(patient, raised ? Angle.Zero : strap.Rotation);
            if (raised)
                _standing.Stand(patient, force: true);
            else
                _standing.Down(patient, false, false, force: true);
        }
    }
}
