// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Server.Power.Components;
using Content.Shared.Access.Components;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Doors.Components;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Paper;
using Content.Shared.Power.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private SharedEntityStorageSystem _lockers = default!;
    private readonly Dictionary<EntityUid, (EntityUid Device, TimeSpan Until)> _reservations = new();
    private TimeSpan _nextPrune;

    private void SetupAutomation(Device device, GizmoBoardComponent board)
    {
        var r = device.Comp;
        ConfigureHardware(device, board);
        if (board.Interface.Length != 0 &&
            GizmoLayout.TryParse(board.Interface, out var panel, out _, r.Hardware.Contains("GraphicsCpu")))
        {
            r.Layout = panel;
            r.Shortcuts = panel.Elements.Where(n => n.Kind == "action").ToArray();
            r.PanelPage = panel.FirstPage;
            InstallDisplay(device);
        }
        if (r.Vm is not { } vm)
            return;
        foreach (var (id, value) in board.Parameters)
            vm.SetConfig(id, value);
    }

    private void StopAutomation(Device device)
    {
        if (device.Comp.NoteSource is { } sound)
            device.Comp.NoteSource = _audio.Stop(sound);
        if (device.Comp.Cycle != null)
            EndCycle(device, "cancelled");
        device.Comp.Vm?.CancelWait();
        if (device.Comp.ArmWork is { } job)
            _jobs.Cancel(job.Id);
        if (TryComp<GizmoCaseComponent>(device, out var kit))
        {
            if (kit.Magnetic && !TerminatingOrDeleted(device))
                _transform.Unanchor(device);
            kit.Magnetic = kit.Guard = false;
            kit.Pose = kit.Eyes = kit.Grip = "";
            Array.Fill(kit.Projections, "");
            device.Comp.BlinkEnd = default;
            Dirty(device.Owner, kit);
            _movement.RefreshMovementSpeedModifiers(device);
        }
        if (device.Comp.Speed != 1)
        {
            device.Comp.Speed = 1;
            _movement.RefreshMovementSpeedModifiers(device);
        }
        ClearAttachments(device);
    }

    private bool Module(Device dev, Role role, out string part)
    {
        foreach (var id in PartsOf(dev, role))
        {
            if (!dev.Comp.Net.LinkedToProcessor(dev.Comp.Parts[id]))
                continue;
            part = id;
            return true;
        }
        part = "";
        return false;
    }

    private void AutomationTick(Device dev, GizmoCaseComponent body, TimeSpan now)
    {
        var r = dev.Comp;
        if (now < r.NextJob)
            return;
        r.NextJob = now + TimeSpan.FromSeconds(0.5);
        if (_reservations.Count > 0 && now >= _nextPrune)
        {
            _nextPrune = now + TimeSpan.FromSeconds(5);
            foreach (var (uid, lockInfo) in _reservations.ToArray())
                if (now >= lockInfo.Until || TerminatingOrDeleted(uid) || !HasComp<GizmoRuntimeComponent>(lockInfo.Device))
                    _reservations.Remove(uid);
        }
        KitTick(dev, body, now);
        HardwareTick(dev, body, now);
        if (body.Kind != GizmoCaseKind.Robot || r.Motor == "" || PilotedByMind(dev) || r.Tripped || Restricted(dev, "move"))
            return;
        if ((r.AutoDock || r.ForceDock || r.Dock != null) && ChargeRoute(dev))
            return;
        if (r.ArmAction != "" || r.ArmWork != null || !r.Arrived && r.Drive != GizmoDriveMode.Stop)
            return;
        while (r.Jobs.TryDequeue(out var target, out _))
        {
            if (TerminatingOrDeleted(target) || !PointInRange(dev.Owner, Transform(target).Coordinates))
                continue;
            MoveTo(dev, target, null);
            break;
        }
    }

    private void MoveTo(Device dev, EntityUid? target, EntityCoordinates? coordinates, bool reverse = false)
    {
        var r = dev.Comp;
        if (r.Motor == "" || !Module(dev, Role.Motor, out var motor) || PilotedByMind(dev) || Restricted(dev, "move"))
            return;
        r.Target = target;
        r.Destination = coordinates;
        r.Samples.Clear();
        r.Arrived = false;
        r.NextDrive = TimeSpan.Zero;
        Drive(dev, motor, GizmoDriveMode.Selected);
        SetMedicReverse(dev, reverse && r.Drive == GizmoDriveMode.Selected);
    }

    private static V Vector(Vector2 pos)
    {
        var data = new GizmoArray(2, 0, 1);
        data.Cells[0] = new V(pos.X);
        data.Cells[1] = new V(pos.Y);
        return new V(data);
    }

    private bool ChargeRoute(Device dev)
    {
        var r = dev.Comp;
        if (!HasComp<GizmoChargingComponent>(dev) || !TryComp<BatteryComponent>(dev, out var battery))
            return false;
        var level = _battery.GetChargeLevel((dev, battery));
        if (r.Dock == null)
        {
            if (!r.ForceDock && level > 0.18 || !Ready(dev, "dock", 4f))
                return false;
            var here = _transform.GetWorldPosition(dev);
            foreach (var unit in _lookup.GetEntitiesInRange<ChargerComponent>(Transform(dev).Coordinates, 12f)
                         .Where(c => c.Comp.SlotId == "entity_storage" && TryComp<EntityStorageComponent>(c, out var dockStorage) &&
                             dockStorage.Contents.ContainedEntities.Count == 0 && (!TryComp<ApcPowerReceiverComponent>(c, out var p) || p.Powered))
                         .OrderBy(c => Vector2.DistanceSquared(here, _transform.GetWorldPosition(c))))
            {
                r.PreviousMode = r.Drive;
                r.PreviousTarget = r.Target;
                r.PreviousDestination = r.Destination;
                r.NavigationError = "";
                r.Dock = unit.Owner;
                MoveTo(dev, unit.Owner, null);
                break;
            }
        }
        if (r.Dock is not { } dock)
            return false;
        var arrived = HasComp<InsideChargerComponent>(dev);
        if (arrived && r.UnloadDock && HasComp<GizmoDockComponent>(dock))
        {
            UnloadDock(dev, dock);
            r.UnloadDock = false;
        }
        if (level >= 0.95 && (!r.ForceDock || arrived) || !TryComp<ChargerComponent>(dock, out var charger) || r.NavigationError != "" ||
            TryComp<ApcPowerReceiverComponent>(dock, out var power) && !power.Powered)
        {
            if (TryComp<EntityStorageComponent>(dock, out var dockStorage) && dockStorage.Contents.Contains(dev.Owner))
                _lockers.TryOpenStorage(dev, dock, true);
            r.Dock = null;
            r.ForceDock = false;
            r.Target = r.PreviousTarget is { } previous && !TerminatingOrDeleted(previous) ? previous : null;
            r.Destination = r.PreviousDestination is { } destination && destination.IsValid(EntityManager) ? destination : null;
            r.PreviousDestination = null;
            Enqueue(dev, Ev.Event, "undocked", "value", new V(level));
            r.Arrived = false;
            Drive(dev, r.Motor, r.PreviousMode);
            return false;
        }
        if (InReach(dev, dock) && !HasComp<InsideChargerComponent>(dev) && TryComp<EntityStorageComponent>(dock, out var bay))
        {
            if (bay.Open)
                _lockers.TryCloseStorage(dock, dev);
            if (bay.Open || !_lockers.CanOpen(dev, dock, true, bay) || !_lockers.CanInsert(dev, dock, bay) ||
                !_lockers.Insert(dev, dock, bay))
                r.NavigationError = "DOCK_BUSY";
            else
            {
                _steering.Unregister(dev);
                Enqueue(dev, Ev.Event, "docked", "value", new V(level));
            }
        }
        return true;
    }

    private V Execute(Device dev, string command, V[] args)
    {
        if (TerminatingOrDeleted(dev) || !AccessWorld(dev.Comp) || dev.Comp.Tripped)
            return V.Zero;
        var r = dev.Comp;
        if (command is "network" or "publish" or "fetch" or "call" or "bus" or "atomic" or "compare" or "reply" && Restricted(dev, "radio") ||
            command is "move" or "turn" or "queue" or "seek" or "dock" or "speed" && Restricted(dev, "move") ||
            command is "wire" or "machine" or "station" or "lightgroup" && Restricted(dev, "station") ||
            command is "tone" or "note" && Restricted(dev, "audio"))
            return V.Zero;
        var a = args.ElementAtOrDefault(0);
        var b = args.ElementAtOrDefault(1);
        var c = args.ElementAtOrDefault(2);
        var text = a.ToString();
        var key = b.ToString();
        var current = r.Target;
        bool HasPart(Role role) => Module(dev, role, out _) &&
            (role != Role.Arm || !Restricted(dev, "arm") && !PilotedByMind(dev) && r.ArmWork == null && r.ArmAction == "");
        bool Visible(EntityUid id) => !TerminatingOrDeleted(id) && !_container.IsEntityInContainer(id) &&
            (id == dev.Owner || _examine.InRangeUnOccluded(dev, id, 7f));
        Vector2? Pos(V item)
        {
            if (item.List is { Length: 2 } v)
                return new Vector2((float) v.Cells[0].AsNumber(), (float) v.Cells[1].AsNumber());
            return item.Object is { } uid && Visible(uid) ? _transform.GetWorldPosition(uid) : null;
        }
        var here = _transform.GetWorldPosition(dev);
        switch (command)
        {
            case "sleep": return Sleep(r, text);
            case "notify": return Notify(dev, text, b, args.Length > 2 ? c : new V(100));
            case "eventuser":
                return (r.EventUser ?? r.PanelUser) is { } actor && !TerminatingOrDeleted(actor) && !Restricted(dev, "people")
                    ? new V(actor) : V.Zero;
            case "eventitem":
                return r.EventItem is { } objectId && !TerminatingOrDeleted(objectId) ? new V(objectId) : V.Zero;
            case "actor":
                return r.PanelUser is { } user ? new V(user) : V.Zero;
            case "input": return text == "cancelled" ? Flag(r.PanelCancelled) : new V(r.PanelInput);
            case "access":
                var person = r.PanelUser;
                return Flag(person != null && a.Object == person && _idCard.TryFindIdCard(person.Value, out var card) &&
                    TryComp<AccessComponent>(card.Owner, out var access) && access.Enabled &&
                    access.Tags.Any(tag => tag.ToString() == key));
            case "page":
                var page = args.Length > 1 ? key : text;
                if (r.Layout is not { } panel || !panel.Pages.Contains(page) || r.PanelUser is not { } viewer ||
                    _viewers.FirstOrDefault(pair => pair.Value.Device.Owner == dev.Owner && pair.Key.User == viewer).Value is not { } session)
                    return V.Zero;
                if (panel.Mode == "personal")
                    session.Page = page;
                else
                    r.PanelPage = page;
                return V.One;
            case "led" when args.Length == 1 && TryComp<GizmoPanelComponent>(dev, out var display) && display.Wall:
                return SetPanelLed(r, text);
            case "screen" when r.Layout?.Bindings.Contains(text) == true:
                if (args.Length > 2)
                {
                    if (c.ToString() != "personal" || r.PanelUser is not { } visitor || key.Length > 96 ||
                        !GizmoLayout.PlainText(key) || _viewers.FirstOrDefault(pair => pair.Value.Device.Owner == dev.Owner &&
                            pair.Key.User == visitor).Value is not { } window)
                        return V.Zero;
                    window.Personal[text] = key;
                    return V.One;
                }
                r.Fields[text] = key;
                return V.One;
            case "task":
                r.Task = text[..Math.Min(text.Length, 48)];
                return V.One;
            case "face" when Kind(dev) == GizmoCaseKind.Robot:
                r.Face = text switch
                {
                    "happy" => "(^_^)", "sad" => "(T_T)", "angry" => "(>_<)", "confused" => "(o_O)",
                    "sleep" => "(-_-) zZ", "error" => "(X_X)", _ => "(o_o)",
                };
                if (Ready(dev, "face", 3f))
                    _popup.PopupEntity(r.Face, dev);
                return V.One;
            case "speed" when HasPart(Role.Motor) && Kind(dev) == GizmoCaseKind.Robot && Ready(dev, "speed", 0.5f):
                r.Speed = Math.Clamp((float) a.AsNumber(), 0.1f, 1f);
                _movement.RefreshMovementSpeedModifiers(dev);
                _movement.RefreshWeightlessModifiers(dev);
                return new V(r.Speed);
            case "dock" when HasPart(Role.Motor):
                if (a.ToString() == "now")
                {
                    if (!HasComp<GizmoChargingComponent>(dev))
                        return V.Zero;
                    r.ForceDock = true;
                    r.UnloadDock = b.ToString() == "unload";
                    return V.One;
                }
                r.UnloadDock = a.Truthy && b.ToString() == "unload";
                r.AutoDock = a.Truthy;
                return Flag(r.AutoDock);
            case "turn" when HasPart(Role.Motor) && Kind(dev) == GizmoCaseKind.Robot && !PilotedByMind(dev) && Ready(dev, "turn", 0.15f):
                _transform.SetLocalRotation(dev, Transform(dev).LocalRotation +
                    Angle.FromDegrees(text == "right" ? -90 : text == "left" ? 90 : a.AsNumber() % 360));
                return V.One;
            case "localpos" when HasPart(Role.Gps) && Pos(a) is { } pos:
                return Vector((-_transform.GetWorldRotation(dev)).RotateVec(pos - here));
            case "worldpos" when HasPart(Role.Gps) && Pos(a) is { } offset:
                return Vector(here + _transform.GetWorldRotation(dev).RotateVec(offset));
            case "position" when HasPart(Role.Gps):
                return args.Length == 0 ? Vector(here) : Pos(a) is { } p ? Vector(p) : V.Zero;
            case "vector": return Vector(new Vector2((float) a.AsNumber(), (float) b.AsNumber()));
            case "distance" when Pos(a) is { } start && Pos(b) is { } end: return new V(Vector2.Distance(start, end));
            case "move" when HasPart(Role.Motor):
                if (a.Object is { } goal && goal != dev.Owner && Visible(goal))
                    MoveTo(dev, goal, null);
                else
                {
                    var dest = Pos(a);
                    var reverse = false;
                    if (text is "left" or "right" or "back" or "forward")
                    {
                        var angle = _transform.GetWorldRotation(dev) + Angle.FromDegrees(text switch
                        {
                            "left" => 90, "right" => -90, "back" => 180, _ => 0,
                        });
                        var distance = Math.Clamp((float) b.AsNumber(), -12, 12);
                        reverse = text == "back" && distance > 0 || text == "forward" && distance < 0;
                        dest = here + angle.ToWorldVec() * distance;
                    }
                    if (dest is not { } point || !float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
                        Vector2.DistanceSquared(here, point) > 225)
                        return V.Zero;
                    MoveTo(dev, null, NavigationPoint(new MapCoordinates(point, Transform(dev).MapID)), reverse);
                }
                return V.One;
            case "valid": return Flag(a.Object is { } obj && Visible(obj));
            case "select":
                if (a.Object is not { } selection || !Visible(selection))
                    return V.Zero;
                r.Target = selection;
                r.Destination = null;
                r.Samples.Clear();
                return V.One;
            case "queue" when r.Jobs.Count < 16 && a.Object is { } job && Visible(job):
                var rank = r.Hardware.Contains("Priority") ? (int) Math.Clamp(b.AsNumber(), -100, 100) : 0;
                r.Jobs.Enqueue(job, (-rank, ++r.JobOrder));
                return new V(r.Jobs.Count);
            case "remember" when r.Memory.Count < 16 && text.Length <= 24 && b.Object is { } seen && Visible(seen):
                r.Memory[text] = seen;
                return V.One;
            case "recall" when r.Memory.TryGetValue(text, out var known) && !TerminatingOrDeleted(known):
                return new V(known);
            case "scan" or "filter" when HasPart(Role.ViewSensor) && Ready(dev, command, 0.1f):
                var result = new Dictionary<string, V>();
                IEnumerable<EntityUid> source = text is "mob" or "human" ? View(dev) : Objects(dev);
                if (command == "filter")
                    source = a.Group?.Values.Where(v => v.Object != null).Select(v => v.Object!.Value) ?? [];
                foreach (var id in source.Take(32))
                {
                    if (!Visible(id))
                        continue;
                    var proto = MetaData(id).EntityPrototype?.ID ?? "";
                    if (command == "filter" ? Property(dev, id, key).ToString() != c.ToString() :
                        text is not ("object" or "mob") && !(text == "human" && proto == "MobHuman") && ObjectKind(id) != text &&
                        !(text == "tool" && HasComp<Content.Shared.Tools.Components.ToolComponent>(id)) && proto != text)
                        continue;
                    result["e" + id] = new V(id);
                }
                return new V(result);
            case "property" when a.Object is { } subject && Visible(subject): return Property(dev, subject, key);
            case "reserve" or "unreserve" when a.Object is { } product && HasPart(Role.Wireless) &&
                Visible(product) && ServerOnGrid(Transform(dev).GridUid):
                var now = _timing.CurTime;
                if (_reservations.TryGetValue(product, out var claim) && claim.Device != dev.Owner && claim.Until > now)
                    return V.Zero;
                if (command == "unreserve")
                    return Flag(_reservations.Remove(product));
                if (_reservations.Count >= 512)
                    return V.Zero;
                _reservations[product] = (dev.Owner, now + TimeSpan.FromSeconds(20));
                return V.One;
            case "openbox" when HasPart(Role.Arm) && current is { } box && InReach(dev, box) &&
                HasComp<EntityStorageComponent>(box) && Ready(dev, "locker", 0.5f):
                return Flag(_lockers.TryOpenStorage(dev, box, true));
            case "stow" when HasPart(Role.Arm) && current is { } container && InReach(dev, container) &&
                TryComp<EntityStorageComponent>(container, out var storage) && !storage.Open && _lockers.CanOpen(dev, container, true, storage) && Held(dev) is { } held &&
                _lockers.CanInsert(held, container, storage) && _hands.TryDrop(dev.Owner, held):
                return Flag(_lockers.Insert(held, container, storage));
            case "retrieve" when HasPart(Role.Arm) && current is { } locker && InReach(dev, locker) &&
                TryComp<EntityStorageComponent>(locker, out var open) && !open.Open && _lockers.CanOpen(dev, locker, true, open) && Held(dev) == null:
                var pick = open.Contents.ContainedEntities.FirstOrDefault(Loose);
                return Flag(pick != default && _lockers.TryOpenStorage(dev, locker, true) && InReach(dev, pick) && _hands.TryPickup(dev, pick, RobotHand));
        }
        return InteractionCall(dev, command, args) ?? KitCall(dev, command, args) ?? PeripheralCall(dev, command, args);
    }

    private V Property(Device dev, EntityUid id, string field)
    {
        return field switch
        {
            "id" or "type" => new V(MetaData(id).EntityPrototype?.ID ?? ""),
            "name" => new V(Name(id)),
            "kind" => new V(ObjectKind(id)),
            "distance" => new V(Vector2.Distance(_transform.GetWorldPosition(dev), _transform.GetWorldPosition(id))),
            "mass" when TryComp<PhysicsComponent>(id, out var phys) => new V(phys.Mass),
            "paper" when Module(dev, Role.ItemScanner, out _) && InReach(dev, id) && TryComp<PaperComponent>(id, out var paper) =>
                new V(paper.Content[..Math.Min(paper.Content.Length, 256)]),
            "damage" when Module(dev, Role.Diagnostics, out _) && TryComp<DamageableComponent>(id, out var health) =>
                new V(health.TotalDamage.Double()),
            "alive" when HasComp<MobStateComponent>(id) => Flag(_mobState.IsAlive(id)),
            "open" when TryComp<DoorComponent>(id, out var door) => Flag(door.State == DoorState.Open),
            _ => V.Zero,
        };
    }
}
