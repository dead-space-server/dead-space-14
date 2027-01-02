// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.PAI;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Maths;

using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{

    private static void CopyChassis(GizmoCaseComponent from, GizmoCaseComponent to)
    {
        to.Denied = new(from.Denied);
        to.Boundary = new(from.Boundary);
        to.FenceGrid = from.FenceGrid;
        to.Fence = from.Fence;
        to.Armor = from.Armor;
        to.Joy = from.Joy;
        to.Nick = from.Nick;
        to.Hunger = from.Hunger;
        to.Paint = from.Paint;
        to.PanelColor = from.PanelColor;
        to.Badge = from.Badge;
        to.FleetNumber = from.FleetNumber;
        to.VolumeLimit = from.VolumeLimit;
        to.Curiosity = from.Curiosity;
        to.Kindness = from.Kindness;
        to.Irritation = from.Irritation;
        to.Fatigue = from.Fatigue;
        to.Boredom = from.Boredom;
        to.Loneliness = from.Loneliness;
    }

    private bool BlockedPart(EntityUid uid, Role role) => role switch
    {
        Role.Radio or Role.Wireless or Role.StationRadio => Restricted(uid, "radio"),
        Role.Motor => Restricted(uid, "move"),
        Role.Arm or Role.Puller => Restricted(uid, "arm"),
        Role.SoundBank or Role.Speaker or Role.SpeechSynthesizer => Restricted(uid, "audio"),
        Role.Machine or Role.Conveyor or Role.DoorControl or Role.StationLink or Role.Usb or Role.Peripheral => Restricted(uid, "station"),
        _ => false,
    };

    private bool SetHardware(Device dev, EntityUid user, GizmoCaseComponent body, string key, string value)
    {
        switch (key)
        {
            case "firmware" when dev.Comp.Operator == user && value.Length <= 32:
                dev.Comp.UpdateSource = null;
                if (value == "off")
                    return true;
                var sources = _wireless.Where(id => id != dev.Owner && TryComp<GizmoRuntimeComponent>(id, out var peer) &&
                    peer.Address == value && value != "" && peer.Channel == dev.Comp.Channel && peer.Operator == user &&
                    Transform(id).GridUid == Transform(dev).GridUid).Take(2).ToArray();
                if (sources.Length != 1)
                    return false;
                dev.Comp.UpdateSource = sources[0];
                dev.Comp.UpdateUntil = _timing.CurTime + TimeSpan.FromSeconds(30);
                return true;
            case "allow":
            case "deny":
                var list = value.Split(',', StringSplitOptions.TrimEntries);
                if (list.Any(k => k is not ("move" or "arm" or "audio" or "station" or "people" or "weapons" or "radio")))
                    return false;
                foreach (var k in list)
                {
                    if (key == "allow")
                        body.Denied.Remove(k);
                    else
                        body.Denied.Add(k);
                }
                if (body.Denied.Contains("arm") && dev.Comp.ArmWork is { } job)
                    _jobs.Cancel(job.Id);
                if (body.Denied.Contains("move"))
                {
                    dev.Comp.Drive = GizmoDriveMode.Stop;
                    dev.Comp.Jobs.Clear();
                    _steering.Unregister(dev);
                }
                if (body.Denied.Contains("audio"))
                    dev.Comp.Tones.Clear();
                break;
            case "zone" when value == "mark" && Transform(user).GridUid is { } grid:
                if (body.Boundary.Count >= 2 || grid != body.FenceGrid)
                    body.Boundary.Clear();
                body.Fence = false;
                body.FenceGrid = grid;
                body.Boundary.Add(_transform.ToCoordinates(grid, _transform.GetMapCoordinates(user)).Position.Floored());
                break;
            case "zone" when value == "off" || value == "on" && body.Boundary.Count == 2:
                body.Fence = value == "on";
                break;
            case "sirenlight" when dev.Comp.Hardware.Contains("Siren") && value is "medical" or "security" or "amber":
                body.DefaultSirenLights = value;
                break;
            case "sirensound" when dev.Comp.Hardware.Contains("Siren") && value is "medical" or "security" or "silent":
                body.DefaultSirenSound = value;
                break;
            case "volume" when int.TryParse(value, out var limit) && limit is >= 0 and <= 100:
                body.VolumeLimit = limit;
                break;
            case "paint" or "panel" or "number" or "badge" when Livery(body, key, value):
                break;
            default:
                return false;
        }
        Dirty(dev.Owner, body);
        return true;
    }

    private static float Volume(GizmoCaseComponent body, int requested = 100) =>
        -4 + 20 * MathF.Log10(Math.Max(1, Math.Min(requested, body.VolumeLimit)) / 100f);

    private static bool Livery(GizmoCaseComponent body, string key, string value)
    {
        switch (key)
        {
            case "paint" or "stripe" when ValidPaint(value): body.Paint = value; break;
            case "panel" when ValidPaint(value): body.PanelColor = value; break;
            case "badge" when value is "engineering" or "cargo" or "science" or "security" or "medical" or "service" or "off":
                body.Badge = value == "off" ? "" : value;
                break;
            case "number" when value == "off": body.FleetNumber = -1; break;
            case "number" when int.TryParse(value, out var number) && number is >= 0 and <= 99:
                body.FleetNumber = number;
                break;
            default: return false;
        }
        return true;
    }

    private static bool ValidPaint(string value) =>
        value is "steel" or "red" or "blue" or "green" or "gold" or "violet" or "medical" or "security" or "science";

    private bool WithinFence(EntityUid uid, EntityCoordinates coordinates)
    {
        if (!TryComp<GizmoCaseComponent>(uid, out var body) || !body.Fence)
            return true;
        if (body.Boundary.Count != 2 || body.FenceGrid is not { } grid || TerminatingOrDeleted(grid) ||
            Transform(uid).GridUid != grid || !coordinates.IsValid(EntityManager))
            return false;
        var tile = _transform.ToCoordinates(grid, _transform.ToMapCoordinates(coordinates)).Position.Floored();
        var a = body.Boundary[0];
        var b = body.Boundary[1];
        return tile.X >= Math.Min(a.X, b.X) && tile.X <= Math.Max(a.X, b.X) &&
            tile.Y >= Math.Min(a.Y, b.Y) && tile.Y <= Math.Max(a.Y, b.Y);
    }

    private void PetRobot(EntityUid uid, EntityUid user, string what)
    {
        if (!TryComp<GizmoRuntimeComponent>(uid, out var r) || !InReach(uid, user) ||
            !r.Hardware.Contains("Companion") || !Ready((uid, r), "pet", 1f))
            return;
        var body = Comp<GizmoCaseComponent>(uid);
        body.Joy = Math.Min(100, body.Joy + 5);
        body.Loneliness = Math.Max(0, body.Loneliness - 25);
        body.Irritation = Math.Max(0, body.Irritation - 5);
        body.Pose = "heart";
        r.EndPose = _timing.CurTime + TimeSpan.FromSeconds(1);
        Dirty(uid, body);
        Enqueue(uid, Ev.Event, what, "value", new V(body.Joy), user);
    }

    private V SampleColor(EntityUid uid)
    {
        if (_solutions.TryGetDrainableSolution(uid, out _, out var blend) && blend.Volume > 0)
            return new V(blend.GetColor(_proto).ToHexNoAlpha());
        if (_solutions.TryGetSolution(uid, "puddle", out _, out var spill) && spill.Volume > 0)
            return new V(spill.GetColor(_proto).ToHexNoAlpha());
        if (TryComp<Content.Server.Atmos.Piping.Components.AtmosPipeColorComponent>(uid, out var pipe))
            return new V(pipe.Color.ToHexNoAlpha());
        if (TryComp<GizmoCaseComponent>(uid, out var body))
            return new V(body.Paint);
        if (TryComp<Robust.Server.GameObjects.PointLightComponent>(uid, out var lamp))
        {
            var tint = lamp.Color;
            return new V(tint.ToHexNoAlpha());
        }
        if (TryComp<Content.Shared.Crayon.CrayonComponent>(uid, out var crayon))
        {
            var color = crayon.Color;
            return new V(color.ToHexNoAlpha());
        }
        if (TryComp<Content.Shared.Light.Components.LightBulbComponent>(uid, out var light))
            return new V(light.Color.ToHexNoAlpha());
        return V.Zero;
    }

    private void OnKitLost(Device dev, ref EntityTerminatingEvent args)
    {
        if (dev.Comp.Hardware.Contains("Distress") && !_container.IsEntityInContainer(dev) &&
            Transform(dev).MapID != MapId.Nullspace && Transform(dev).Coordinates.IsValid(EntityManager) &&
            !TerminatingOrDeleted(Transform(dev).ParentUid))
        {
            var location = Transform(dev).Coordinates;
            var radio = PartsOf(dev, Role.Radio).FirstOrDefault();
            var beacon = SpawnAtPosition("GizmoRescueBeacon", location);
            var sos = EnsureComp<GizmoRescueComponent>(beacon);
            sos.Position = location;
            sos.Frequency = (int) Math.Round((radio == null ? DefaultFrequency :
                dev.Comp.Frequencies.GetValueOrDefault(radio, DefaultFrequency)) * 10);
            if (Restricted(dev, "radio"))
                sos.Pulses = 0;
        }
    }

    private void OnLiftAttempt(EntityUid uid, GizmoRuntimeComponent component, Content.Shared.Item.GettingPickedUpAttemptEvent args)
    {
        Device dev = (uid, component);
        if (args.ShowPopup && dev.Comp.Hardware.Contains("Companion") && Ready(dev, "lift", 0.6f))
            Enqueue(dev, Ev.Event, "lift", subject: args.User);
    }

    private void OnKitDamage(Device dev, ref DamageModifyEvent args)
    {
        var r = dev.Comp;
        var amount = (float) args.Damage.GetTotal().Double();
        if (amount <= 0 || !TryComp<GizmoCaseComponent>(dev, out var body) || r.Tripped)
            return;
        if (body.Guard && r.Hardware.Contains("Guard") && body.Armor > 0 &&
            args.Origin is { } source && !TerminatingOrDeleted(source) &&
            System.Numerics.Vector2.Dot(_transform.GetWorldRotation(dev).ToWorldVec(),
                _transform.GetWorldPosition(source) - _transform.GetWorldPosition(dev)) > 0)
        {
            var absorbed = Math.Min(body.Armor, amount * 0.6f);
            args.Damage *= 1f - absorbed / amount;
            body.Armor -= absorbed;
            if (body.Armor <= 0)
            {
                body.Guard = false;
                Dirty(dev.Owner, body);
                _movement.RefreshMovementSpeedModifiers(dev);
            }
        }
        var incoming = amount;
        amount = (float) args.Damage.GetTotal().Double();
        if (amount >= 12 && _random.Prob(Math.Min(0.8f, amount / 60)) && TryComp<GizmoBoardComponent>(r.Board, out var board) &&
            r.Parts.Count != 0 && Ready(dev, "break", 5))
        {
            var (name, index) = r.Parts.ElementAt(_random.Next(r.Parts.Count));
            if (r.Net.Protos[index] is { } proto && proto.Pins.Count > 0)
            {
                var health = Math.Max(0, board.Condition.GetValueOrDefault(name, 100) - (int) Math.Clamp(amount * 2, 25f, 100f));
                board.Condition[name] = health;
                var pin = _random.Next(proto.Pins.Count);
                var joint = GizmoNetlist.JointKey(board.Layout.Parts[index], proto.Pins[pin]);
                board.Joints[joint] = Math.Min(board.Joints.GetValueOrDefault(joint, 1f), health == 0 ? 0.1f : 0.4f);
                r.Net.FlakyPins.Add(new GizmoPinRef(index, pin));
                if (health == 0)
                {
                    r.Net.Powered[index] = false;
                    r.HardwareChanged = true;
                }
                Dirty(r.Board, board);
                Enqueue(dev, Ev.Event, "fault", "value", new V(name));
            }
        }
        if (r.Hardware.Contains("ImpactLog"))
        {
            r.HitAmount = incoming;
            r.LastHit = args.Damage.DamageDict.MaxBy(k => k.Value).Key;
            r.HitFrom = args.Origin is { } from && !TerminatingOrDeleted(from)
                ? (_transform.GetWorldPosition(from) - _transform.GetWorldPosition(dev)).ToWorldAngle().GetCardinalDir().ToString()
                : "";
        }
        if (r.Hardware.Contains("Companion"))
        {
            body.Joy = Math.Max(0, body.Joy - 10);
            body.Irritation = Math.Min(100, body.Irritation + 15);
        }
        if ((r.Hardware.Contains("ImpactLog") || r.Hardware.Contains("Companion")) && Ready(dev, "hit", 0.25f))
            Enqueue(dev, Ev.Event, "hit", "value", new V(amount));
    }

    private void PlayNote(Device dev, GizmoCaseComponent body, string instrument, float note, int volume, double duration)
    {
        var r = dev.Comp;
        if (r.NoteSource is { } source)
            _audio.Stop(source);
        r.NoteSource = volume == 0 ? null : _audio.PlayPvs(SoundBank[instrument], dev,
            AudioParams.Default.WithVolume(Volume(body, volume)).WithPitchScale(MathF.Pow(2, note / 12)))?.Entity;
        r.NoteEnd = _timing.CurTime + TimeSpan.FromSeconds(duration);
    }

    private void NextNote(Device dev, GizmoCaseComponent body, TimeSpan now)
    {
        var r = dev.Comp;
        if (r.Score is not { } notes || body.VolumeLimit <= 0 || Restricted(dev, "audio") || r.Tripped)
        {
            r.Score = null;
            return;
        }
        var duration = 60.0 / Math.Clamp(r.Beat, 40, 200);
        r.NextStep = now + TimeSpan.FromSeconds(duration);
        if (!SpendGlobal(ref _signalsRemaining))
            return;
        PlayNote(dev, body, r.Instrument, notes[r.Step++], r.Gain, duration);
        if (r.Step < notes.Length)
            return;
        r.Step = 0;
        if (!r.Repeat)
            r.Score = null;
    }

    private void AimLamp(Device dev, float? direction)
    {
        var r = dev.Comp;
        var source = r.Beam ?? dev.Owner;
        if (!TryComp<Robust.Server.GameObjects.PointLightComponent>(source, out var lamp))
            return;

        if (direction is { } angle)
        {
            r.Beam ??= SpawnAttachedTo("GizmoLightCone", new EntityCoordinates(dev.Owner, default));
            _transform.SetLocalRotation(r.Beam.Value, Angle.FromDegrees(angle));
        }
        else
            r.Beam = null;

        var target = r.Beam ?? dev.Owner;
        if (source == target)
            return;
        _light.SetColor(target, lamp.Color);
        _light.SetEnergy(target, lamp.Energy);
        _light.SetRadius(target, lamp.Radius);
        _light.SetEnabled(target, lamp.Enabled);
        _light.SetEnabled(source, false);
        if (source != dev.Owner)
            QueueDel(source);
    }

    private void SetLamp(Device dev, Color? color = null, float? energy = null)
    {
        if (!TryComp<Robust.Server.GameObjects.PointLightComponent>(dev.Comp.Beam ?? dev.Owner, out var lamp))
            return;
        var r = dev.Comp;
        r.Lamp = (lamp.Color, color ?? r.Lamp?.Target ?? lamp.Color, lamp.Energy,
            energy ?? r.Lamp?.To ?? lamp.Energy, _timing.CurTime, r.Fade);
        UpdateLamp(dev, _timing.CurTime);
    }

    private void UpdateLamp(Device dev, TimeSpan now)
    {
        var r = dev.Comp;
        if (r.Lamp is not { } change)
            return;
        r.NextLamp = now + TimeSpan.FromSeconds(0.1);
        var t = change.Duration == 0 ? 1f : Math.Clamp((float) (now - change.At).TotalSeconds / change.Duration, 0, 1);
        _light.SetColor(r.Beam ?? dev.Owner, Color.InterpolateBetween(change.Start, change.Target, t));
        _light.SetEnergy(r.Beam ?? dev.Owner, change.From + (change.To - change.From) * t);
        if (t >= 1)
            r.Lamp = null;
    }

    private void UpdateEffects(Device dev, GizmoCaseComponent body, TimeSpan now)
    {
        var r = dev.Comp;
        if (r.Lamp != null && now >= r.NextLamp)
            UpdateLamp(dev, now);
        if (r.Score != null && now >= r.NextStep)
            NextNote(dev, body, now);
        if (r.NoteSource is { } playing && (now >= r.NoteEnd || body.VolumeLimit == 0 || Restricted(dev, "audio")))
            r.NoteSource = _audio.Stop(playing);
    }

    private void KitTick(Device dev, GizmoCaseComponent body, TimeSpan now)
    {
        var r = dev.Comp;
        if (r.RaceDeadline != default && now >= r.RaceDeadline)
            AnnounceWinner(dev);
        if (body.Guard || r.Barrier != null)
            SyncGuard(dev, body);
        if (r.Cycle != null)
            CycleTick(dev);
        if ((r.WatchedMachine != null || r.LastShuttle != "") && now >= r.NextMachine)
        {
            r.NextMachine = now + TimeSpan.FromSeconds(1);
            MachineTick(dev);
        }
        if (r.BlinkEnd != default && now >= r.BlinkEnd)
        {
            body.Eyes = r.OpenEyes;
            r.BlinkEnd = default;
            Dirty(dev.Owner, body);
        }
        for (var slot = 0; slot < body.Projections.Length; slot++)
        {
            if (body.Projections[slot].Length == 0 || now < r.StageEnd[slot])
                continue;
            body.Projections[slot] = "";
            Dirty(dev.Owner, body);
        }
        if (body.Pose != "" && now >= r.EndPose)
        {
            body.Pose = "";
            Dirty(dev.Owner, body);
        }
        if (r.Hardware.Contains("Companion") && now >= r.NextPet)
        {
            r.NextPet = now + TimeSpan.FromSeconds(30);
            body.Hunger = Math.Min(100, body.Hunger + 2);
            body.Fatigue = Math.Clamp(body.Fatigue + (body.Eyes == "sleep" ? -12 : 2), 0, 100);
            body.Boredom = Math.Min(100, body.Boredom + 1 + body.Curiosity / 40);
            body.Loneliness = Math.Min(100, body.Loneliness + 1 + body.Kindness / 40);
            if (body.Fatigue >= 75 || body.Boredom >= 75 || body.Loneliness >= 75)
            {
                body.Joy = Math.Max(0, body.Joy - 2);
                Enqueue(dev, Ev.Event, "need", "value", new V(body.Fatigue >= 75 ? "rest" : body.Boredom >= 75 ? "play" : "attention"));
            }
            if (body.Hunger > 60)
                body.Joy = Math.Max(0, body.Joy - 2);
            if (body.Hunger == 60)
                Enqueue(dev, Ev.Event, "hungry");
        }
        if (body.Kind != GizmoCaseKind.Robot)
            return;
        var held = Held(dev) is { } item ? MetaData(item).EntityPrototype?.ID ?? "" : "";
        if (held != body.Grip)
        {
            body.Grip = held;
            Dirty(dev.Owner, body);
            Enqueue(dev, Ev.Event, held == "" ? "emptyhand" : "pickup", "value", new V(held));
        }
        if (r.Drive != GizmoDriveMode.Stop && (body.Magnetic || !WithinFence(dev, Transform(dev).Coordinates)))
        {
            r.Drive = GizmoDriveMode.Stop;
            _steering.Unregister(dev);
            r.NavigationError = "BOUNDARY";
            Enqueue(dev, Ev.Event, "boundary");
        }
    }

    private V? KitCall(Device dev, string command, V[] args)
    {
        var r = dev.Comp;
        var body = Comp<GizmoCaseComponent>(dev);
        var a = args.ElementAtOrDefault(0);
        var b = args.ElementAtOrDefault(1);
        var id = a.ToString();
        var now = _timing.CurTime;
        switch (command)
        {
            case "child": return ChildCall(dev, args.Length == 0 ? "" : id, b);
            case "port" when r.Parts.TryGetValue(id, out var index) && r.Net.Protos[index] is { } proto &&
                TryComp<GizmoBoardComponent>(r.Board, out var board):
                if (b.ToString() == "health")
                    return new V(board.Condition.GetValueOrDefault(id, 100));
                if (board.Condition.GetValueOrDefault(id, 100) <= 0)
                    return new V("broken");
                if (args.Length == 1)
                    return new V(!r.Net.Powered[index] ? "off" : r.Net.IsFlaky(index) ? "fault" : "ok");
                return new V(board.Layout.Contacts.GetValueOrDefault(id + "." + b, ""));
            case "station":
            case "machine":
            case "lightgroup":
                return StationCall(dev, command, args);
            case "finish" when r.Hardware.Contains("RaceClock"):
                return Race(dev, id, b);
            case "zone":
                return args.Length == 0 ? Flag(body.Fence) : Flag(a.Object is { } o && !TerminatingOrDeleted(o) &&
                    WithinFence(dev, Transform(o).Coordinates));
            case "pilot" when Module(dev, Role.Mmi, out _):
                return new V(!PilotedByMind(dev) ? "" :
                    HasComp<PAIComponent>(_itemSlots.GetItemOrNull(dev, body.MmiSlot)) ? "pai" : "mmi");
            case "eyes" when body.Kind == GizmoCaseKind.Robot && r.Hardware.Contains("Animator"):
                if (id is not ("normal" or "alert" or "happy" or "sleep" or "squint" or "surprise" or "sad" or "angry"
                    or "love" or "left" or "right" or "blink" or "off"))
                    return V.Zero;
                if (body.Eyes == id || id == "off" && body.Eyes == "")
                    return V.One;
                r.OpenEyes = body.Eyes;
                r.BlinkEnd = id == "blink" ? now + TimeSpan.FromSeconds(0.18) : default;
                body.Eyes = id == "off" ? "" : id;
                break;
            case "paint" when r.Hardware.Contains("Animator") &&
                Livery(body, args.Length > 1 ? id : "paint", args.Length > 1 ? b.ToString() : id):
                break;
            case "stage" when r.Hardware.Contains("HoloStage") && args.Length >= 2:
                var slot = (int) b.AsNumber();
                if (slot is < 1 or > 4 || id is not ("cat" or "star" or "warning" or "heart" or "flag" or "off") ||
                    !Ready(dev, "holo" + slot, 0.2f))
                    return V.Zero;
                slot--;
                body.Projections[slot] = id == "off" ? "" : id;
                body.ProjectionX[slot] = Math.Clamp((int) args.ElementAtOrDefault(2).AsNumber(), -24, 24);
                body.ProjectionY[slot] = Math.Clamp((int) args.ElementAtOrDefault(3).AsNumber(), -12, 24);
                body.ProjectionAngle[slot] = (int) args.ElementAtOrDefault(4).AsNumber() % 360;
                r.StageEnd[slot] = now + TimeSpan.FromSeconds(5);
                break;
            case "emote" when r.Hardware.Contains("Animator") && id is "wave" or "salute" or "hat" or "dance" or "bow" or "jump":
            case "stage" when r.Hardware.Contains("HoloStage") && id is "cat" or "star" or "warning" or "heart" or "flag":
                if (!Ready(dev, "pose", 1f))
                    return V.Zero;
                body.Pose = id;
                r.EndPose = now + TimeSpan.FromSeconds(command == "stage" ? 5 : 1);
                break;
            case "magnet" when r.Hardware.Contains("MagBoot") && body.Kind == GizmoCaseKind.Robot &&
                !Restricted(dev, "move") && !PilotedByMind(dev) && !body.FlightEngine && Ready(dev, "feet", 1):
                var want = a.AsNumber() != 0;
                if (body.Magnetic == want)
                    return V.One;
                if (want && (Transform(dev).GridUid == null || Transform(dev).Anchored ||
                    !_transform.AnchorEntity(dev.Owner, Transform(dev).Coordinates)))
                    return V.Zero;
                if (!want)
                    _transform.Unanchor(dev);
                body.Magnetic = want;
                _steering.Unregister(dev);
                break;
            case "shield" when r.Hardware.Contains("Guard") && body.Armor > 0 && body.Kind == GizmoCaseKind.Robot &&
                Ready(dev, "guard", 1):
                body.Guard = a.AsNumber() != 0;
                SyncGuard(dev, body);
                _movement.RefreshMovementSpeedModifiers(dev);
                _movement.RefreshWeightlessModifiers(dev);
                break;
            case "beaconalert" when r.Hardware.Contains("Distress") && !Restricted(dev, "audio") && Ready(dev, "sos", 10):
                if (body.VolumeLimit > 0)
                    _audio.PlayPvs(body.BeepSound, dev, AudioParams.Default.WithVolume(Volume(body)));
                Enqueue(dev, Ev.Event, "sos");
                return V.One;
            case "pet" when r.Hardware.Contains("Companion"):
                if (id == "name" && b.ToString().Length <= 20)
                    body.Nick = b.ToString();
                if (id == "feed" && Ready(dev, "feed", 15))
                    body.Hunger = Math.Max(0, body.Hunger - 10);
                if (id == "rest" && Ready(dev, "pet.rest", 10))
                    body.Fatigue = Math.Max(0, body.Fatigue - 20);
                if (id == "play" && Ready(dev, "pet.play", 10))
                {
                    body.Boredom = Math.Max(0, body.Boredom - 20);
                    body.Joy = Math.Min(100, body.Joy + 5);
                    body.Fatigue = Math.Min(100, body.Fatigue + 3);
                }
                if (id == "attention" && Ready(dev, "pet.attention", 10))
                    body.Loneliness = Math.Max(0, body.Loneliness - 15);
                return new V(body.Hunger);
            case "mood" when r.Hardware.Contains("Companion") && args.Length > 0:
                if (args.Length > 1)
                {
                    var value = Math.Clamp((int) b.AsNumber(), 0, 100);
                    switch (id)
                    {
                        case "joy": body.Joy = value; break;
                        case "curiosity": body.Curiosity = value; break;
                        case "friendliness": body.Kindness = value; break;
                        case "irritation": body.Irritation = value; break;
                        default: return V.Zero;
                    }
                }
                return HardwareRead(dev, "Companion", id);
            case "mood" when r.Hardware.Contains("Companion"):
                return new V(body.Joy);
            case "music" when r.Hardware.Contains("Synth"):
                if (a.ToString() == "stop")
                {
                    r.Score = null;
                    r.NoteSource = _audio.Stop(r.NoteSource);
                    return V.One;
                }
                if (args.Length == 0)
                    return Flag(r.Score != null);
                if (a.List is not { Cells.Length: > 0 and <= 128 } list ||
                    list.Cells.Any(v => v.AsNumber() is < -12 or > 12) || Restricted(dev, "audio") ||
                    body.VolumeLimit <= 0 || !Ready(dev, "music", 0.5f))
                    return V.Zero;
                var voice = args.Length > 3 ? args[3].ToString() : "chime";
                if (voice is not ("beep" or "ding" or "click" or "chime" or "boop"))
                    return V.Zero;
                r.Instrument = voice;
                r.Score = list.Cells.Select(v => (int) v.AsNumber()).ToArray();
                r.Step = 0;
                r.Repeat = b.Truthy;
                r.Gain = args.Length > 2 ? Math.Clamp((int) args[2].AsNumber(), 0, 100) : 80;
                r.NextStep = now;
                return V.One;
            case "rhythm" when r.Hardware.Contains("Synth"):
                if (args.Length != 0)
                    r.Beat = Math.Clamp((int) a.AsNumber(), 40, 200);
                return new V((int) (now.TotalSeconds * r.Beat / 60));
            case "note" when r.Hardware.Contains("Synth") && a.AsNumber() is >= -12 and <= 12 &&
                !Restricted(dev, "audio") && body.VolumeLimit > 0 && Ready(dev, "note", 0.25f) && SpendGlobal(ref _signalsRemaining):
                r.Score = null;
                var instrument = args.Length > 1 ? b.ToString() : "beep";
                if (instrument is not ("beep" or "ding" or "click" or "chime" or "boop"))
                    return V.Zero;
                var duration = args.Length > 2 ? Math.Clamp(args[2].AsNumber(), 0.05, 2) : 0.4;
                var volume = args.Length > 3 ? Math.Clamp((int) args[3].AsNumber(), 0, 100) : 80;
                PlayNote(dev, body, instrument, (float) a.AsNumber(), volume, duration);
                return V.One;
            default:
                return null;
        }
        Dirty(dev.Owner, body);
        return V.One;
    }
}
