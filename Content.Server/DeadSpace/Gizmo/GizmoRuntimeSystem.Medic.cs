// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Buckle.Components;
using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Shared.Player;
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

    private bool SetSeatMode(Entity<GizmoRuntimeComponent> ent, string mode)
    {
        if (mode is not ("chair" or "bed" or "auto") || !TryComp<GizmoMedicComponent>(ent, out var seat) ||
            !TryComp<StrapComponent>(ent, out var strap))
            return false;

        ent.Comp.SeatMode = mode;
        EntityUid? patient = strap.BuckledEntities.Count == 0 ? null : strap.BuckledEntities.First();
        SetChair((ent.Owner, seat), patient, patient is { } uid && _mobState.IsIncapacitated(uid));
        return true;
    }

    private void OnMedicSeated(Entity<GizmoMedicComponent> ent, ref StrappedEvent args)
    {
        var user = args.Buckle.Owner;
        Interaction(ent, "buckle", user);
        SetChair(ent, user, _mobState.IsIncapacitated(user));
        if (HasComp<ActorComponent>(user) && HasPanelContent(ent))
            OpenPanel(ent, user);
    }

    private void OnMedicEmpty(Entity<GizmoMedicComponent> ent, ref UnstrappedEvent args)
    {
        Interaction(ent, "unbuckle", args.Buckle.Owner);
        if (TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            ClearShortcuts(runtime);
        if (_viewers.Remove((ent.Owner, args.Buckle.Owner)))
            _scopeUi.CloseUi(ent.Owner, GizmoPanelKey.Screen, args.Buckle.Owner);
        SetChair(ent, null, false);
    }

    private void OnMedicCondition(EntityUid uid, BuckleComponent buckle, MobStateChangedEvent args)
    {
        if (buckle.BuckledTo is { } chair && TryComp<GizmoMedicComponent>(chair, out var medic))
            SetChair((chair, medic), uid, args.NewMobState is MobState.Critical or MobState.Dead);
    }

    private void SetChair(Entity<GizmoMedicComponent> ent, EntityUid? patient, bool recline)
    {
        if (TryComp<GizmoRuntimeComponent>(ent, out var runtime) && runtime.SeatMode == "bed")
            recline = true;
        if (ent.Comp.Occupied == patient.HasValue && ent.Comp.Reclined == recline)
            return;
        ent.Comp.Occupied = patient.HasValue;
        ent.Comp.Reclined = recline;
        _buckle.SetGizmoPatientPosition(ent.Owner, patient, recline);
        Dirty(ent);
    }
}
