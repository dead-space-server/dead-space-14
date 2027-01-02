// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Power.Components;
using Content.Server.Radiation.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Interaction;
using Content.Shared.Disposal.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Access.Components;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Stacks;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using KindId = Content.Shared.DeadSpace.Gizmo.Components.GizmoCaseKind;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Content.Shared.Conveyor;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Lathe;
using Content.Shared.Materials;
using Content.Server.Materials;
using Content.Shared.Lock;
using Content.Shared.Maps;
using Content.Shared.Movement.Pulling.Components;
using Robust.Shared.Physics.Events;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private Robust.Shared.Physics.Systems.SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedInteractionSystem _interact = default!;
    [Dependency] private MaterialStorageSystem _materials = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private LockSystem _locks = default!;
    private static readonly string[] Directions = { "south", "west", "north", "east" };
    private static readonly Vector2[] Offsets = { -Vector2.UnitY, -Vector2.UnitX, Vector2.UnitY, Vector2.UnitX };

    private bool InReach(EntityUid uid, EntityUid target) =>
        !TerminatingOrDeleted(target) && Transform(uid).MapID == Transform(target).MapID &&
        _interact.InRangeUnobstructed(uid, target, 1.65f);

    private EntityCoordinates Facing(EntityUid uid, int? facing = null)
    {
        var pos = _transform.GetMoverCoordinates(uid);
        var center = _turf.GetTileRef(pos) is { } tile ? _turf.GetTileCenter(tile) : pos;
        return center.Offset(Offsets[facing ?? Comp<GizmoCaseComponent>(uid).Facing]);
    }

    private EntityUid? At(EntityUid uid, EntityCoordinates pos, Func<EntityUid, bool> predicate)
    {
        foreach (var other in _lookup.GetEntitiesInRange(pos, 0.45f))
        {
            if (other == uid || TerminatingOrDeleted(other) || !predicate(other) ||
                _container.IsEntityInContainer(other) ||
                Vector2.DistanceSquared(_transform.ToMapCoordinates(pos).Position, _transform.GetWorldPosition(other)) > 0.49f)
                continue;
            if (InReach(uid, other))
                return other;
        }
        return null;
    }

    private bool Loose(EntityUid uid) => HasComp<ItemComponent>(uid) && !Transform(uid).Anchored &&
        !HasComp<MobStateComponent>(uid) && !HasComp<GizmoRuntimeComponent>(uid);

    private EntityUid? FrontItem(EntityUid uid) => At(uid, Facing(uid), Loose);

    private EntityUid? MachineOutput(EntityUid uid, EntityUid machine)
    {
        if (!InReach(uid, machine))
            return null;
        var pos = Transform(machine).Coordinates;
        foreach (var other in _lookup.GetEntitiesInRange(pos, 0.45f))
        {
            if (other == uid || other == machine || TerminatingOrDeleted(other) ||
                !Loose(other) || _container.IsEntityInContainer(other))
                continue;
            if (Vector2.DistanceSquared(_transform.GetWorldPosition(machine), _transform.GetWorldPosition(other)) <= 0.49f &&
                _interact.InRangeUnobstructed(uid, other, 1.65f, predicate: obstacle => obstacle == machine))
                return other;
        }
        return null;
    }

    private EntityUid? Machine(Device ent)
    {
        if (Kind(ent) == KindId.Embedded && _container.TryGetContainingContainer((ent.Owner, null, null), out var slot) &&
            slot.ID == "gizmo_control")
            return slot.Owner;
        if (Comp<GizmoCaseComponent>(ent).Machine is { } linked)
            return InReach(ent, linked) ? linked : null;
        return At(ent, Facing(ent), uid => HasComp<ApcPowerReceiverComponent>(uid) ||
            HasComp<GizmoWorkbenchComponent>(uid) || HasComp<GizmoCaseComponent>(uid) || HasComp<ConveyorComponent>(uid) ||
            HasComp<EntityStorageComponent>(uid) || HasComp<DisposalUnitComponent>(uid));
    }

    private const string ToolRack = "gizmo_tools";
    private const string BinPrefix = "gizmo_bay_";

    private string ActiveBin(EntityUid uid)
    {
        if (!TryComp<GizmoRuntimeComponent>(uid, out var r) || r.SelectedBin == "")
            return "gizmo_bin";
        return r.SelectedBin == "tools" && r.Hardware.Contains("ToolDrive") ? ToolRack : BinPrefix + r.SelectedBin;
    }

    private IEnumerable<BaseContainer> Compartments(EntityUid uid)
    {
        if (_container.TryGetContainer(uid, "gizmo_bin", out var common))
            yield return common;
        if (_container.TryGetContainer(uid, ToolRack, out var tools))
            yield return tools;
        if (!TryComp<GizmoCaseComponent>(uid, out var body))
            yield break;
        foreach (var name in body.Compartments.Keys)
            if (_container.TryGetContainer(uid, BinPrefix + name, out var storage))
                yield return storage;
    }

    private bool FitsBin(EntityUid uid, EntityUid item, BaseContainer bin)
    {
        if (bin.ID == ToolRack)
            return bin.ContainedEntities.Count < 4 && HasComp<Content.Shared.Tools.Components.ToolComponent>(item);
        if (bin.ID != "gizmo_bin" && bin.ContainedEntities.Count >= Comp<GizmoCaseComponent>(uid).Compartments
                .GetValueOrDefault(bin.ID[BinPrefix.Length..]))
            return false;
        return Compartments(uid).Where(c => c.ID != ToolRack).Sum(c => c.ContainedEntities.Count) < Capacity(uid);
    }

    private EntityUid? Cargo(EntityUid uid) =>
        _container.TryGetContainer(uid, ActiveBin(uid), out var bin) && bin.ContainedEntities.Count != 0
            ? bin.ContainedEntities[0] : null;

    private int Capacity(EntityUid uid) => MetaData(uid).EntityPrototype?.ID == "GizmoCaseSafe" ? 8 : Kind(uid) switch
    {
        KindId.Pack or KindId.Industrial or KindId.Cart => 12,
        KindId.Robot => Math.Max(1, Comp<GizmoCaseComponent>(uid).CargoSlots),
        _ => 1,
    };

    private bool Store(EntityUid uid, EntityUid item)
    {
        if (uid == item || !Loose(item) || !TryComp<GizmoCaseComponent>(uid, out var body) || body.Locked)
            return false;
        var bin = _container.EnsureContainer<Container>(uid, ActiveBin(uid));
        return FitsBin(uid, item, bin) && _container.Insert(item, bin);
    }

    private bool ReleaseCargo(EntityUid uid, EntityUid item, EntityCoordinates pos)
    {
        if (!_container.TryGetContainingContainer((item, null, null), out var storage) || storage.Owner != uid ||
            !Compartments(uid).Contains(storage) || !_container.Remove(item, storage, destination: pos))
            return false;
        if (HasComp<Robust.Shared.Physics.Components.PhysicsComponent>(item))
            _physics.WakeBody(item);
        return true;
    }

    private void HandleContact(Entity<GizmoCaseComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<GizmoRuntimeComponent>(ent, out var r))
            return;
        var item = args.Used;
        Contact((ent, r), args.User, item);
        if (MetaData(ent).EntityPrototype?.ID == "GizmoCaseSafe" && !ent.Comp.Locked &&
            !HasComp<GizmoBoardComponent>(item) && !HasComp<GizmoDiskComponent>(item) && Loose(item))
        {
            var bin = _container.EnsureContainer<Container>(ent.Owner, ActiveBin(ent.Owner));
            if (FitsBin(ent, item, bin) && _hands.TryDropIntoContainer(args.User, item, bin))
                args.Handled = true;
            return;
        }
        if (HasComp<GizmoBoardComponent>(item) || HasComp<GizmoDiskComponent>(item) ||
            !r.Roles.ContainsKey(Role.Intake) || !r.IntakeOpen || ent.Comp.Locked)
            return;
        if (r.Filter != "" && MetaData(item).EntityPrototype?.ID != r.Filter)
            return;
        args.Handled = StoreAndNotify((ent, r), item);
    }

    private void StartArm(Device ent, string part, string action, int slot = 1)
    {
        if (Kind(ent) == KindId.Robot)
        {
            StartRobotArm(ent, part, action, slot);
            return;
        }
        var r = ent.Comp;
        if (Kind(ent) != KindId.Manipulator || !Operational(ent, Comp<GizmoCaseComponent>(ent)) || r.ArmAction != "")
            return;
        var body = Comp<GizmoCaseComponent>(ent);
        body.Moving = true;
        Dirty(ent, body);
        r.ArmName = part;
        r.Error = "";
        r.ArmAction = action;
        r.FinishArm = _timing.CurTime + TimeSpan.FromSeconds(0.35);
    }

    private void CompleteArm(Device ent, GizmoCaseComponent body)
    {
        var r = ent.Comp;
        var action = r.ArmAction;
        r.ArmAction = "";
        body.Moving = false;
        if (body.Kind == KindId.Robot)
        {
            CompleteRobotArm(ent, body, action);
            return;
        }
        var cargo = Cargo(ent);
        var facing = Array.IndexOf(Directions, action);
        var result = Ev.Failed;
        if (facing >= 0)
        {
            body.Facing = facing;
            body.Machine = null;
            r.PowerGrant = null;
            result = Ev.Rotated;
        }
        else if (action is "grab" or "take" && cargo == null)
        {
            var item = action == "grab" ? FrontItem(ent) : null;
            if (action == "take" && Machine(ent) is { } machine)
            {
                if (TryComp<GizmoRuntimeComponent>(machine, out var source) && source.Roles.ContainsKey(Role.Ejector)
                    && !Comp<GizmoCaseComponent>(machine).Locked)
                    item = Cargo(machine);
                else if (HasComp<LatheComponent>(machine) || HasComp<MaterialReclaimerComponent>(machine))
                    item = MachineOutput(ent, machine);
            }
            if (item != null && Store(ent, item.Value))
                result = Ev.Grabbed;
        }
        else if (cargo is { } held)
        {
            if (action == "drop" && FrontItem(ent) == null && ClearFront(ent) && ReleaseCargo(ent, held, Facing(ent)))
                result = Ev.Released;
            if (action == "insert" && Machine(ent) is { } target && InsertCargo(ent, target, held))
                result = Ev.Released;
            if (action == "use" && Machine(ent) is { } device && HasComp<Content.Shared.Tools.Components.ToolComponent>(held) &&
                _interact.InteractUsing(ent, held, device, Transform(device).Coordinates))
                result = Ev.Ready;
        }
        r.Error = result == Ev.Failed ? action : "";
        body.Loaded = Cargo(ent) != null;
        Dirty(ent, body);
        r.Samples.Clear();
        Enqueue(ent, result, r.ArmName, "result", new V(action));
    }

    private bool ClearFront(EntityUid uid)
    {
        var pos = Facing(uid);
        return _interact.UnobstructedDistance(_transform.GetMapCoordinates(uid), _transform.ToMapCoordinates(pos),
            predicate: other => other == uid) >= 0.85f;
    }

    private bool InsertCargo(Device ent, EntityUid target, EntityUid item)
    {
        if (TryComp<ApcPowerReceiverComponent>(target, out var power) && !power.Powered)
            return false;
        if (TryComp<EntityStorageComponent>(target, out var box))
            return box.Open && !Restricted(ent, "arm") && _lockers.CanInsert(item, target, box) && _lockers.Insert(item, target, box);
        if (TryComp<DisposalUnitComponent>(target, out var unit))
            return !Restricted(ent, "station") && !Restricted(ent, "arm") && !HasComp<AccessReaderComponent>(target) &&
                unit.Container.ContainedEntities.Count == 0 && _waste.CanInsert(target, unit, item) && _waste.TryInsert(target, item, null, unit);
        if (TryComp<GizmoWorkbenchComponent>(target, out var bench))
        {
            if (HasComp<GizmoBoardComponent>(item))
                return _itemSlots.TryInsert(target, bench.BoardSlot, item, null);
            if (HasComp<GizmoSolderingIronComponent>(item))
                return _itemSlots.TryInsert(target, bench.IronSlot, item, null);
            var parts = _container.EnsureContainer<Container>(target, bench.PartsContainer);
            return (HasComp<GizmoPartComponent>(item) || HasComp<GizmoSolderComponent>(item)) &&
                parts.ContainedEntities.Count < bench.MaxStoredParts && _container.Insert(item, parts);
        }
        if (TryComp<MaterialStorageComponent>(target, out var materials) && materials.InsertOnInteract)
            return _materials.TryInsertMaterialEntity(ent, item, target, false, materials);
        return TryComp<GizmoRuntimeComponent>(target, out var other) && other.IntakeOpen &&
            other.Roles.ContainsKey(Role.Intake) && (other.Filter == "" || MetaData(item).EntityPrototype?.ID == other.Filter) &&
            StoreAndNotify((target, other), item);
    }

    private bool StoreAndNotify(Device ent, EntityUid item)
    {
        if (!Store(ent, item))
            return false;
        foreach (var port in ent.Comp.Roles[Role.Intake])
            Enqueue(ent, Ev.Enter, port, "item", new V(Name(item)), item);
        return true;
    }

    private void Collision(Entity<GizmoCaseComponent> ent, EntityUid other)
    {
        if (!TryComp<GizmoRuntimeComponent>(ent, out var r))
            return;
        if (r.Roles.ContainsKey(Role.Accelerometer))
            r.Impact = Math.Max(1f, r.LastSpeed);
        if (r.Roles.ContainsKey(Role.Acoustic))
            Noise((ent, r), other, "impact", 1);
        if (!r.Roles.ContainsKey(Role.PressurePlate) || !Loose(other) && !HasComp<MobStateComponent>(other))
            return;
        if (!r.Contacts.Add(other))
            return;
        r.Samples.Clear();
        foreach (var plate in r.Roles[Role.PressurePlate])
            Enqueue(ent, Ev.Enter, plate, "item", new V(Name(other)), other);
    }

    private void EndContact(Device ent, ref EndCollideEvent args)
    {
        if (ent.Comp.Contacts.Remove(args.OtherEntity))
            NotifyPlateLeave(ent, 1);
    }

    private void NotifyPlateLeave(Device ent, int count)
    {
        ent.Comp.Samples.Clear();
        foreach (var plate in ent.Comp.Roles[Role.PressurePlate])
            for (var i = 0; i < count; i++)
                Enqueue(ent, Ev.Leave, plate);
    }

    private void Belt(Device ent, string command)
    {
        if (!Ready(ent, "$belt", 0.1f))
            return;
        var port = command switch { "forward" => "Forward", "reverse" => "Reverse", "stop" => "Off", _ => "" };
        if (port == "")
            return;
        if (Machine(ent) is { } uid && HasComp<ConveyorComponent>(uid))
        {
            var ev = new SignalReceivedEvent(port, ent.Owner);
            RaiseLocalEvent(uid, ref ev);
        }
        _deviceLink.InvokePort(ent, "Gizmo" + port);
    }

    private void SamplePresence(Device ent)
    {
        var r = ent.Comp;
        if (!r.Roles.TryGetValue(Role.Presence, out var sensors))
            return;
        EntityUid? printer = null;
        var current = At(ent, Facing(ent), uid =>
        {
            if (HasComp<LatheComponent>(uid))
                printer = uid;
            return Loose(uid) || HasComp<MobStateComponent>(uid);
        });
        if (current == null && printer is { } source)
            current = MachineOutput(ent, source);
        if (current == r.Observed)
            return;
        var old = r.Observed;
        r.Observed = current;
        r.Samples.Clear();
        foreach (var name in sensors)
        {
            if (old != null)
                Enqueue(ent, Ev.Leave, name);
            Propagate(ent, name, current == null ? 0 : 1);
            if (current != null)
                Enqueue(ent, Ev.Enter, name, "item", new V(Name(current.Value)), current);
        }
    }
}
