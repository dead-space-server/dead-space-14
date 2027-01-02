// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Power.Components;
using Content.Server.Radiation.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Interaction;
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
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.GameTicking;
using Content.Shared.Lathe;
using Content.Shared.Materials;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Physics.Components;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedGameTicker _ticker = default!;
    [Dependency] private Content.Server.Fluids.EntitySystems.PuddleSystem _puddles = default!;

    private static V Flag(bool value) => value ? V.One : V.Zero;

    private EntityUid? Puddle(EntityUid uid) => _turf.GetTileRef(_transform.GetMoverCoordinates(uid)) is { } tile &&
        _puddles.TryGetPuddle(tile, out var puddle) ? puddle : null;

    private void Poll(Device ent)
    {
        var r = ent.Comp;
        var now = _timing.CurTime;
        if (r.Contacts.Count > 0)
        {
            var removed = r.Contacts.RemoveWhere(uid => TerminatingOrDeleted(uid));
            if (removed > 0)
                NotifyPlateLeave(ent, removed);
        }
        if (r.Roles.ContainsKey(Role.AtmosSensor))
        {
            var pressure = _atmos.GetContainingMixture(ent.Owner)?.Pressure ?? 0;
            r.PressureDelta = pressure - (r.Pressure ?? pressure);
            r.Pressure = pressure;
        }
        if (r.Roles.ContainsKey(Role.Dosimeter) && TryComp<RadiationReceiverComponent>(ent, out var receiver))
            r.Dose += receiver.CurrentRadiation * 0.5f;
        if (r.Roles.ContainsKey(Role.Accelerometer))
        {
            var speed = TryComp<PhysicsComponent>(Holder(ent) ?? ent.Owner, out var physics) ? physics.LinearVelocity.Length() : 0;
            r.Acceleration = (speed - r.LastSpeed) * 2;
            r.LastSpeed = speed;
        }
        foreach (var (role, names) in r.Roles)
        {
            if (role is not (Role.Acoustic or Role.Dosimeter or Role.PressurePlate or Role.AtmosSensor or Role.Accelerometer
                or Role.LiquidSensor or Role.Illuminance or Role.Rangefinder or Role.EmpSensor or Role.FloorSensor
                or Role.ItemScanner or Role.ReagentScanner or Role.Diagnostics or Role.Energy or Role.Puller or Role.Machine or Role.Direction))
                continue;
            foreach (var name in names)
            {
                if (role == Role.Machine)
                {
                    if (!AccessWorld(r))
                        break;
                    var ready = MachineReady(ent);
                    if (ready && r.Inputs[name] == 0)
                        Enqueue(ent, Ev.Ready, name);
                    Propagate(ent, name, ready ? 1 : 0);
                    continue;
                }
                var field = Setting(ent, name, "field").Text ?? "";
                var value = Read(ent, name, field);
                var number = value.IsText ? value.Truthy ? 1 : 0 : value.AsNumber();
                if (r.Settings.TryGetValue(name + ".low", out var low))
                {
                    var high = r.Settings.GetValueOrDefault(name + ".high", low);
                    number = number < low.AsNumber() ? 1 : number > high.AsNumber() ? 0 : r.Inputs[name];
                }
                if (role == Role.Puller && number == 0 && r.Inputs[name] != 0)
                    Enqueue(ent, Ev.Released, name);
                Propagate(ent, name, number);
            }
        }
        if (now - r.LastNoise > TimeSpan.FromSeconds(1))
            r.NoiseLevel = 0;
        r.Emp = 0;
        r.Impact = 0;
    }

    private bool MachineReady(Device ent)
    {
        if (Machine(ent) is not { } target || TryComp<ApcPowerReceiverComponent>(target, out var power) && !power.Powered)
            return false;
        if (HasComp<LatheComponent>(target))
            return MachineOutput(ent, target) != null;
        if (TryComp<GizmoWorkbenchComponent>(target, out var bench))
            return !_container.TryGetContainer(target, bench.PartsContainer, out var store) || store.ContainedEntities.Count < bench.MaxStoredParts;
        return Cargo(target) != null;
    }

    private V ModuleRead(Device ent, string part, Role role, string field)
    {
        var r = ent.Comp;
        var body = Comp<GizmoCaseComponent>(ent);
        var now = _timing.CurTime;
        switch (role)
        {
            case Role.Arm:
                var item = body.Kind == KindId.Robot ? Held(ent) : Cargo(ent);
                return field switch
                {
                    "id" => new V(item is { } held ? MetaData(held).EntityPrototype?.ID ?? "" : ""),
                    "item" => new V(item is { } id ? Name(id) : ""),
                    "count" => new V(item is { } uid ? TryComp<StackComponent>(uid, out var stack) ? stack.Count : 1 : 0),
                    "busy" => Flag(r.ArmAction != "" || r.ArmWork != null),
                    "error" => new V(r.Error),
                    "direction" => new V(Directions[body.Facing]),
                    _ => Flag(item != null),
                };
            case Role.Machine:
                if (!AccessWorld(r) || Machine(ent) is not { } machine)
                    return V.Zero;
                return field switch
                {
                    "busy" => Flag(TryComp<LatheComponent>(machine, out var lathe) && lathe.CurrentRecipe != null),
                    "name" => new V(Name(machine)),
                    "powered" => Flag(!TryComp<ApcPowerReceiverComponent>(machine, out var power) || power.Powered),
                    "full" => Flag(HasComp<GizmoWorkbenchComponent>(machine) && !MachineReady(ent)),
                    _ => Flag(MachineReady(ent)),
                };
            case Role.Light:
            case Role.Button:
            case Role.Microphone:
                return new V(ReadInput(ent, part));
            case Role.Sensor:
                return field == "count" ? Setting(ent, part, "count") : new V(ReadInput(ent, part));
            case Role.Presence:
                if (field == "direction")
                    return new V(Directions[body.Facing]);
                if (r.Observed is not { } observed || TerminatingOrDeleted(observed))
                    return V.Zero;
                return field switch
                {
                    "name" => new V(Name(observed)),
                    "count" => new V(TryComp<StackComponent>(observed, out var amount) ? amount.Count : 1),
                    _ => V.One,
                };
            case Role.PressurePlate:
                return field == "count" ? new V(r.Contacts.Count) : Flag(r.Contacts.Count != 0);
            case Role.Touch:
                if (field is "id" or "type")
                {
                    if (r.TouchObject is not { } touched || TerminatingOrDeleted(touched))
                        return new V("");
                    return new V(field == "id" ? GetNetEntity(touched).ToString() : MetaData(touched).EntityPrototype?.ID ?? "");
                }
                return new V(field == "item" ? r.TouchItem : r.TouchUser);
            case Role.Acoustic:
                return field switch { "angle" => new V(r.NoiseAngle), "kind" => new V(r.Noise), _ => new V(r.NoiseLevel) };
            case Role.Accelerometer:
                return new V(field switch { "acceleration" => r.Acceleration, "impact" => r.Impact, "thrown" => r.Thrown, _ => r.LastSpeed });
            case Role.Gyroscope:
                return new V(Math.Round(_transform.GetWorldRotation(Holder(ent) ?? ent.Owner).Theta * 180 / Math.PI));
            case Role.EmpSensor:
                return new V(field == "count" ? r.EmpCount : r.Emp);
            case Role.Dosimeter:
                return new V(field == "dose" ? r.Dose : TryComp<RadiationReceiverComponent>(ent, out var rad) ? rad.CurrentRadiation : 0);
            case Role.LiquidSensor:
                if (Puddle(ent) is not { } puddle || !_solutions.TryGetSolution(puddle, "puddle", out _, out var solution))
                    return V.Zero;
                return field == "list" ? new V(string.Join(",", solution.Contents.Select(x => x.Reagent.Prototype))) : new V(solution.Volume.Float());
            case Role.FloorSensor:
                if (_turf.GetTileRef(_transform.GetMoverCoordinates(ent)) is not { } tile)
                    return field == "space" ? V.One : V.Zero;
                var floor = _turf.GetContentTileDefinition(tile).ID;
                return field switch
                {
                    "space" => Flag(_turf.IsSpace(tile)),
                    "damage" => Flag(floor.Contains("Damaged", StringComparison.OrdinalIgnoreCase) ||
                        floor.Contains("Broken", StringComparison.OrdinalIgnoreCase)),
                    "grille" => Flag(floor.Contains("Grating", StringComparison.OrdinalIgnoreCase)),
                    _ => new V(floor),
                };
            case Role.Rangefinder:
                var origin = _transform.GetMapCoordinates(ent);
                var direction = Transform(ent).GridUid is { } grid ? _transform.GetWorldRotation(grid).RotateVec(Offsets[body.Facing]) : Offsets[body.Facing];
                return new V(Math.Round(_interact.UnobstructedDistance(origin, origin.Offset(direction * 8), predicate: x => x == ent.Owner), 2));
            case Role.Illuminance:
                var intensity = 0f;
                foreach (var lamp in _lookup.GetEntitiesInRange<PointLightComponent>(_transform.GetMoverCoordinates(ent), 7f))
                {
                    if (lamp.Owner == ent.Owner || !lamp.Comp.Enabled)
                        continue;
                    var distance = Vector2.Distance(_transform.GetWorldPosition(ent), _transform.GetWorldPosition(lamp));
                    intensity += lamp.Comp.Energy * Math.Max(0, 1 - distance / Math.Max(0.1f, lamp.Comp.Radius));
                }
                return new V(Math.Round(intensity, 2));
            case Role.Energy:
            case Role.Diagnostics:
                var device = Machine(ent) ?? ent.Owner;
                return field switch
                {
                    "charge" => new V(TryComp<BatteryComponent>(device, out var cell) ? _battery.GetCharge((device, cell)) : 0),
                    "load" => new V(TryComp<ApcPowerReceiverComponent>(device, out var supply) ? supply.Load : 0),
                    "damage" => new V(TryComp<DamageableComponent>(device, out var dmg) ? dmg.TotalDamage.Double() : 0),
                    "infected" => Flag(HasComp<GizmoVirusComponent>(device)),
                    "virus" => new V(TryComp<GizmoVirusComponent>(device, out var virus) ? virus.Kind.ToString() : ""),
                    "broken" => Flag(HasComp<MachineMalfunctionComponent>(device)),
                    _ => Flag(TryComp<ApcPowerReceiverComponent>(device, out var electricity) && electricity.Powered),
                };
            case Role.ItemScanner:
            case Role.Barcode:
                if ((Held(ent) ?? Cargo(ent) ?? ValidTarget(ent, 1.65f) ?? FrontItem(ent)) is not { } scanned || !TryComp<ItemComponent>(scanned, out var info))
                    return V.Zero;
                if (role == Role.Barcode)
                    return new V(TryComp<GizmoMarkComponent>(scanned, out var mark) ? mark.Code : "");
                return field switch
                {
                    "id" => new V(MetaData(scanned).EntityPrototype?.ID ?? ""),
                    "size" => new V((string) info.Size),
                    "weight" => new V(_proto.Index(info.Size).Weight),
                    "color" => SampleColor(scanned),
                    "clothing" => new V(TryComp<Content.Shared.Clothing.Components.ClothingComponent>(scanned, out var clothing)
                        ? clothing.Slots.ToString() : ""),
                    "label" => new V(TryComp<Content.Shared.Labels.Components.LabelComponent>(scanned, out var sticker) &&
                        sticker.Examinable ? sticker.CurrentLabel ?? "" : ""),
                    "wires" => new V(TryComp<Content.Shared.Wires.WiresPanelComponent>(scanned, out var panel) &&
                        panel.Visible && panel.Open && TryComp<Content.Server.Wires.WiresComponent>(scanned, out var wires)
                        ? wires.LayoutId.ToString() : ""),
                    "contents" => VisibleContents(ent, scanned),
                    "anchored" => Flag(Transform(scanned).Anchored),
                    "tool" => Flag(HasComp<Content.Shared.Tools.Components.ToolComponent>(scanned)),
                    "text" => new V(TryComp<Content.Shared.Paper.PaperComponent>(scanned, out var paper) ? paper.Content : ""),
                    "charge" => new V(TryComp<BatteryComponent>(scanned, out var battery) ? Math.Round(_battery.GetChargeLevel((scanned, battery)) * 100) : 0),
                    "damage" => new V(TryComp<DamageableComponent>(scanned, out var damage) ? damage.TotalDamage.Double() : 0),
                    "count" => new V(TryComp<StackComponent>(scanned, out var amount) ? amount.Count : 1),
                    "material" => new V(TryComp<PhysicalCompositionComponent>(scanned, out var materials)
                        ? string.Join(",", materials.MaterialComposition.Keys) : ""),
                    _ => new V(Name(scanned)),
                };
            case Role.Contents:
            case Role.Counter:
                var limit = ActiveBin(ent) == ToolRack ? 4 : body.Compartments.GetValueOrDefault(r.SelectedBin, Capacity(ent));
                if (field == "capacity")
                    return new V(limit);
                var used = Compartments(ent).Where(c => c.ID != ToolRack).Sum(c => c.ContainedEntities.Count);
                var available = ActiveBin(ent) == ToolRack ? 4 : Math.Max(0, Capacity(ent) - used);
                if (!_container.TryGetContainer(ent, ActiveBin(ent), out var bin))
                    return field == "free" ? new V(Math.Min(available, limit)) : V.Zero;
                if (field.StartsWith("slot:") && int.TryParse(field.AsSpan(5), out var slot))
                    return new V(slot > 0 && slot <= bin.ContainedEntities.Count ? Name(bin.ContainedEntities.ElementAt(slot - 1)) : "");
                if (field.StartsWith("find:"))
                {
                    var index = 0;
                    foreach (var cargo in bin.ContainedEntities)
                    {
                        index++;
                        if (string.Equals(MetaData(cargo).EntityPrototype?.ID, field[5..], StringComparison.OrdinalIgnoreCase))
                            return new V(index);
                    }
                    return V.Zero;
                }
                if (field == "list")
                    return new V(string.Join(",", bin.ContainedEntities.Select(Name)));
                return new V(field == "free" ? Math.Min(available, limit - bin.ContainedEntities.Count) : bin.ContainedEntities.Count);
            case Role.Clock:
                return field == "shift" ? new V(Math.Floor(_ticker.RoundDuration().TotalSeconds)) :
                    new V(now.ToString(@"hh\:mm\:ss"));
            case Role.Eeprom:
            case Role.Disk:
                return Memory(ent, part, role) is { } memory ? new V(memory.GetValueOrDefault(part + "." + field, "")) : V.Zero;
            case Role.Logger:
                return new V(string.Join("\n", r.Journal));
            case Role.Ram:
                return new V(r.Vm?.VariableLimit ?? 0);
            case Role.Motor:
                return field switch
                {
                    "seat" => HasComp<GizmoMedicComponent>(ent) ? new V(r.SeatMode) : V.Zero,
                    "occupied" => Flag(TryComp<GizmoMedicComponent>(ent, out var chair) && chair.Occupied),
                    "reclined" => Flag(TryComp<GizmoMedicComponent>(ent, out var seat) && seat.Reclined),
                    "arrived" => Flag(r.Arrived),
                    "speed" => new V(TryComp<PhysicsComponent>(ent, out var chassis) ? Math.Round(chassis.LinearVelocity.Length(), 2) : 0),
                    "flying" => Flag(r.Flying),
                    "charge" => ReadCharge(ent, ""),
                    "capacity" => new V(Capacity(ent)),
                    "error" => new V(r.NavigationError),
                    _ => new V(r.Drive.ToString().ToLowerInvariant()),
                };
            case Role.Puller:
                return Flag(TryComp<PullerComponent>(ent, out var puller) && puller.Pulling != null);
            case Role.RemoteCamera:
                return Flag(TryComp<SurveillanceCameraComponent>(ent, out var camera) && camera.Active);
            case Role.Mmi:
                return Flag(PilotedByMind(ent));
            case Role.Recorder:
                return new V(r.Clips.GetValueOrDefault(part, ""));
            case Role.Display:
                return new V(r.Lines.GetValueOrDefault(part, body.Display));
            case Role.Radio:
            case Role.Wireless:
            case Role.StationLink:
            case Role.Peripheral:
                if (field == "sequence")
                    return new V(r.ReceivedSequence);
                return new V(field switch { "address" => r.Address, "sender" => r.Sender, "channel" => r.Channel, _ => r.Message });
            case Role.DoorControl:
                if (field == "result")
                    return new V(r.DoorResult);
                if (field == "auto")
                    return Flag(r.AutoDoors);
                var selectedDoor = body.Kind == KindId.Robot ? r.Target ?? body.LinkedDoor : body.LinkedDoor;
                if (selectedDoor is not { } door || !InReach(ent, door) || !TryComp<DoorComponent>(door, out var state))
                    return V.Zero;
                var doorState = state.State;
                return field switch
                {
                    "bolted" => Flag(TryComp<DoorBoltComponent>(door, out var bolts) && bolts.BoltsDown),
                    "powered" => Flag(!TryComp<ApcPowerReceiverComponent>(door, out var doorPower) || doorPower.Powered),
                    "welded" => Flag(state.State == DoorState.Welded),
                    "state" => new V(doorState.ToString().ToLowerInvariant()),
                    "access" => Flag(RouteKey(ent, door, state) != null),
                    _ => Flag(state.State == DoorState.Open),
                };
        }
        return new V(ReadInput(ent, part));
    }
}

[RegisterComponent]
public sealed partial class GizmoMarkComponent : Component
{
    public readonly Dictionary<string, string> Fields = new();
    public string Code = "";
}
