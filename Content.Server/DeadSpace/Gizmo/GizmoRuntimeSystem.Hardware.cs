// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Power.Components;
using Content.Shared.PDA;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent]
public sealed partial class GizmoCarrierComponent : Component
{
    public EntityUid Device;
    public EntityUid Parent;
    public Vector2 Position;
}

public sealed partial class GizmoRuntimeSystem
{
    private const int PhotoLimit = 12;
    private const int PhotoCaptionLimit = 240;

    private static string Caption(string text)
    {
        if (text.Length <= PhotoCaptionLimit)
            return text;
        var end = char.IsHighSurrogate(text[PhotoCaptionLimit - 1]) ? PhotoCaptionLimit - 1 : PhotoCaptionLimit;
        return text[..end];
    }

    private static string[] ScopePhoto(string[] photo)
    {
        if (photo.Length > PhotoLimit || photo.Any(frame => frame is not { Length: > 0 and <= 128 }))
            return [];
        return photo;
    }

    private bool ValidPhotoFrame(string frame)
    {
        if (frame is not { Length: > 0 and <= 128 })
            return false;
        var fields = frame.Split(' ');
        return fields.Length == 3 && _proto.HasIndex<EntityPrototype>(fields[0]) &&
            int.TryParse(fields[1], out var x) && x is >= -96 and <= 96 &&
            int.TryParse(fields[2], out var y) && y is >= -96 and <= 96;
    }

    private void ConfigureHardware(Device dev, GizmoBoardComponent board)
    {
        var r = dev.Comp;
        if (r.Vm is not { } vm)
            return;
        foreach (var (name, index) in r.Parts)
        {
            if (r.Net.Protos[index] is not { } p || !r.Net.Powered[index])
                continue;
            if (p.ID == "Siren" && GizmoSiren.Profile(MetaData(dev).EntityPrototype?.ID) == null)
                continue;
            if (p.Role == Role.Automation && r.Net.LinkedToProcessor(index) || p.Role == Role.Processor)
                r.Hardware.Add(p.ID);
        }
        if (r.Hardware.Contains("Photo"))
        {
            r.Photograph = board.LastPhoto.Take(PhotoLimit).Where(ValidPhotoFrame).ToArray();
            r.Snapshot = Caption(board.PhotoCaption);
        }
        if (r.Hardware.Contains("IndustrialCpu"))
            vm.Capacity = 7500;
        if (r.Hardware.Contains("EcoCpu"))
            r.Efficiency = 0.65f;
        if (r.Hardware.Contains("MathCpu"))
        {
            vm.Capacity += 1000;
            vm.MathProcessor = true;
        }
        r.Budget = vm.Capacity;
        r.ReserveUsed = board.BackupUsed;
        if (r.Hardware.Contains("Watchdog"))
            r.Watchdog = _timing.CurTime + TimeSpan.FromSeconds(15);
    }

    private bool AttachTo(Device dev, EntityUid user, EntityUid target)
    {
        if (Kind(dev) != GizmoCaseKind.Handheld || target == dev.Owner || !Loose(target) ||
            HasComp<GizmoCaseComponent>(target) || HasComp<GizmoCarrierComponent>(target) ||
            _container.IsEntityInContainer(target) || !_hands.IsHolding(user, dev.Owner) || !InReach(user, target))
            return false;
        var slot = _container.EnsureContainer<ContainerSlot>(target, "gizmo_clip");
        if (!_hands.TryDropIntoContainer(user, dev.Owner, slot))
            return false;
        var clip = EnsureComp<GizmoCarrierComponent>(target);
        clip.Device = dev.Owner;
        clip.Parent = Transform(target).ParentUid;
        clip.Position = _transform.GetWorldPosition(target);
        dev.Comp.Carrier = target;
        Enqueue(dev, Ev.Carrier, "attach");
        return true;
    }

    private void CarrierSignal(EntityUid uid, GizmoCarrierComponent clip, string key)
    {
        if (TryComp<GizmoRuntimeComponent>(clip.Device, out var r) && r.Carrier == uid &&
            Ready((clip.Device, r), "carrier." + key, 0.3f))
            Enqueue(clip.Device, Ev.Carrier, key);
    }

    private void ClearAttachments(Device dev)
    {
        if (dev.Comp.Carrier is { } carrier && TryComp<GizmoCarrierComponent>(carrier, out var clip) &&
            clip.Device == dev.Owner)
        {
            if (!TerminatingOrDeleted(carrier) && _container.TryGetContainer(carrier, "gizmo_clip", out var slot))
                _container.EmptyContainer(slot);
            RemCompDeferred<GizmoCarrierComponent>(carrier);
        }
    }

    private void OnUnclip(Entity<GizmoCarrierComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;
        var user = args.User;
        var gizmo = ent.Comp.Device;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-unclip"),
            Act = () =>
            {
                if (!InReach(user, ent) || !_container.TryGetContainer(ent, "gizmo_clip", out var slot) ||
                    !slot.Contains(gizmo) || !_container.Remove(gizmo, slot))
                    return;
                _hands.TryPickupAnyHand(user, gizmo);
                RemCompDeferred<GizmoCarrierComponent>(ent);
                if (TryComp<GizmoRuntimeComponent>(gizmo, out var r))
                    r.Carrier = null;
                Enqueue(gizmo, Ev.Carrier, "detach");
            },
        });
    }

    private void HardwareTick(Device dev, GizmoCaseComponent body, TimeSpan now)
    {
        Presence(dev, now);
        SorterInput(dev, body);
        var r = dev.Comp;
        if (r.Hardware.Contains("Watchdog") && now >= r.Watchdog && r.WatchMode != "")
        {
            r.Watchdog = now + TimeSpan.FromSeconds(15);
            r.Vm?.CancelWait();
            r.Jobs.Clear();
            r.Armed = false;
            r.ArmAction = "";
            r.Drive = GizmoDriveMode.Stop;
            _steering.Unregister(dev);
            r.Status = "WATCHDOG";
            if (r.WatchMode == "backup")
            {
                r.WatchMode = "";
                if (TryComp<GizmoBoardComponent>(r.Board, out var saved) && saved.Versions.Count > 0 &&
                    saved.Versions[^1].Length <= GizmoGameCartridgeComponent.MaxSource)
                {
                    var info = r.Parts.Select(p => new GizmoTerminalPartInfo(p.Key, r.Net.Protos[p.Value]!.ID,
                        r.Net.Protos[p.Value]!.Role, r.Net.LinkedToProcessor(p.Value), r.Net.Protos[p.Value]!.Harmful)).ToList();
                    var backup = GizmoTerminalSystem.Compile(saved.Versions[^1], info, out var errors);
                    if (errors.Count == 0 && !backup.Harmful)
                    {
                        r.Vm = new GizmoInterpreter(backup, new Host(this, dev));
                        ConfigureHardware(dev, saved);
                        foreach (var (param, stored) in saved.Parameters)
                            r.Vm.SetConfig(param, stored);
                        r.Status = "BACKUP";
                        r.Faults = 0;
                        r.PendingStart = true;
                        return;
                    }
                }
                r.Status = "NO_BACKUP";
                r.Suspended = true;
            }
            else if (r.WatchMode == "restart")
            {
                r.Faults = 0;
                r.PendingStart = true;
            }
            else
                Enqueue(dev, Ev.Event, "watchdog");
        }
        if (r.Carrier is { } carrier && TryComp<GizmoCarrierComponent>(carrier, out var clip))
        {
            var parent = Transform(carrier).ParentUid;
            if (clip.Parent != parent)
            {
                clip.Parent = parent;
                Enqueue(dev, Ev.Carrier, _container.IsEntityInContainer(carrier) ? "pickup" : "drop");
            }
            var pos = _transform.GetWorldPosition(carrier);
            if (Vector2.DistanceSquared(clip.Position, pos) >= 1)
            {
                clip.Position = pos;
                Enqueue(dev, Ev.Carrier, "move");
            }
        }
        if (r.Hardware.Contains("Mapper") && Transform(dev).GridUid is { } grid)
        {
            if (r.GridName != grid.ToString())
            {
                r.KnownTiles.Clear();
                r.TileHistory.Clear();
                r.Rooms.Clear();
                r.GridName = grid.ToString();
            }
            r.LastTile = Transform(dev).LocalPosition.Floored();
            if (r.TileHistory.Count == 0 || r.TileHistory.Last() != r.LastTile)
            {
                if (r.TileHistory.Count == 128)
                    r.TileHistory.Dequeue();
                r.TileHistory.Enqueue(r.LastTile);
            }
            if (r.KnownTiles.Count < 512 && r.KnownTiles.Add(r.LastTile) && now >= r.NextMapping && SpendGlobal(ref _scansRemaining))
            {
                r.NextMapping = now + TimeSpan.FromSeconds(1);
                var room = RoomLabel(dev.Owner);
                r.Rooms[r.LastTile] = room;
                if (r.LastRoom != room)
                    Enqueue(dev, Ev.Event, "room", "value", new V(r.LastRoom = room));
            }
        }
    }

    private V HardwareRead(Device dev, string id, string field)
    {
        var r = dev.Comp;
        if (!r.Hardware.Contains(id) || !AccessWorld(r))
            return V.Zero;
        var target = Held(dev) ?? ValidTarget(dev, 7f);
        if (target != null && target != Held(dev) && !_examine.InRangeUnOccluded(dev, target.Value, 7f))
            target = null;
        switch (id)
        {
            case "Animator": return new V(Comp<GizmoCaseComponent>(dev).Eyes);
            case "Companion":
                var pet = Comp<GizmoCaseComponent>(dev);
                return field switch { "name" => new V(pet.Nick), "hunger" => new V(pet.Hunger),
                    "curiosity" => new V(pet.Curiosity), "friendliness" => new V(pet.Kindness),
                    "irritation" => new V(pet.Irritation), "fatigue" => new V(pet.Fatigue),
                    "boredom" => new V(pet.Boredom), "loneliness" => new V(pet.Loneliness), _ => new V(pet.Joy) };
            case "MagBoot": return Flag(Comp<GizmoCaseComponent>(dev).Magnetic);
            case "Guard": return field == "active" ? Flag(Comp<GizmoCaseComponent>(dev).Guard) : new V(Comp<GizmoCaseComponent>(dev).Armor);
            case "ImpactLog": return field switch { "type" => new V(r.LastHit), "from" => new V(r.HitFrom), _ => new V(r.HitAmount) };
            case "Bumper" when field == "side": return new V(r.ImpactSide);
            case "Bumper" when field == "impact": return new V(r.ImpactSpeed);
            case "Bumper": return r.Bumped is { } other && !TerminatingOrDeleted(other) && InReach(dev, other) ? new V(other) : V.Zero;
            case "Pigment": return target is { } sample ? SampleColor(sample) : V.Zero;
            case "RaceClock": return field == "checkpoint" ? new V(r.Checkpoint) : new V(r.RaceStart == default ? 0 : (_timing.CurTime - r.RaceStart).TotalSeconds);
            case "Synth": return new V(r.Beat);
            case "Siren":
                return field == "sound" ? new V(r.SirenSound) :
                    field == "light" ? new V(Comp<GizmoCaseComponent>(dev).SirenLights) :
                    Flag(r.SirenLight != null);
            case "PdaLink":
                if (r.Operator is not { } op || TerminatingOrDeleted(op) || !InReach(dev, op) ||
                    !_inventory.TryGetSlotEntity(op, "id", out var pocket) || !TryComp<PdaComponent>(pocket, out var pda))
                    return V.Zero;
                return field switch
                {
                    "alert" => new V(pda.StationAlertLevel ?? ""),
                    "station" => new V(pda.StationName ?? ""),
                    "light" => Flag(pda.FlashlightOn),
                    _ => new V(pda.OwnerName ?? ""),
                };
            case "Mapper":
                return field switch
                {
                    "tile" => new V(r.LastTile.ToString()),
                    "room" => new V(r.LastRoom),
                    "rooms" => ListValues(r.Rooms.Select(pair => $"{pair.Key.X} {pair.Key.Y} {pair.Value}")),
                    "history" => ListValues(r.TileHistory.Reverse().Select(t => $"{t.X} {t.Y}")),
                    "route" => ListValues(r.Beacons.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value.X:F0} {p.Value.Y:F0}")),
                    _ => new V(r.KnownTiles.Count),
                };
            case "Clip": return r.Carrier is { } carrier ? new V(carrier) : V.Zero;
            case "Watchdog": return new V(Math.Max(0, (r.Watchdog - _timing.CurTime).TotalSeconds));
            case "BackupCell": return Flag(!r.ReserveUsed);
            case "NetworkScanner": return Network(dev, "network", [new V("list")]);
            case "Photo": return Restricted(dev, "people") ? new V("") : new V(r.Snapshot);
            case "Randomizer": return new V(_random.Next(0, 100));
            case "Lidar": return Lidar(dev, field);
            case "Scales" when target is { } item:
                var weight = TryComp<PhysicsComponent>(item, out var physics) ? physics.Mass : 0f;
                if (_container.TryGetContainer(item, "storagebase", out var storage))
                    foreach (var child in storage.ContainedEntities.Take(32))
                        if (TryComp<PhysicsComponent>(child, out var childPhysics))
                            weight += childPhysics.Mass;
                return new V(weight);
            case "Proximity" when target is { } moving && TryComp<PhysicsComponent>(moving, out var velocity):
                var offset = _transform.GetWorldPosition(dev) - _transform.GetWorldPosition(moving);
                return field == "bearing" ? new V(Math.Atan2(-offset.Y, -offset.X) * 180 / Math.PI) :
                    new V(Vector2.Dot(velocity.LinearVelocity, offset) / Math.Max(0.001f, offset.Length()));
            default: return new V(r.Records.GetValueOrDefault(field, ""));
        }
    }

    private V VisibleContents(Device dev, EntityUid target)
    {
        if (InReach(dev, target) && TryComp<Content.Shared.Storage.Components.EntityStorageComponent>(target, out var box) &&
            (box.Open || box.ShowContents))
            return ListValues(box.Contents.ContainedEntities.Where(e => !HasComp<MobStateComponent>(e)).Select(Name));
        if (Held(dev) == target && TryComp<Content.Shared.Storage.StorageComponent>(target, out var bag) &&
            !HasComp<Content.Shared.Lock.LockComponent>(target))
            return ListValues(bag.Container.ContainedEntities.Where(e => !HasComp<MobStateComponent>(e)).Select(Name));
        return V.Zero;
    }

    private V Lidar(Device dev, string direction)
    {
        if (!Ready(dev, "lidar." + (direction is "left" or "right" or "back" ? direction : "forward"), 0.2f))
            return V.Zero;
        var dir = _transform.GetWorldRotation(dev) + Angle.FromDegrees(direction switch
        {
            "left" => 90, "right" => -90, "back" => 180, _ => 0,
        });
        var origin = _transform.GetMapCoordinates(dev);
        for (var i = 1; i <= 8; i++)
        {
            var point = origin.Offset(dir.ToWorldVec() * i);
            if (!_interact.InRangeUnobstructed(dev.Owner, _transform.ToCoordinates(point), 9f))
                return new V(i - 1);
        }
        return new V(8);
    }

    private V PeripheralCall(Device dev, string command, V[] args)
    {
        var r = dev.Comp;
        var a = args.ElementAtOrDefault(0);
        var b = args.ElementAtOrDefault(1);
        var name = a.ToString();
        var key = b.ToString();
        switch (command)
        {
            case "beacon" when name.Length is > 0 and <= 24 && Module(dev, Role.Gps, out _) &&
                (r.Waypoints.Count < 16 || r.Waypoints.ContainsKey(name)):
                r.Waypoints[name] = _transform.GetMoverCoordinates(dev);
                return V.One;
            case "seek" when r.Waypoints.TryGetValue(name, out var point) && point.IsValid(EntityManager) &&
                Module(dev, Role.Motor, out _) && PointInRange(dev, point):
                MoveTo(dev, null, point);
                return V.One;
            case "attach" when r.Carrier is { } attached && !TerminatingOrDeleted(attached): return new V(attached);
            case "inspect" when r.Target is { } id && !TerminatingOrDeleted(id) && InReach(dev, id):
                return Property(dev, id, name);
            case "lidar" when r.Hardware.Contains("Lidar"): return Lidar(dev, name);
            case "weigh": return HardwareRead(dev, "Scales", "");
            case "picture" when r.Hardware.Contains("Photo") && Ready(dev, "picture", 2f):
                var camera = Comp<GizmoBoardComponent>(r.Board);
                if (name == "clear")
                {
                    r.Photograph = camera.LastPhoto = [];
                    r.Snapshot = camera.PhotoCaption = "";
                    return V.One;
                }
                var visible = Objects(dev).Where(e => !TerminatingOrDeleted(e) && !_container.IsEntityInContainer(e) &&
                    (!Restricted(dev, "people") || !HasComp<MobStateComponent>(e)) &&
                    MetaData(e).EntityPrototype != null && _examine.InRangeUnOccluded(dev, e, 7f)).Take(PhotoLimit).ToArray();
                var center = _transform.GetWorldPosition(dev);
                r.Photograph = visible.Select(e =>
                {
                    var offset = ((_transform.GetWorldPosition(e) - center) * 12).Floored();
                    return $"{MetaData(e).EntityPrototype!.ID} {offset.X} {offset.Y}";
                }).Where(ValidPhotoFrame).ToArray();
                r.Snapshot = Caption(string.Join(", ", visible.Take(8).Select(e => Caption(Name(e)))));
                camera.LastPhoto = r.Photograph;
                camera.PhotoCaption = r.Snapshot;
                return new V(r.Snapshot);
            case "tone" when Module(dev, Role.SoundBank, out _) && SoundBank.ContainsKey(name) && r.Tones.Count < 8:
                r.Tones.Enqueue(name);
                return V.One;
            case "schedule" when Module(dev, Role.Clock, out _):
                return new V((int) _timing.CurTime.TotalSeconds % 86400);
            case "charge" when r.Hardware.Contains("EnergyLink") && r.Target is { } other && other != dev.Owner &&
                InReach(dev, other) && TryComp<BatteryComponent>(dev, out var from) &&
                TryComp<BatteryComponent>(other, out var to) && Ready(dev, "charge", 1f):
                var transfer = Math.Min(30f, _battery.GetCharge((dev, from)));
                var accepted = _battery.ChangeCharge((other, to), transfer);
                _battery.UseCharge((dev, from), accepted);
                return new V(accepted);
            case "mark" when (r.Hardware.Contains("TagWriter") || Module(dev, Role.Marker, out _)) && r.Target is { } mark &&
                InReach(dev, mark) && Loose(mark) && !_container.IsEntityInContainer(mark) && name.Length <= 64:
                var label = EnsureComp<GizmoMarkComponent>(mark);
                if (args.Length < 2)
                    label.Code = name;
                else if (name.Length is > 0 and <= 16 && key.Length <= 64 && (label.Fields.Count < 8 || label.Fields.ContainsKey(name)))
                    label.Fields[name] = key;
                else
                    return V.Zero;
                return V.One;
            case "tag" when (r.Hardware.Contains("TagWriter") || Module(dev, Role.Barcode, out _)) && r.Target is { } marked &&
                InReach(dev, marked) && TryComp<GizmoMarkComponent>(marked, out var record):
                return new V(name.Length == 0 ? record.Code : record.Fields.GetValueOrDefault(name, ""));
            case "wire" when Module(dev, Role.Peripheral, out var link):
                Command(dev, link, Role.Peripheral, a);
                return V.One;
            case "listen" when r.Hardware.Contains("Watchdog") && name is "stop" or "restart" or "backup":
                r.WatchMode = name;
                r.Watchdog = _timing.CurTime + TimeSpan.FromSeconds(15);
                return V.One;
            case "divert": return Divert(dev, name);
            case "alarm": return Alarm(dev, args.ElementAtOrDefault(0).Truthy);
            case "siren":
                return Siren(dev, args);
            case "pda":
                return PdaMessage(dev, name);
            case "bus":
                return Bus(dev, name, key, args.ElementAtOrDefault(2));
            case "network" or "publish" or "fetch" or "atomic" or "compare" or "call" or "reply":
                return Network(dev, command, args);
            default: return V.Zero;
        }
    }

    private V Bus(Device dev, string port, string key, V value)
    {
        if (port is not ("a" or "b" or "main") || key.Length is < 1 or > 24 ||
            value.Object != null || value.List != null || value.Group != null ||
            !Ready(dev, "bus", 0.2f) || dev.Comp.Operator == null)
            return V.Zero;
        var rack = Kind(dev) == GizmoCaseKind.Server ? dev.Owner : Transform(dev).ParentUid;
        if (!TryComp<GizmoRuntimeComponent>(rack, out var main) || !Transform(rack).Anchored ||
            Kind(rack) != GizmoCaseKind.Server || main.Operator != dev.Comp.Operator || main.Tripped ||
            rack != dev.Owner && _itemSlots.GetItemOrNull(rack, "gizmo_a") != dev.Owner &&
            _itemSlots.GetItemOrNull(rack, "gizmo_b") != dev.Owner)
            return V.Zero;
        var address = port == "main" ? rack : _itemSlots.GetItemOrNull(rack, "gizmo_" + port);
        if (address is not { } uid || uid == dev.Owner || !TryComp<GizmoRuntimeComponent>(uid, out var receiver) ||
            receiver.Operator != main.Operator || receiver.Tripped || receiver.Suspended || receiver.OutOfPower ||
            receiver.Vm?.Has(Ev.Event, key) != true || !SpendGlobal(ref _signalsRemaining))
            return V.Zero;
        var before = receiver.Queued;
        Enqueue(uid, Ev.Event, key, "payload", value, sender: dev.Comp.Address);
        return Flag(receiver.Queued > before);
    }

    private V Network(Device dev, string command, V[] args)
    {
        var r = dev.Comp;
        if (!Module(dev, Role.Wireless, out var radio))
            return V.Zero;
        var name = args.ElementAtOrDefault(0).ToString();
        var key = args.ElementAtOrDefault(1).ToString();
        var grid = Transform(dev).GridUid;
        if (command == "network" && name == "name" && key.Length is > 0 and <= 24 && key.All(char.IsLetterOrDigit))
        {
            r.Alias = key;
            return V.One;
        }
        if (command == "network" && name == "export" && key.Length is > 0 and <= 24 && r.Exports.Count < 12)
            return Flag(r.Exports.Add(key));
        if (command == "network" && name == "channel" && key.Length <= 24)
        {
            r.Channel = key;
            return V.One;
        }
        if (command == "reply")
        {
            var old = r.Recipient;
            if (r.Sender == "")
                return V.Zero;
            r.Recipient = r.Sender;
            Send(dev, radio, name);
            r.Recipient = old;
            return Setting(dev, radio, "result");
        }
        if (grid == null || !Ready(dev, "network." + command, command == "network" ? 1f : 0.25f))
            return V.Zero;
        var server = _servers.FirstOrDefault(id => Exists(id) && Transform(id).GridUid == grid && Transform(id).Anchored);
        if (!TryComp<GizmoRuntimeComponent>(server, out var hub) || hub.Tripped || hub.OutOfPower || hub.Suspended || Restricted(server, "radio"))
            return V.Zero;
        if (command is "publish" or "fetch" or "atomic" or "compare")
        {
            if (name.Length is < 1 or > 32 || r.Operator == null)
                return V.Zero;
            var slot = $"{r.Operator}/{r.Channel.Length}/{r.Channel}/{name}";
            if (command == "fetch")
                return hub.SharedData.GetValueOrDefault(slot);
            if (hub.SharedData.Count >= 64 && !hub.SharedData.ContainsKey(slot))
                return V.Zero;
            var old = hub.SharedData.GetValueOrDefault(slot);
            if (command == "atomic")
            {
                var next = new V(Math.Clamp(old.AsNumber() + args.ElementAtOrDefault(1).AsNumber(), -1000000, 1000000));
                hub.SharedData[slot] = next;
                return next;
            }
            if (command == "compare" && old.ToString() != key)
                return V.Zero;
            hub.SharedData[slot] = new V(command == "compare" ? args.ElementAtOrDefault(2).ToString() : key);
            return V.One;
        }
        var peers = new List<string>();
        foreach (var uid in _wireless.Take(256))
        {
            if (!TryComp<GizmoRuntimeComponent>(uid, out var receiver) || Transform(uid).GridUid != grid ||
                receiver.Channel != r.Channel || receiver.Suspended || receiver.Tripped || receiver.OutOfPower ||
                !Module((uid, receiver), Role.Wireless, out _) || receiver == r)
                continue;
            var address = receiver.Alias == "" ? receiver.Address : receiver.Alias;
            if (command == "network" && name is "watch" or "check" or "flash")
            {
                if (r.Operator == null || receiver.Operator != r.Operator || receiver.Address != key || Restricted(uid, "radio"))
                    continue;
                if (name == "check")
                    return new V($"{receiver.Address} {receiver.Vm?.Spent ?? 0} {receiver.Queued} {receiver.LastError}");
                if (name == "watch" && (r.Monitored.Count < 8 || r.Monitored.ContainsKey(key)))
                {
                    r.Monitored[key] = uid;
                    return V.One;
                }
                if (name == "flash" && receiver.UpdateUntil > _timing.CurTime && receiver.UpdateSource == dev.Owner &&
                    !string.IsNullOrEmpty(r.Address) && TryComp<GizmoBoardComponent>(r.Board, out var from))
                    return Flag(CopyFirmware((uid, receiver), from));
                return V.Zero;
            }
            if (command == "network")
            {
                peers.Add(address);
                if (peers.Count >= 24)
                    break;
                continue;
            }
            if (name != address || r.Operator == null || receiver.Operator != r.Operator ||
                !receiver.Exports.Contains(key) || receiver.Vm?.Has(Ev.Event, key) != true)
                continue;
            var data = args.ElementAtOrDefault(2);
            if (data.Object != null || !SpendGlobal(ref _signalsRemaining))
                return V.Zero;
            if (data.Group is { } record)
            {
                if (record.Count > 16 || record.Values.Any(x => x.Object != null || x.Group != null || x.List != null))
                    return V.Zero;
                data = new V(new Dictionary<string, V>(record));
            }
            if (data.List is { } list)
            {
                if (list.Cells.Any(cell => cell.Object != null || cell.List != null || cell.Group != null))
                    return V.Zero;
                var copy = new GizmoArray(list.Rows, list.Cols, list.Rank);
                list.Cells.CopyTo(copy.Cells, 0);
                data = new V(copy);
            }
            var before = receiver.Queued;
            Enqueue(uid, Ev.Event, key, "payload", data, sender: r.Address);
            return Flag(receiver.Queued > before);
        }
        return command == "network" && name is not ("watch" or "flash" or "check") ? new V(string.Join(",", peers)) : V.Zero;
    }
}
