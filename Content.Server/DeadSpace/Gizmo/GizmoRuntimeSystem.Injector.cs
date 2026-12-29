// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Timing;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private InjectorSystem _injectors = default!;
    [Dependency] private SolutionTransferSystem _liquids = default!;
    [Dependency] private OpenableSystem _openable = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    private const string InjectorSlot = "gizmo_injector";
    private const int InjectorCapacity = 30;

    private Entity<SolutionComponent>? InjectorTank(EntityUid board)
    {
        if (Attached(board, InjectorSlot) is { } tank && _solutions.TryGetSolution(tank, "pen", out var solution))
            return solution;
        return null;
    }

    private string InjectorLevel(EntityUid board) =>
        Loc.GetString("gizmo-injector-level", ("amount", InjectorTank(board)?.Comp.Solution.Volume.ToString() ?? "0"),
            ("capacity", InjectorCapacity));

    private bool InjectorAccess(Entity<GizmoCaseComponent> ent, GizmoRuntimeComponent runtime, EntityUid user) =>
        !ent.Comp.Locked && (runtime.Operator == user || _caseAccess.IsOpenFor(ent.Comp, user)) &&
        Module((ent.Owner, runtime), Role.Injector, out var part) && runtime.Net.Powered[runtime.Parts[part]];

    private bool TryFillInjector(Entity<GizmoCaseComponent> ent, ref InteractUsingEvent args)
    {
        if (!TryComp<GizmoRuntimeComponent>(ent, out var runtime) || !runtime.Roles.ContainsKey(Role.Injector) ||
            !TryComp<SolutionTransferComponent>(args.Used, out var transfer) || !transfer.CanSend ||
            !_solutions.TryGetDrainableSolution(args.Used, out var source, out var liquid))
            return false;

        args.Handled = true;
        if (!_hands.IsHolding(args.User, args.Used) || !InReach(args.User, ent))
            return true;
        if (!InjectorAccess(ent, runtime, args.User))
        {
            _popup.PopupEntity(Loc.GetString("gizmo-injector-access"), ent, args.User);
            return true;
        }
        if (_openable.IsClosed(args.Used) || liquid.Volume <= 0 || transfer.TransferAmount <= 0)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-injector-source"), ent, args.User);
            return true;
        }

        var board = runtime.Board;
        if (Attached(board, InjectorSlot) == null)
        {
            var id = SpawnAttachedTo("GizmoInjectorReservoir", new EntityCoordinates(board, default));
            if (!_container.Insert(id, _container.EnsureContainer<ContainerSlot>(board, InjectorSlot)))
            {
                QueueDel(id);
                return true;
            }
        }

        if (Attached(board, InjectorSlot) is { } tank && InjectorTank(board) is { } destination)
            _liquids.Transfer(new SolutionTransferData(args.User, args.Used, source.Value, tank, destination, transfer.TransferAmount));
        _popup.PopupEntity(InjectorLevel(board), ent, args.User);
        return true;
    }

    private void AddInjectorVerb(Entity<GizmoCaseComponent> ent, GizmoRuntimeComponent runtime, ref GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;
        if (!runtime.Roles.ContainsKey(Role.Injector) || !InjectorAccess(ent, runtime, user) ||
            !_hands.TryGetActiveItem(user, out var active) || active is not { } item ||
            !TryComp<SolutionTransferComponent>(item, out var transfer) || !transfer.CanReceive ||
            !_solutions.TryGetRefillableSolution(item, out _, out _) || InjectorTank(runtime.Board) is not { } source ||
            source.Comp.Solution.Volume <= 0)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-injector-drain"),
            Act = () =>
            {
                if (!TryComp<GizmoRuntimeComponent>(ent, out var current) || current != runtime ||
                    !InjectorAccess(ent, current, user) || !InReach(user, ent) ||
                    !_hands.TryGetActiveItem(user, out var held) || held != item ||
                    !TryComp<SolutionTransferComponent>(item, out var container) || !container.CanReceive ||
                    container.TransferAmount <= 0 || _openable.IsClosed(item) ||
                    !_solutions.TryGetRefillableSolution(item, out var destination, out _) ||
                    Attached(current.Board, InjectorSlot) is not { } tank || InjectorTank(current.Board) is not { } stock)
                    return;

                _liquids.Transfer(new SolutionTransferData(user, tank, stock, item, destination.Value, container.TransferAmount));
                _popup.PopupEntity(InjectorLevel(current.Board), ent, user);
            },
        });
    }

    private V ReadInjector(Device ent, string part, string field)
    {
        switch (field)
        {
            case "target":
                return new V(Setting(ent, part, field).Text ?? "selected");
            case "status":
                return new V(Setting(ent, part, field).Text ?? "idle");
            case "result":
                return Flag(Setting(ent, part, "status").Text == "ok");
            case "last":
                return Setting(ent, part, field);
            case "capacity":
                return new V(InjectorCapacity);
        }

        var tank = InjectorTank(ent.Comp.Board);
        if (field == "reagents")
            return new V(tank == null ? "" : string.Join(", ", tank.Value.Comp.Solution.Contents.Take(8)
                .Select(x => $"{x.Reagent.Prototype} {x.Quantity}")));
        return field is "" or "value" or "volume" ? new V(tank?.Comp.Solution.Volume.Double() ?? 0) : V.Zero;
    }

    private void DoseInjector(Device ent, string part, double amount)
    {
        var status = TryDose(ent, part, amount);
        ent.Comp.Settings[part + ".status"] = new V(status);
        ent.Comp.Settings[part + ".last"] = status == "ok" ? new V(Math.Round(amount, 2)) : V.Zero;
    }

    private string TryDose(Device ent, string part, double amount)
    {
        if (!double.IsFinite(amount) || amount is < 0.1 or > 15 || Math.Abs(amount - Math.Round(amount, 2)) > 0.000001)
            return "dose";
        if (!Operational(ent, Comp<GizmoCaseComponent>(ent)) ||
            !ent.Comp.Net.LinkedToProcessor(ent.Comp.Parts[part]))
            return "denied";

        var board = ent.Comp.Board;
        var dose = FixedPoint2.New(Math.Round(amount, 2));
        if (Attached(board, InjectorSlot) is not { } id || !TryComp<InjectorComponent>(id, out var injector) ||
            InjectorTank(board) is not { } stock || stock.Comp.Solution.Volume < dose)
            return "empty";
        if (_useDelay.IsDelayed(id) || !Ready(ent, "inject", 0.25f))
            return "cooldown";

        var holder = Holder(ent);
        EntityUid? target = Setting(ent, part, "target").Text switch
        {
            "seat" when TryComp<StrapComponent>(ent, out var seat) && seat.BuckledEntities.Count == 1 => seat.BuckledEntities.First(),
            "holder" => holder,
            null or "selected" => ent.Comp.Target,
            _ => null,
        };
        if (target is not { } patient || TerminatingOrDeleted(patient))
            return "no_target";
        var livingTarget = HasComp<BloodstreamComponent>(patient) || HasComp<MobStateComponent>(patient);
        if (!CanEngage(ent, livingTarget))
            return "denied";
        if (_container.IsEntityInContainer(patient) || _container.IsEntityInContainer(ent.Owner) && holder != patient ||
            Transform(ent).MapID != Transform(patient).MapID || !_interact.InRangeUnobstructed(ent.Owner, patient, TouchRange))
            return "range";
        if (!_injectors.TryGizmoInjection((id, injector), ent.Owner, patient, dose))
            return "blocked";

        if (livingTarget)
            _popup.PopupEntity(Loc.GetString("gizmo-injector-prick", ("device", ent.Owner)), patient, patient);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"Gizmo {ToPrettyString(ent):gizmo} operated by {ToPrettyString(ent.Comp.Operator):operator} injected {dose}u into {ToPrettyString(patient):target}");
        return "ok";
    }
}
