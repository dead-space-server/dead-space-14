// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Mobs;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private void InitializeMedic()
    {
        SubscribeLocalEvent<GizmoMedicComponent, StrappedEvent>(OnMedicSeated);
        SubscribeLocalEvent<GizmoMedicComponent, UnstrappedEvent>(OnMedicEmpty);
        SubscribeLocalEvent<BuckleComponent, MobStateChangedEvent>(OnMedicCondition);
    }

    private void OnMedicSeated(Entity<GizmoMedicComponent> ent, ref StrappedEvent args)
    {
        SetChair(ent, args.Buckle.Owner, _mobState.IsIncapacitated(args.Buckle.Owner));
    }

    private void OnMedicEmpty(Entity<GizmoMedicComponent> ent, ref UnstrappedEvent args)
    {
        SetChair(ent, null, false);
    }

    private void OnMedicCondition(EntityUid uid, BuckleComponent buckle, MobStateChangedEvent args)
    {
        if (buckle.BuckledTo is { } chair && TryComp<GizmoMedicComponent>(chair, out var medic))
            SetChair((chair, medic), uid, args.NewMobState is MobState.Critical or MobState.Dead);
    }

    private void SetChair(Entity<GizmoMedicComponent> ent, EntityUid? patient, bool recline)
    {
        if (ent.Comp.Occupied == patient.HasValue && ent.Comp.Reclined == recline)
            return;
        ent.Comp.Occupied = patient.HasValue;
        ent.Comp.Reclined = recline;
        _buckle.SetGizmoPatientPosition(ent.Owner, patient, recline);
        Dirty(ent);
    }
}
