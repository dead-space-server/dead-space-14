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
using Content.Shared.Speech.Components;
using Content.Server.NPC.Components;
using Content.Shared.Emp;
using Content.Shared.Doors.Components;
using Content.Shared.SurveillanceCamera.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Mobs;
using Content.Shared.DeviceLinking.Events;
using Robust.Shared.Physics.Events;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private readonly Dictionary<int, HashSet<EntityUid>> _bands = new();
    private readonly HashSet<EntityUid> _servers = new();
    private readonly HashSet<EntityUid> _wireless = new();
    private readonly List<int> _elapsed = new();
    private readonly List<string> _pulseDue = new();

    private bool Operational(EntityUid uid, GizmoCaseComponent body) =>
        body.Kind == KindId.Robot
            ? !TryComp<GizmoRuntimeComponent>(uid, out var robot) || !robot.Suspended && !robot.OutOfPower
            : body.Kind is not (KindId.Manipulator or KindId.Industrial) ||
                Transform(uid).Anchored && TryComp<ApcPowerReceiverComponent>(uid, out var power) && power.Powered;

    private void StartModules(Device ent)
    {
        var r = ent.Comp;
        r.Address = GetNetEntity(ent).ToString();
        r.HasTick = r.Vm?.Has(Ev.Tick) == true;
        if (r.Vm != null && r.Roles.ContainsKey(Role.Ram))
            r.Vm.VariableLimit += 32;
        r.HasSensors = r.Roles.Keys.Any(k => k is Role.Sensor or Role.Microphone or Role.Acoustic or Role.Dosimeter
            or Role.PressurePlate or Role.Presence or Role.AtmosSensor or Role.Accelerometer or Role.Machine
            or Role.LiquidSensor or Role.Illuminance or Role.Rangefinder or Role.EmpSensor or Role.FloorSensor
            or Role.ItemScanner or Role.ReagentScanner or Role.Diagnostics or Role.Energy or Role.Puller or Role.Direction);
        if (r.Roles.ContainsKey(Role.Acoustic))
            EnsureComp<ActiveListenerComponent>(ent).Range = 7;
        if (r.Roles.ContainsKey(Role.Dosimeter))
            EnsureComp<RadiationReceiverComponent>(ent);
        if (r.Roles.ContainsKey(Role.Radio))
            RegisterRadio(ent);
        if (r.Roles.ContainsKey(Role.Wireless))
            _wireless.Add(ent);
        if (Kind(ent) == KindId.Server)
            _servers.Add(ent);
        if (r.Roles.TryGetValue(Role.Oscillator, out var oscillators))
            foreach (var name in oscillators)
                r.Pulses[name] = _timing.CurTime + TimeSpan.FromSeconds(1);
        foreach (var (name, index) in r.Parts)
        {
            if (r.Net.Powered[index] && r.Net.Protos[index]?.Role is Role.NotGate or Role.NandGate)
            {
                r.Inputs[name] = 1;
                Direct(ent, index, 1);
            }
        }
        if (r.Roles.ContainsKey(Role.Intake) || r.Roles.ContainsKey(Role.Arm))
            _container.EnsureContainer<Container>(ent, "gizmo_bin");
    }

    private void RemoveRegistrations(Device ent)
    {
        _servers.Remove(ent);
        _wireless.Remove(ent);
        if (ent.Comp.Roles.ContainsKey(Role.Radio))
            UnregisterRadio(ent);
    }

    private void UnregisterDevices(Device ent)
    {
        RemoveRegistrations(ent);
        if (ent.Comp.Roles.ContainsKey(Role.Dosimeter))
            RemComp<RadiationReceiverComponent>(ent);
        if (TryComp<GizmoCaseComponent>(ent, out var body))
            body.Locked = false;
        foreach (var slot in WeaponSlots)
            if (_container.TryGetContainer(ent, slot, out var mounted))
                _container.EmptyContainer(mounted);
        foreach (var storage in Compartments(ent).ToArray())
            _container.EmptyContainer(storage);
        ClearPanel(ent);
    }

    private void UnregisterRadio(EntityUid uid)
    {
        foreach (var (frequency, listeners) in _bands)
        {
            if (listeners.Remove(uid) && listeners.Count == 0)
                _bands.Remove(frequency);
        }
    }

    private void RegisterRadio(Device ent)
    {
        UnregisterRadio(ent);
        foreach (var radio in ent.Comp.Roles[Role.Radio])
        {
            var key = (int) Math.Round(ent.Comp.Frequencies.GetValueOrDefault(radio, DefaultFrequency) * 10);
            if (!_bands.TryGetValue(key, out var listeners))
                _bands[key] = listeners = new();
            listeners.Add(ent);
        }
    }

    private void RefreshBudget(GizmoRuntimeComponent r)
    {
        if (_timing.CurTime < r.NextBudget)
            return;
        r.NextBudget = _timing.CurTime + TimeSpan.FromSeconds(0.1);
        r.WorldBudget = 32;
        r.Budget = r.Vm?.Capacity ?? GizmoInterpreter.OpBudget;
        r.LogicSteps = 0;
    }

    private TimeSpan _nextWorldWindow;
    private int _worldRemaining;
    private int _scansRemaining;
    private readonly HashSet<EntityUid> _senders = new();
    private int _lastSenders;
    private TimeSpan _shareWindow;
    private int _signalsRemaining;
    private int _sirenSounds;

    private bool SpendGlobal(ref int remaining)
    {
        if (_timing.CurTime >= _nextWorldWindow)
        {
            _nextWorldWindow = _timing.CurTime + TimeSpan.FromSeconds(0.1);
            _worldRemaining = 2048;
            _scansRemaining = 48;
            if (_timing.CurTime >= _shareWindow)
            {
                _lastSenders = _senders.Count;
                _senders.Clear();
                _shareWindow = _timing.CurTime + TimeSpan.FromSeconds(0.5);
            }
            _signalsRemaining = 256;
            _sirenSounds = 3;
        }
        if (remaining <= 0)
            return false;
        remaining--;
        return true;
    }

    private bool AccessWorld(GizmoRuntimeComponent r)
    {
        RefreshBudget(r);
        if (r.WorldBudget > 0 && SpendGlobal(ref _worldRemaining))
        {
            r.WorldBudget--;
            return true;
        }
        r.Dropped++;
        return false;
    }

    private static V Setting(Device ent, string part, string key) =>
        ent.Comp.Settings.GetValueOrDefault(part + "." + key);

    private void Logic(Device ent, int index, int pin, double value)
    {
        var r = ent.Comp;
        var proto = r.Net.Protos[index]!;
        var name = r.Net.Layout.Parts[index].Name;
        var before = r.Levels.GetValueOrDefault((index, pin));
        r.Levels[(index, pin)] = value;
        var a = r.Levels.GetValueOrDefault((index, 2));
        var b = r.Levels.GetValueOrDefault((index, 3));
        var q = r.Inputs[name];
        if (proto.Role == Role.Delay)
        {
            var seconds = Setting(ent, name, "value").AsNumber();
            r.Delays[index] = (_timing.CurTime + TimeSpan.FromSeconds(seconds <= 0 ? 1 : Math.Clamp(seconds, 0.1, 60)), a);
            return;
        }

        var rising = pin == 2 && before == 0 && value != 0;
        var next = proto.Role switch
        {
            Role.AndGate => a != 0 && b != 0 ? 1 : 0,
            Role.NandGate => a != 0 && b != 0 ? 0 : 1,
            Role.OrGate => a != 0 || b != 0 ? 1 : 0,
            Role.NotGate => a == 0 ? 1 : 0,
            Role.XorGate => (a != 0) != (b != 0) ? 1 : 0,
            Role.FlipFlop => b != 0 ? 0 : rising ? 1 - q : q,
            Role.PulseCounter => b != 0 ? 0 : rising ? Math.Min(q + 1, 1000000) : q,
            Role.Mux => r.Levels.GetValueOrDefault((index, 4)) != 0 ? b : a,
            Role.Adc => a >= b ? 1 : 0,
            _ => q,
        };
        Propagate(ent, name, next);
    }

    private void Propagate(Device ent, string name, double value)
    {
        var r = ent.Comp;
        if (r.Inputs[name] == value)
            return;
        r.Inputs[name] = value;
        var index = r.Parts[name];
        Direct(ent, index, value);
        if (r.Net.LinkedToProcessor(index))
            Enqueue(ent, Ev.Change, name, "value", new V(value));
    }

    private void UpdateModules(Device ent, GizmoCaseComponent body, TimeSpan now)
    {
        var r = ent.Comp;
        if (r.Roles.ContainsKey(Role.Presence) && now >= r.NextPresence)
        {
            r.NextPresence = now + TimeSpan.FromSeconds(0.15);
            SamplePresence(ent);
        }
        if (r.ArmWork is { } job && _jobs.GizmoProgress(job) is var status && status != Content.Shared.DoAfter.DoAfterStatus.Running)
        {
            r.ArmWork = null;
            ArmResult(ent, body, r.WorkAction, status == Content.Shared.DoAfter.DoAfterStatus.Finished ? "" : "INTERRUPTED");
        }
        if (r.ArmAction != "" && now >= r.FinishArm)
            CompleteArm(ent, body);
        if (r.Delays.Count > 0)
        {
            _elapsed.Clear();
            foreach (var (id, delay) in r.Delays)
                if (now >= delay.Due)
                    _elapsed.Add(id);
            foreach (var id in _elapsed)
                if (r.Delays.Remove(id, out var delay))
                    Propagate(ent, r.Net.Layout.Parts[id].Name, delay.Value);
        }
        if (r.Pulses.Count > 0)
        {
            _pulseDue.Clear();
            foreach (var (name, due) in r.Pulses)
                if (now >= due)
                    _pulseDue.Add(name);
            foreach (var name in _pulseDue)
            {
                var period = Setting(ent, name, "value").AsNumber();
                r.Pulses[name] = now + TimeSpan.FromSeconds(period <= 0 ? 1 : Math.Clamp(period, 0.2, 60));
                Propagate(ent, name, r.Inputs[name] == 0 ? 1 : 0);
            }
        }
        if (r.Tones.Count != 0 && !Restricted(ent, "audio") && now >= r.NextTone)
        {
            r.NextTone = now + TimeSpan.FromSeconds(0.5);
            var tone = r.Tones.Dequeue();
            if (body.VolumeLimit > 0)
                _audio.PlayPvs(SoundBank[tone], ent, Robust.Shared.Audio.AudioParams.Default.WithVolume(Volume(body)));
        }
        if (r.Blink > 0 && now >= r.NextBlink)
        {
            r.NextBlink = now + TimeSpan.FromSeconds(r.Blink);
            r.PanelPending = !r.PanelPending;
            _light.SetEnabled(r.Beam ?? ent.Owner, r.PanelPending);
        }
    }

    private void Contact(Device ent, EntityUid user, EntityUid? item)
    {
        if (!ent.Comp.Roles.TryGetValue(Role.Touch, out var pads))
            return;
        ent.Comp.TouchObject = item;
        ent.Comp.TouchUser = Name(user);
        ent.Comp.TouchItem = item is { } held ? Name(held) : "";
        foreach (var pad in pads)
            Enqueue(ent, Ev.Touch, pad, "user", new V(Name(user)), user, actor: user, held: item);
    }

    private void Noise(Device ent, EntityUid source, string type, float level)
    {
        var r = ent.Comp;
        if (!r.Roles.ContainsKey(Role.Acoustic))
            return;
        var delta = _transform.GetWorldPosition(source) - _transform.GetWorldPosition(ent);
        r.NoiseAngle = (float) (Math.Atan2(delta.Y, delta.X) * 180 / Math.PI);
        r.Noise = type;
        r.NoiseLevel = level / (1 + delta.Length());
        r.LastNoise = _timing.CurTime;
    }

    private void OnEmp(Device ent, ref EmpPulseEvent args)
    {
        ent.Comp.Emp = args.EnergyConsumption;
        ent.Comp.EmpCount++;
    }

    private static int NextBeacon(GizmoRuntimeComponent runtime, int current)
    {
        for (var i = 0; i < GizmoRuntimeComponent.MaxBeacons; i++)
        {
            var slot = (current + i) % GizmoRuntimeComponent.MaxBeacons + 1;
            if (runtime.Beacons.ContainsKey(slot))
                return slot;
        }
        return 0;
    }

    private EntityCoordinates NavigationPoint(MapCoordinates point) =>
        _map.TryFindGridAt(point, out var grid, out _)
            ? _transform.ToCoordinates(grid, point)
            : _transform.ToCoordinates(point);

    private static bool BeaconSlot(string key, out int index)
    {
        index = 0;
        var separator = key.IndexOf(':');
        return separator > 0 && int.TryParse(key.AsSpan(separator + 1), out index) &&
               index is >= 1 and <= GizmoRuntimeComponent.MaxBeacons;
    }

    private V ReadBeacon(Device ent, string field)
    {
        if (!BeaconSlot(field, out var index) || !ent.Comp.Beacons.TryGetValue(index, out var point) ||
            !point.IsValid(EntityManager))
            return V.Zero;
        var map = _transform.ToMapCoordinates(point);
        var transform = Transform(ent);
        if (map.MapId != transform.MapID)
            return V.Zero;

        var key = field[..field.IndexOf(':')];
        var position = map.Position;
        if (key is "grid" or "gridx" or "gridy")
        {
            if (transform.GridUid is not { } grid)
                return V.Zero;
            position = _transform.ToCoordinates(grid, map).Position;
        }

        return key switch
        {
            "grid" or "map" => Vector(position),
            "gridx" or "x" => new V(position.X),
            "gridy" or "y" => new V(position.Y),
            "exists" => V.One,
            _ => V.Zero,
        };
    }

    private bool WriteBeacon(Device ent, string key, V value)
    {
        if (!BeaconSlot(key, out var slot) || value.List is not { Length: 2 } pair || !AccessWorld(ent.Comp))
            return false;
        var point = new Vector2((float) pair.Cells[0].AsNumber(), (float) pair.Cells[1].AsNumber());
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || Math.Abs(point.X) > 8192 || Math.Abs(point.Y) > 8192)
            return false;

        EntityCoordinates destination;
        if (key.StartsWith("grid:", StringComparison.Ordinal))
        {
            if (Transform(ent).GridUid is not { } grid)
                return false;
            destination = new EntityCoordinates(grid, point);
        }
        else
            destination = _transform.ToCoordinates(new MapCoordinates(point, Transform(ent).MapID));

        return EditBeacon(ent, "coordinates", slot, destination);
    }

    private bool EditBeacon(Device ent, string operation, double number, EntityCoordinates? coordinates = null)
    {
        if (!double.IsFinite(number) || number != Math.Truncate(number) || number is < 1 or > GizmoRuntimeComponent.MaxBeacons)
            return false;

        var index = (int) number;
        var r = ent.Comp;
        switch (operation)
        {
            case "coordinates" when coordinates is { } destination:
                if (r.Beacons.TryGetValue(index, out var old) && old == destination && r.BeaconIndex == index)
                    return true;
                r.Beacons[index] = destination;
                break;
            case "save":
                r.Beacons[index] = _transform.GetMoverCoordinates(ent);
                break;
            case "point":
                if (r.PointLocation is not { } point || !PointInRange(ent.Owner, point))
                    return false;
                r.Beacons[index] = point;
                break;
            case "receive":
                if (r.ReceivedPosition is not { } received || !received.IsValid(EntityManager) ||
                    _transform.ToMapCoordinates(received).MapId != Transform(ent).MapID)
                    return false;
                r.Beacons[index] = received;
                break;
            case "select":
                if (!r.Beacons.ContainsKey(index))
                    return false;
                break;
            case "clear":
                if (!r.Beacons.Remove(index))
                    return false;
                if (r.BeaconIndex != index)
                    return true;
                index = NextBeacon(r, index);
                break;
            default:
                return false;
        }

        if (r.Drive == GizmoDriveMode.Patrol && operation is "save" or "point" or "receive" or "coordinates" &&
            r.Beacon != null && (r.BeaconIndex != index || r.Arrived))
            return true;
        r.MissedStops = 0;
        r.BeaconIndex = index;
        if (r.Drive is GizmoDriveMode.Beacon or GizmoDriveMode.Patrol)
        {
            _steering.Unregister(ent);
            r.Arrived = false;
            r.NavigationError = "";
            if (operation != "coordinates")
                r.NextDrive = TimeSpan.Zero;
        }
        return true;
    }

    private void Navigate(Device ent)
    {
        var r = ent.Comp;
        if (r.Drive == GizmoDriveMode.Patrol && r.Arrived)
        {
            var next = NextBeacon(r, r.BeaconIndex);
            if (next != r.BeaconIndex)
            {
                r.BeaconIndex = next;
                r.Arrived = false;
            }
        }

        var dest = r.Drive switch
        {
            GizmoDriveMode.Selected when r.Destination != null => r.Destination,
            GizmoDriveMode.Selected => ValidTarget(ent, 15) is { } target ? new EntityCoordinates(target, Vector2.Zero) : (EntityCoordinates?) null,
            GizmoDriveMode.Beacon or GizmoDriveMode.Patrol => r.Beacon,
            _ => r.Home,
        };
        if (r.Drive is GizmoDriveMode.Beacon or GizmoDriveMode.Patrol && dest is { } beacon &&
            beacon.EntityId == Transform(ent).MapUid)
            dest = NavigationPoint(_transform.ToMapCoordinates(beacon));

        var outside = dest is { } location && !WithinFence(ent, location);
        if (dest == null || !dest.Value.IsValid(EntityManager) || outside ||
            TryComp<NPCSteeringComponent>(ent, out var steering) && steering.Status == SteeringStatus.NoPath ||
            _transform.ToMapCoordinates(dest.Value).MapId != Transform(ent).MapID)
        {
            _steering.Unregister(ent);
            r.NavigationError = dest == null ? "NO_TARGET" : outside ? "BOUNDARY" : r.NavigationError == "" ? "NO_PATH" : r.NavigationError;
            Enqueue(ent, Ev.Lost, r.Motor, "result", new V(r.NavigationError));
            if (r.Drive == GizmoDriveMode.Patrol && ++r.MissedStops < r.Beacons.Count)
            {
                r.BeaconIndex = NextBeacon(r, r.BeaconIndex);
                r.Arrived = false;
            }
            else
                r.Drive = GizmoDriveMode.Stop;
            return;
        }
        if (Vector2.Distance(_transform.ToMapCoordinates(dest.Value).Position, _transform.GetWorldPosition(ent)) <= 1.15f)
        {
            _steering.Unregister(ent);
            if (!r.Arrived)
                Enqueue(ent, Ev.Arrive, r.Motor);
            r.MissedStops = 0;
            r.NavigationError = "";
            r.Arrived = true;
            return;
        }
        r.Arrived = false;
        var direct = r.Drive == GizmoDriveMode.Selected && r.Destination == null
            ? _interact.InRangeUnobstructed(ent.Owner, dest.Value.EntityId, 15f)
            : _interact.InRangeUnobstructed(ent.Owner, dest.Value, 15f);
        Go(ent, dest.Value, 0.8f, direct);
    }

    private EntityUid? ValidTarget(Device ent, float range = ScanRange)
    {
        if (ent.Comp.Target is not { } target || TerminatingOrDeleted(target) || Transform(target).MapID != Transform(ent).MapID)
            return null;
        return Vector2.DistanceSquared(_transform.GetWorldPosition(target), _transform.GetWorldPosition(ent)) <= range * range
            ? target : null;
    }

    private string ObjectKind(EntityUid uid) => HasComp<DoorComponent>(uid) ? "door" :
        HasComp<Content.Shared.Storage.Components.EntityStorageComponent>(uid) ? "crate" :
        HasComp<ItemComponent>(uid) ? "item" : HasComp<ApcPowerReceiverComponent>(uid) ? "machine" : "";

    private List<EntityUid> Objects(Device ent)
    {
        var r = ent.Comp;
        if (_timing.CurTime < r.NextObjects || !SpendGlobal(ref _scansRemaining))
            return r.Objects;
        r.NextObjects = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        var origin = _transform.GetWorldPosition(ent);
        r.Objects.Clear();
        foreach (var uid in _lookup.GetEntitiesInRange(Transform(ent).Coordinates, 7f))
        {
            if (uid == ent.Owner || TerminatingOrDeleted(uid) || _container.IsEntityInContainer(uid) ||
                ObjectKind(uid) == "" || !_examine.InRangeUnOccluded(ent, uid, 7f))
                continue;
            r.Objects.Add(uid);
            if (r.Objects.Count >= 64)
                break;
        }
        r.Objects.Sort((a, b) => Vector2.DistanceSquared(origin, _transform.GetWorldPosition(a))
            .CompareTo(Vector2.DistanceSquared(origin, _transform.GetWorldPosition(b))));
        if (r.Objects.Count > MaxViewTargets)
            r.Objects.RemoveRange(MaxViewTargets, r.Objects.Count - MaxViewTargets);
        return r.Objects;
    }

    private EntityUid? SelectObject(Device ent, string mode)
    {
        if (!Has(ent, Role.ViewSensor, out _))
            return null;
        var objects = Objects(ent);
        objects.RemoveAll(uid => TerminatingOrDeleted(uid) || _container.IsEntityInContainer(uid));
        if (objects.Count == 0)
            return null;
        if (mode == "nextobject")
            return objects[(objects.IndexOf(ent.Comp.Target ?? default) + 1) % objects.Count];
        foreach (var uid in objects)
        {
            if (mode == "object" || ObjectKind(uid) == mode)
                return uid;
        }
        return null;
    }

    private List<EntityUid> View(Device ent)
    {
        var r = ent.Comp;
        if (_timing.CurTime < r.NextView || !AccessWorld(r) || !SpendGlobal(ref _scansRemaining))
            return r.Visible;
        r.Visible.Clear();
        r.NextView = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, 7f, _mobs);
        var origin = _transform.GetWorldPosition(ent);
        foreach (var m in _mobs.Take(128))
        {
            if (m.Owner == ent.Owner || m.Comp.CurrentState == MobState.Dead || !_examine.InRangeUnOccluded(ent, m, 7f))
                continue;
            r.Visible.Add(m.Owner);
            if (r.Visible.Count >= 64)
                break;
        }
        r.Visible.Sort((x, y) => Vector2.DistanceSquared(origin, _transform.GetWorldPosition(x))
            .CompareTo(Vector2.DistanceSquared(origin, _transform.GetWorldPosition(y))));
        return r.Visible;
    }
}
