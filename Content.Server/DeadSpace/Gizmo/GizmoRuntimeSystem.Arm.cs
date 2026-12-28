// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private const string RobotHand = "gizmo_hand";

    private void InstallRobotArm(Device ent)
    {
        if (!ent.Comp.Roles.ContainsKey(Role.Arm))
            return;
        var hands = EnsureComp<HandsComponent>(ent);
        _hands.AddHand((ent.Owner, hands), RobotHand, HandLocation.Middle);
        ent.Comp.AddedComplex = !HasComp<ComplexInteractionComponent>(ent);
        EnsureComp<ComplexInteractionComponent>(ent);
    }

    private void RemoveRobotArm(Device ent)
    {
        if (ent.Comp.AddedComplex)
            RemComp<ComplexInteractionComponent>(ent);
        if (TryComp<HandsComponent>(ent, out var hands) && _hands.TryGetHand((ent.Owner, hands), RobotHand, out _))
            _hands.RemoveHand((ent.Owner, hands), RobotHand);
    }

    private EntityUid? Held(EntityUid uid) => HasComp<HandsComponent>(uid) &&
        _hands.TryGetHeldItem(uid, RobotHand, out var held) ? held : null;

    private void StartRobotArm(Device ent, string part, string action, int slot)
    {
        var r = ent.Comp;
        var body = Comp<GizmoCaseComponent>(ent);
        if (r.ArmWork != null || Restricted(ent, "arm") || body.Deploys != null || !Operational(ent, body) || r.Tripped || !AccessWorld(r) ||
            !r.Net.LinkedToProcessor(r.Parts[part]) || r.ArmAction != "" || PilotedByMind(ent))
            return;

        r.ArmAction = action;
        r.ArmTarget = r.Target ?? (action == "grab" ? FrontItem(ent) : null);
        r.ArmHeld = Held(ent);
        r.ArmPosition = r.PointLocation;
        r.ArmSlot = slot;
        r.ArmName = part;
        r.Error = "";
        r.Settings[part + ".result"] = V.Zero;
        r.FinishArm = _timing.CurTime + TimeSpan.FromSeconds(body.ArmSeconds *
            (r.Hardware.Contains("ToolDrive") && action is "use" or "apply" or "activate" ? 0.6f : 1f));
    }

    private void CompleteRobotArm(Device ent, GizmoCaseComponent body, string action)
    {
        var r = ent.Comp;
        var marker = _jobs.GizmoMarker(ent.Owner);
        var error = PerformArmAction(ent, body, action);
        if (!TerminatingOrDeleted(ent) && _jobs.GizmoStarted(ent.Owner, marker) is { } work)
        {
            r.ArmWork = work;
            r.WorkAction = action;
            return;
        }
        ArmResult(ent, body, action, error);
    }

    private void ArmResult(Device ent, GizmoCaseComponent body, string action, string error)
    {
        var r = ent.Comp;
        if (TerminatingOrDeleted(ent) || !HasComp<GizmoRuntimeComponent>(ent))
            return;
        r.Error = error;
        r.Samples.Clear();
        r.Settings[r.ArmName + ".result"] = Flag(error == "");
        body.Loaded = Held(ent) != null || Cargo(ent) != null;
        Dirty(ent.Owner, body);
        var result = error != "" ? Ev.Failed : action switch
        {
            "grab" or "take" => Ev.Grabbed,
            "drop" or "store" or "give" or "throw" => Ev.Released,
            _ => Ev.Ready,
        };
        Enqueue(ent, result, r.ArmName, "result", new V(error == "" ? action : error));
    }

    private string PerformArmAction(Device ent, GizmoCaseComponent body, string action)
    {
        var r = ent.Comp;
        var held = Held(ent);
        if (Restricted(ent, "arm") || r.Tripped || !AccessWorld(r) || PilotedByMind(ent) || held != r.ArmHeld)
            return "INTERRUPTED";

        var bin = _container.EnsureContainer<Container>(ent, ActiveBin(ent));
        var selected = bin.ContainedEntities;
        if (action is "grab" or "take" && held != null)
            return "HAND_FULL";
        if (action is not ("grab" or "take" or "activate") && held == null)
            return "HAND_EMPTY";

        var item = held.GetValueOrDefault();
        var target = r.ArmTarget.GetValueOrDefault();
        if (action is "grab" or "activate" or "apply" or "give")
        {
            if (r.ArmTarget == null || target == ent.Owner || TerminatingOrDeleted(target) || _container.IsEntityInContainer(target))
                return "NO_TARGET";
            if (Restricted(ent, "people") && HasComp<MobStateComponent>(target) ||
                Restricted(ent, "weapons") && action == "apply" && HasComp<MobStateComponent>(target) ||
                Restricted(ent, "station") && action is "apply" or "activate" && !HasComp<ItemComponent>(target))
                return "DENIED";
            if (!InReach(ent, target))
                return "OUT_OF_RANGE";
        }

        switch (action)
        {
            case "grab":
                return Loose(target) && _pulling.GetPuller(target) == null && _hands.TryPickup(ent, target, RobotHand)
                    ? "" : "BLOCKED";
            case "take":
                if (body.Locked || r.ArmSlot < 1 || r.ArmSlot > selected.Count)
                    return "NO_SLOT";
                var pick = selected.ElementAt(r.ArmSlot - 1);
                if (!_hands.TryPickup(ent, pick, RobotHand))
                    return "BLOCKED";
                return "";
            case "store":
                if (body.Locked || !FitsBin(ent, item, bin))
                    return "FULL";
                if (!Loose(item) || !_hands.TryDropIntoContainer(ent.Owner, item, bin))
                    return "BLOCKED";
                return "";
            case "drop":
                return _hands.TryDrop(ent.Owner, item) ? "" : "BLOCKED";
            case "use":
                return _hands.TryUseItemInHand(ent, handName: RobotHand) ? "" : "FAILED";
            case "apply":
                return _interact.InteractUsing(ent, item, target, Transform(target).Coordinates) ? "" : "FAILED";
            case "activate":
                return _interact.InteractionActivate(ent, target) ? "" : "FAILED";
            case "give":
                if (!HasComp<HandsComponent>(target) || !HasComp<MobStateComponent>(target) ||
                    !_hands.TryGetEmptyHand(target, out _) || !_hands.TryDrop(ent.Owner, item))
                    return "BLOCKED";
                if (_hands.TryPickupAnyHand(target, item))
                    return "";
                _hands.TryPickup(ent, item, RobotHand);
                return "BLOCKED";
            case "throw":
                if (Restricted(ent, "weapons") || Restricted(ent, "people") && HasComp<MobStateComponent>(target))
                    return "DENIED";
                var direction = _transform.GetWorldRotation(ent).ToWorldVec();
                if (r.ArmTarget != null && target != item)
                {
                    if (TerminatingOrDeleted(target) || _container.IsEntityInContainer(target) || Transform(target).MapID != Transform(ent).MapID)
                        return "NO_TARGET";
                    direction = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(ent);
                }
                else if (r.ArmPosition is { } pos && pos.IsValid(EntityManager) && PointInRange(ent.Owner, pos))
                    direction = _transform.ToMapCoordinates(pos).Position - _transform.GetWorldPosition(ent);
                else
                    direction *= 4;
                if (direction.LengthSquared() < 0.01f || !_hands.TryGetActiveItem(ent.Owner, out var active) || active != item)
                    return "BLOCKED";
                var destination = _transform.GetWorldPosition(ent) + direction.Normalized() * Math.Min(direction.Length(), 5f);
                var coordinates = _transform.ToCoordinates(new MapCoordinates(destination, Transform(ent).MapID));
                return _hands.ThrowHeldItem(ent.Owner, coordinates) ? "" : "BLOCKED";
            default:
                return "INVALID_ACTION";
        }
    }
}
