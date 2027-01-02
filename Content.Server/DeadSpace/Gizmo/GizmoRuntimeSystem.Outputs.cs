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
using Content.Shared.DeviceLinking.Events;
using Content.Shared.FixedPoint;
using Content.Shared.Lock;
using Content.Shared.Materials;
using Content.Shared.Paper;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private PaperSystem _paper = default!;

    private Dictionary<string, string>? Memory(Device ent, string part, Role role)
    {
        if (role == Role.Eeprom && TryComp<GizmoBoardComponent>(ent.Comp.Board, out var board))
            return board.Memory;
        if (role == Role.Disk && _itemSlots.GetItemOrNull(ent, "gizmo_disk") is { } disk &&
            TryComp<GizmoDiskComponent>(disk, out var data))
            return data.Data;
        return null;
    }

    private void Write(Device ent, string part, string key, V value)
    {
        if (key.Length is 0 or > 32 || !Usable(ent, part, out var proto))
            return;
        var r = ent.Comp;
        var body = Comp<GizmoCaseComponent>(ent);
        key = key.ToLowerInvariant();
        var id = part + "." + key;
        var text = value.ToString();
        if (proto.Role == Role.Injector)
        {
            if (key == "target")
                r.Settings[id] = new V(text is "selected" or "holder" or "seat" ? text : "off");
            return;
        }
        if (proto.Role == Role.Gps && (key.StartsWith("grid:", StringComparison.Ordinal) || key.StartsWith("map:", StringComparison.Ordinal)))
        {
            r.Settings[part + ".result"] = Flag(!r.Tripped && WriteBeacon(ent, key, value));
            return;
        }
        if (proto.Role == Role.Gps && key is "save" or "point" or "select" or "clear" or "receive")
        {
            r.Settings[part + ".result"] = Flag(EditBeacon(ent, key, value.AsNumber()));
            return;
        }
        if (proto.Role == Role.Motor)
        {
            if (key != "seat")
                return;
            r.Settings[part + ".result"] = Flag(!r.Tripped && !PilotedByMind(ent) && AccessWorld(r) && SetSeatMode(ent, text));
            return;
        }
        if (proto.Role == Role.SpeechSynthesizer)
        {
            if (key == "voice" && GizmoPartPrototype.VoicePresets.ContainsKey(text))
                value = new V(text);
            else if (key is "whisper" or "mute")
                value = Flag(value.Truthy);
            else
                return;
        }
        if (proto.Role is Role.Eeprom or Role.Disk)
        {
            if (Memory(ent, part, proto.Role) is { } data && (data.Count < 64 || data.ContainsKey(id)))
                data[id] = text;
            return;
        }
        if (r.Settings.Count >= 128 && !r.Settings.ContainsKey(id))
            return;
        r.Settings[id] = value;
        switch (proto.Role)
        {
            case Role.DoorControl when key == "auto":
                r.AutoDoors = value.Truthy;
                r.NextDoorScan = TimeSpan.Zero;
                r.Doors = null;
                _steering.Unregister(ent);
                break;
            case Role.Arm:
                StartArm(ent, part, key == "rotate" ? text : key, (int) value.AsNumber());
                break;
            case Role.StationRadio when key == "channel":
                r.Settings.Remove(part + ".sender");
                r.Settings.Remove(part + ".message");
                r.Settings.Remove(part + ".received");
                break;
            case Role.Light when key == "fade":
                r.Fade = (float) Math.Clamp(value.AsNumber(), 0, 30);
                break;
            case Role.Light when key == "brightness":
                SetLamp(ent, energy: (float) Math.Clamp(value.AsNumber(), 0.05, 3));
                break;
            case Role.Light when key == "direction":
                AimLamp(ent, text == "center" ? null : (float) (value.AsNumber() % 360));
                break;
            case Role.Light when key == "color":
                if (Color.TryFromHex(text, out var color))
                    SetLamp(ent, color);
                break;
            case Role.Light when key == "blink":
                r.Blink = value.Truthy ? (float) Math.Clamp(value.AsNumber(), 0.25, 30) : 0;
                break;
            case Role.Keyboard when key == "prompt":
                r.Prompt = text;
                break;
            case Role.Radio:
            case Role.Wireless:
                if (key == "address")
                    r.Address = text;
                if (key == "to")
                    r.Recipient = text;
                if (key == "channel")
                    r.Channel = text;
                break;
            case Role.Recorder when key == "clear":
                r.Clips.Remove(part);
                break;
            case Role.Hud when key == "color":
                if (Color.TryFromHex(text, out _))
                    r.HudColor = text;
                break;
            case Role.Display:
            case Role.Hud:
                if (key is "1" or "2" or "3" or "4")
                    Panel(ent, part + key, text, proto.Role == Role.Hud);
                break;
            case Role.Intake when key == "filter":
                r.Filter = text;
                break;
            case Role.Machine:
            case Role.Presence:
            case Role.Conveyor:
                if (body.Kind != KindId.Manipulator && key == "face" && Array.IndexOf(Directions, text) is var face && face >= 0)
                {
                    body.Facing = face;
                    body.Machine = null;
                    r.PowerGrant = null;
                    Dirty(ent, body);
                }
                break;
        }
    }

    private void Panel(Device ent, string channel, string text, bool hud)
    {
        var lines = ent.Comp.Lines;
        if (!lines.ContainsKey(channel) && lines.Count >= 4)
            return;
        lines[channel] = text.Length > 60 ? text[..60] : text;
        var output = string.Join("\n", lines.OrderBy(l => l.Key).Select(l => l.Value));
        var body = Comp<GizmoCaseComponent>(ent);
        if (hud)
        {
            if (body.Hud == output && body.HudColor == ent.Comp.HudColor)
                return;
            body.Hud = output;
            body.HudColor = ent.Comp.HudColor;
        }
        else
        {
            if (body.Display == output)
                return;
            body.Display = output;
        }
        Dirty(ent, body);
    }

    private void ClearPanel(Device ent)
    {
        if (TryComp<GizmoCaseComponent>(ent, out var body))
        {
            body.Hud = "";
            body.Loaded = false;
            body.Moving = false;
            Dirty(ent, body);
        }
    }

    private void Command(Device ent, string part, Role role, V value)
    {
        var r = ent.Comp;
        var body = Comp<GizmoCaseComponent>(ent);
        var text = value.ToString();
        var number = value.AsNumber();
        if (!double.IsFinite(number))
            return;
        if (role == Role.Fuse)
        {
            r.Tripped = value.Truthy;
            if (r.Tripped)
            {
                r.Blink = 0;
                _light.SetEnabled(r.Beam ?? ent.Owner, false);
                r.Drive = GizmoDriveMode.Stop;
                _steering.Unregister(ent);
            }
            return;
        }

        if (r.Tripped || !AccessWorld(r))
            return;
        r.Inputs[part] = number;
        switch (role)
        {
            case Role.Injector:
                DoseInjector(ent, part, number);
                return;
            case Role.Arm:
                StartArm(ent, part, text);
                return;
            case Role.SpeechSynthesizer:
                Say(ent, part, text);
                return;
            case Role.Display:
                Panel(ent, part, text, false);
                return;
            case Role.Hud:
                Panel(ent, part, text, true);
                return;
            case Role.Recorder:
                if (text == "clear")
                    r.Clips.Remove(part);
                else
                    r.Settings[part + ".mute"] = Flag(!value.Truthy);
                return;
            case Role.Logger:
                if (r.Journal.Count == 16)
                    r.Journal.Dequeue();
                r.Journal.Enqueue(text);
                Note(ent, text);
                return;
            case Role.Delay:
            case Role.Oscillator:
                r.Settings[part + ".value"] = value;
                if (role == Role.Oscillator)
                {
                    if (number <= 0)
                        r.Pulses.Remove(part);
                    else
                        r.Pulses[part] = _timing.CurTime + TimeSpan.FromSeconds(Math.Clamp(number, 0.2, 60));
                }
                return;
            case Role.Conveyor:
                Belt(ent, text);
                return;
            case Role.DoorControl:
                Door(ent, text);
                return;
            case Role.Rotor when body.Kind != KindId.Manipulator:
                body.Facing = Math.Clamp((int) number, 0, 3);
                Dirty(ent, body);
                return;
            case Role.Intake:
                r.IntakeOpen = value.Truthy;
                return;
            case Role.Radio:
            case Role.StationRadio:
            case Role.Wireless:
                Send(ent, part, text);
                return;
        }

        if (!Ready(ent, "$" + role, role == Role.Printer ? 2f : 0.5f))
            return;
        switch (role)
        {
            case Role.Peripheral:
            case Role.StationLink:
                _deviceLink.InvokePort(ent, text switch
                {
                    "2" => "GizmoB",
                    "3" => "GizmoC",
                    "4" => "GizmoD",
                    _ => "GizmoPulse",
                });
                break;
            case Role.RemoteCamera:
                if (TryComp<SurveillanceCameraComponent>(ent, out var camera))
                    _camera.SetActive(ent, value.Truthy, camera);
                break;
            case Role.Projector:
                if (Ready(ent, "$project", 1f))
                    _popup.PopupEntity(text, ent);
                break;
            case Role.Printer:
                if (Cargo(ent) is { } sheet && TryComp<PaperComponent>(sheet, out var paper))
                {
                    _paper.SetContent((sheet, paper), FormattedMessage.EscapeText(text));
                    ReleaseCargo(ent, sheet, Transform(ent).Coordinates);
                }
                break;
            case Role.Latch:
                body.Locked = value.Truthy;
                if (Machine(ent) is { } target && HasComp<LockComponent>(target) &&
                    r.Operator is { } user && InReach(ent, user) && InReach(user, target))
                {
                    if (body.Locked)
                        _locks.TryLock(target, user);
                    else
                        _locks.TryUnlock(target, user);
                }
                break;
            case Role.Relay:
                UsbOut(ent, value.Truthy);
                break;
            case Role.Magnet:
            case Role.Vacuum:
                if (!value.Truthy)
                    break;
                foreach (var other in _lookup.GetEntitiesInRange(_transform.GetMoverCoordinates(ent), 1.5f))
                {
                    if (other == ent.Owner || !Loose(other) || _container.IsEntityInContainer(other) || !InReach(ent, other))
                        continue;
                    if (role == Role.Magnet)
                    {
                        if (!TryComp<PhysicalCompositionComponent>(other, out var comp) ||
                            !comp.MaterialComposition.Keys.Any(k => k.ToString() == "Steel"))
                            continue;
                        _transform.SetCoordinates(other, _transform.GetMoverCoordinates(ent));
                    }
                    else
                        Store(ent, other);
                    break;
                }
                break;
            case Role.Pusher:
                if (value.Truthy && ClearFront(ent) && At(ent, _transform.GetMoverCoordinates(ent), Loose) is { } pushed)
                    _transform.SetCoordinates(pushed, Facing(ent));
                break;
            case Role.Marker:
                if (Cargo(ent) is { } marked)
                    EnsureComp<GizmoMarkComponent>(marked).Code = text;
                break;
            case Role.Sorter:
            case Role.Ejector:
                if (role == Role.Ejector && !value.Truthy || body.Locked || !ClearFront(ent) || !_container.TryGetContainer(ent, ActiveBin(ent), out var storage))
                    break;
                foreach (var candidate in storage.ContainedEntities)
                {
                    if (role == Role.Sorter && MetaData(candidate).EntityPrototype?.ID != text &&
                        (!TryComp<GizmoMarkComponent>(candidate, out var label) || label.Code != text))
                        continue;
                    if (ReleaseCargo(ent, candidate, Facing(ent)))
                        Enqueue(ent, Ev.Released, part);
                    break;
                }
                break;
            case Role.StackControl:
                r.Settings[part + ".issued"] = V.Zero;
                var status = "empty";
                if (Cargo(ent) is { } stack && TryComp<StackComponent>(stack, out var count))
                {
                    if (body.Locked || Restricted(ent, "arm") || !ClearFront(ent) || FrontItem(ent) != null)
                        status = "blocked";
                    else if (number < 1 || number != Math.Truncate(number) || number > count.Count)
                        status = "short";
                    else if (number == count.Count ? ReleaseCargo(ent, stack, Facing(ent)) :
                             _stack.Split((stack, count), (int) number, Facing(ent)) != null)
                    {
                        r.Settings[part + ".issued"] = new V(number);
                        Enqueue(ent, Ev.Released, part);
                        status = "ok";
                    }
                    else
                        status = "failed";
                }
                r.Settings[part + ".result"] = new V(status);
                break;
            case Role.Pump:
            case Role.Doser:
            case Role.Collector:
            case Role.Sprinkler:
                if (number > 0)
                    TransferLiquid(ent, role, (float) Math.Clamp(number, 0.1, role == Role.Sprinkler ? 10 : 30));
                break;
        }
    }

    private void TransferLiquid(Device ent, Role role, float amount)
    {
        var inlet = _itemSlots.GetItemOrNull(ent, "gizmo_in");
        var outlet = _itemSlots.GetItemOrNull(ent, "gizmo_out");
        Entity<SolutionComponent>? source;
        if (role == Role.Collector)
        {
            if (Puddle(ent) is not { } puddle || !_solutions.TryGetSolution(puddle, "puddle", out source, out _))
                return;
        }
        else if (inlet == null || !_solutions.TryGetDrainableSolution(inlet.Value, out source, out _))
            return;

        if (role == Role.Sprinkler)
        {
            if (!ClearFront(ent))
                return;
            var liquid = _solutions.SplitSolution(source.Value, FixedPoint2.New(amount));
            if (!_puddles.TrySpillAt(Facing(ent), liquid, out _))
                _solutions.AddSolution(source.Value, liquid);
            return;
        }
        if (outlet == null || !_solutions.TryGetRefillableSolution(outlet.Value, out var dest, out var contents))
            return;
        if (role == Role.Doser && (contents.AvailableVolume.Float() < amount || source.Value.Comp.Solution.Volume.Float() < amount))
            return;
        amount = Math.Min(amount, contents.AvailableVolume.Float());
        if (amount > 0)
            _solutions.AddSolution(dest.Value, _solutions.SplitSolution(source.Value, FixedPoint2.New(amount)));
    }
}
