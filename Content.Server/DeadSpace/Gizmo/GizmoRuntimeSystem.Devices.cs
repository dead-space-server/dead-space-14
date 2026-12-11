// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Server.Administration;
using Content.Server.Atmos.EntitySystems;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Power.Components;
using Content.Server.Singularity.EntitySystems;
using Content.Server.Stack;
using Content.Server.SurveillanceCamera;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Singularity.Components;
using Content.Shared.Stacks;
using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private readonly AtmosphereSystem _atmos = default!;
    [Dependency] private readonly DeviceLinkSystem _deviceLink = default!;
    [Dependency] private readonly EmitterSystem _emitter = default!;
    [Dependency] private readonly ExamineSystemShared _examine = default!;
    [Dependency] private readonly GunSystem _gun = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly QuickDialogSystem _dialog = default!;
    [Dependency] private readonly SharedDoorSystem _doors = default!;
    [Dependency] private readonly SharedIdCardSystem _idCard = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedPowerReceiverSystem _power = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly StackSystem _stack = default!;
    [Dependency] private readonly SurveillanceCameraSystem _camera = default!;

    private const float WirelessRange = 10f;
    private const float ScanRange = 8f;
    private const double DefaultFrequency = 1459;

    private static readonly Dictionary<string, SoundSpecifier> SoundBank = new()
    {
        ["beep"] = new SoundPathSpecifier("/Audio/Machines/twobeep.ogg"),
        ["ding"] = new SoundPathSpecifier("/Audio/Machines/ding.ogg"),
        ["buzz"] = new SoundPathSpecifier("/Audio/Machines/buzz-sigh.ogg"),
        ["alarm"] = new SoundPathSpecifier("/Audio/Machines/alarm.ogg"),
        ["honk"] = new SoundPathSpecifier("/Audio/Items/bikehorn.ogg"),
        ["chime"] = new SoundPathSpecifier("/Audio/Machines/chime.ogg"),
        ["click"] = new SoundPathSpecifier("/Audio/Machines/machine_switch.ogg"),
        ["boop"] = new SoundPathSpecifier("/Audio/Machines/beep.ogg"),
    };

    private readonly record struct Queued(EntityUid Gizmo, GizmoEventKind Kind, string Target, string Variable, GizmoValue Value);

    private readonly List<Queued> _queue = new();
    private readonly List<Queued> _processing = new();
    private readonly Dictionary<EntityUid, TimeSpan> _gateCooldown = new();

    private void InitializeDevices()
    {
        SubscribeLocalEvent<GizmoCaseComponent, SignalReceivedEvent>(OnSignal);
        SubscribeLocalEvent<GizmoCaseComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<GizmoCaseComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<GizmoCaseComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<GizmoCaseComponent, ActivateImplantEvent>(OnImplantActivated);
    }

    private void Enqueue(EntityUid gizmo, GizmoEventKind kind, string target, string variable = "", GizmoValue value = default)
    {
        if (_queue.Count < 256)
            _queue.Add(new Queued(gizmo, kind, target, variable, value));
    }

    private void ProcessQueue()
    {
        if (_queue.Count == 0)
            return;

        _processing.Clear();
        _processing.AddRange(_queue);
        _queue.Clear();
        foreach (var item in _processing)
        {
            if (!TryComp<GizmoRuntimeComponent>(item.Gizmo, out var runtime))
                continue;
            if (item.Variable.Length > 0 && runtime.Vm != null)
                runtime.Vm.Variables[item.Variable] = item.Value;
            Fire((item.Gizmo, runtime), item.Kind, item.Target);
        }
    }

    private bool Has(Entity<GizmoRuntimeComponent> ent, GizmoPartRole role, out string name)
    {
        foreach (var (part, i) in ent.Comp.Parts)
        {
            if (ent.Comp.Net.Protos[i]?.Role == role && ent.Comp.Net.Powered[i])
            {
                name = part;
                return true;
            }
        }

        name = "";
        return false;
    }

    private IEnumerable<string> PartsOf(Entity<GizmoRuntimeComponent> ent, GizmoPartRole role)
    {
        foreach (var (part, i) in ent.Comp.Parts)
        {
            if (ent.Comp.Net.Protos[i]?.Role == role && ent.Comp.Net.Powered[i])
                yield return part;
        }
    }

    private GizmoCaseKind Kind(EntityUid uid) => TryComp<GizmoCaseComponent>(uid, out var gizmo) ? gizmo.Kind : GizmoCaseKind.Handheld;

    #region Lifecycle

    private void BootDevices(Entity<GizmoRuntimeComponent> ent)
    {
        if (TryComp<SurveillanceCameraComponent>(ent, out var camera))
            _camera.SetActive(ent, Has(ent, GizmoPartRole.RemoteCamera, out _), camera);

        if (Kind(ent) == GizmoCaseKind.Robot && TryComp<GizmoCaseComponent>(ent, out var gizmo) &&
            _itemSlots.GetItemOrNull(ent, gizmo.MmiSlot) is { } mmi)
            ConnectMmi(ent, mmi);
    }

    private void ShutdownDevices(EntityUid uid)
    {
        if (TryComp<SurveillanceCameraComponent>(uid, out var camera))
            _camera.SetActive(uid, false, camera);

        if (TryComp<GizmoCaseComponent>(uid, out var gizmo) && _itemSlots.GetItemOrNull(uid, gizmo.MmiSlot) is { } mmi &&
            _mind.TryGetMind(uid, out var mindId, out var mind))
            _mind.TransferTo(mindId, mmi, true, mind: mind);
    }

    private void ConnectMmi(Entity<GizmoRuntimeComponent> ent, EntityUid mmi)
    {
        if (!Has(ent, GizmoPartRole.Mmi, out _))
        {
            _popup.PopupEntity(Loc.GetString("gizmo-mmi-no-interface"), ent, PopupType.SmallCaution);
            return;
        }

        if (!_mind.TryGetMind(mmi, out var mindId, out var mind))
            return;

        _mind.TransferTo(mindId, ent, true, mind: mind);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(mind.OwnedEntity):player} took control of gizmo robot {ToPrettyString(ent):robot} through an MMI");
    }

    private bool PilotedByMind(EntityUid uid)
    {
        return _mind.TryGetMind(uid, out _, out _);
    }

    #endregion

    #region Events from the world

    private void OnSignal(Entity<GizmoCaseComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port != ent.Comp.TriggerPort || !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        foreach (var part in PartsOf((ent, runtime), GizmoPartRole.StationLink))
        {
            Direct((ent, runtime), runtime.Parts[part], 1);
            Enqueue(ent, GizmoEventKind.Signal, part, "signal", new GizmoValue("1"));
        }
    }

    private void OnAfterInteract(Entity<GizmoCaseComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (ent.Comp.Kind == GizmoCaseKind.Airlock && HasComp<DoorComponent>(target))
        {
            ent.Comp.LinkedDoor = target;
            _popup.PopupEntity(Loc.GetString("gizmo-airlock-linked", ("door", target)), ent, args.User);
            args.Handled = true;
            return;
        }

        if (ent.Comp.Kind != GizmoCaseKind.Scanner || !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        args.Handled = true;
        Scan((ent, runtime), target);
        _popup.PopupEntity(Loc.GetString("gizmo-scanner-scanned", ("target", target)), ent, args.User);
    }

    private void Scan(Entity<GizmoRuntimeComponent> ent, EntityUid target)
    {
        ent.Comp.Target = target;
        Enqueue(ent, GizmoEventKind.Scan, "", "scanned", new GizmoValue(Name(target)));
    }

    private void OnCollide(Entity<GizmoCaseComponent> ent, ref StartCollideEvent args)
    {
        if (ent.Comp.Kind != GizmoCaseKind.Gate || !HasComp<MobStateComponent>(args.OtherEntity) ||
            !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        var now = _timing.CurTime;
        if (_gateCooldown.TryGetValue(args.OtherEntity, out var next) && now < next)
            return;

        _gateCooldown[args.OtherEntity] = now + TimeSpan.FromSeconds(2);
        if (_gateCooldown.Count > 128)
            _gateCooldown.Clear();
        Scan((ent, runtime), args.OtherEntity);
    }

    private void OnInteractUsing(Entity<GizmoCaseComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Kind != GizmoCaseKind.Bank || !TryComp<StackComponent>(args.Used, out var stack) ||
            stack.StackTypeId != "Credit")
            return;

        args.Handled = true;
        var amount = stack.Count;
        ent.Comp.Balance += amount;
        Dirty(ent);
        QueueDel(args.Used);
        _popup.PopupEntity(Loc.GetString("gizmo-bank-deposit", ("amount", amount), ("balance", ent.Comp.Balance)), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} deposited {amount} spesos into gizmo {ToPrettyString(ent):gizmo}");
        if (HasComp<GizmoRuntimeComponent>(ent))
            Enqueue(ent, GizmoEventKind.Money, "", "amount", new GizmoValue(amount));
    }

    private void OnImplantActivated(Entity<GizmoCaseComponent> ent, ref ActivateImplantEvent args)
    {
        if (args.Handled || !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        args.Handled = true;
        Press((ent, runtime), args.Performer);
    }

    private bool OpenKeyboard(Entity<GizmoRuntimeComponent> ent, EntityUid user)
    {
        if (!Has(ent, GizmoPartRole.Keyboard, out var keyboard) || !TryComp<ActorComponent>(user, out var actor))
            return false;

        var gizmo = ent.Owner;
        _dialog.OpenDialog<string>(actor.PlayerSession, Loc.GetString("gizmo-keyboard-title"), Loc.GetString("gizmo-keyboard-prompt"), text =>
        {
            if (!TryComp<GizmoRuntimeComponent>(gizmo, out var live))
                return;
            var clipped = text.Length > 120 ? text[..120] : text;
            live.Typed = clipped;
            Enqueue(gizmo, GizmoEventKind.Type, keyboard, "typed", new GizmoValue(clipped));
        });
        return true;
    }

    #endregion

    #region Sensors

    private EntityUid? ResolveTarget(Entity<GizmoRuntimeComponent> ent, float range = 3f)
    {
        if (ent.Comp.Target is { } target && !TerminatingOrDeleted(target))
        {
            var distance = (_transform.GetWorldPosition(target) - _transform.GetWorldPosition(ent)).Length();
            if (distance <= ScanRange && Transform(target).MapID == Transform(ent).MapID)
                return target;
        }

        return Nearest(ent, range);
    }

    private string Name(EntityUid uid) => MetaData(uid).EntityName;

    private GizmoValue Read(Entity<GizmoRuntimeComponent> ent, string part, string field)
    {
        if (!ent.Comp.Parts.TryGetValue(part, out var index) || ent.Comp.Net.Protos[index] is not { } proto || !ent.Comp.Net.Powered[index])
            return GizmoValue.Zero;

        field = field.ToLowerInvariant();
        switch (proto.Role)
        {
            case GizmoPartRole.Gps:
            {
                var map = _transform.GetMapCoordinates(ent);
                var x = Math.Round(map.Position.X);
                var y = Math.Round(map.Position.Y);
                return field switch
                {
                    "x" => new GizmoValue(x),
                    "y" => new GizmoValue(y),
                    _ => new GizmoValue(string.Create(CultureInfo.InvariantCulture, $"{x}, {y}")),
                };
            }
            case GizmoPartRole.HealthScanner:
                return ReadHealth(ent, field);
            case GizmoPartRole.AtmosSensor:
            {
                var mixture = _atmos.GetContainingMixture(ent.Owner);
                if (mixture == null)
                    return GizmoValue.Zero;
                return field switch
                {
                    "temp" or "temperature" => new GizmoValue(Math.Round(mixture.Temperature, 1)),
                    "oxygen" => Share(mixture, Gas.Oxygen),
                    "nitrogen" => Share(mixture, Gas.Nitrogen),
                    "co2" => Share(mixture, Gas.CarbonDioxide),
                    "plasma" => Share(mixture, Gas.Plasma),
                    _ => new GizmoValue(Math.Round(mixture.Pressure, 1)),
                };
            }
            case GizmoPartRole.ReagentScanner:
                return ReadReagents(ent, field);
            case GizmoPartRole.MaterialScanner:
            {
                if (ResolveTarget(ent) is not { } target || !TryComp<PhysicalCompositionComponent>(target, out var composition))
                    return new GizmoValue("");
                var count = TryComp<StackComponent>(target, out var stack) ? stack.Count : 1;
                if (field.Length > 0)
                    return new GizmoValue(composition.MaterialComposition.FirstOrDefault(m => m.Key.ToString().Equals(field, StringComparison.OrdinalIgnoreCase)).Value * count);
                return new GizmoValue(string.Join(",", composition.MaterialComposition.Select(m => $"{m.Key}:{m.Value * count}")));
            }
            case GizmoPartRole.SpeciesScanner:
            {
                if (ResolveTarget(ent) is not { } target)
                    return new GizmoValue("");
                if (field == "name")
                    return new GizmoValue(Name(target));
                return new GizmoValue(TryComp<HumanoidAppearanceComponent>(target, out var humanoid) ? humanoid.Species.Id : "");
            }
            case GizmoPartRole.IdReader:
                return ReadId(ent, field);
            case GizmoPartRole.Direction:
            {
                if (ResolveTarget(ent, ScanRange) is not { } target)
                    return GizmoValue.Zero;
                var delta = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(ent);
                return field == "distance"
                    ? new GizmoValue(Math.Round(delta.Length(), 1))
                    : new GizmoValue(Math.Round(Math.Atan2(delta.Y, delta.X) * 180 / Math.PI));
            }
            case GizmoPartRole.ViewSensor:
            {
                _mobs.Clear();
                _lookup.GetEntitiesInRange(Transform(ent).Coordinates, 7f, _mobs);
                var seen = _mobs.Where(m => m.Owner != ent.Owner && _mobState.IsAlive(m, m.Comp) && _examine.InRangeUnOccluded(ent, m, 7f)).ToList();
                return field switch
                {
                    "names" => new GizmoValue(string.Join(",", seen.Take(12).Select(m => Name(m)))),
                    _ => new GizmoValue(seen.Count),
                };
            }
            case GizmoPartRole.Usb:
            {
                if (UsbTarget(ent) is not { } machine)
                    return GizmoValue.Zero;
                if (field == "name")
                    return new GizmoValue(Name(machine));
                return TryComp<ApcPowerReceiverComponent>(machine, out var receiver) && receiver.Powered ? GizmoValue.One : GizmoValue.Zero;
            }
            case GizmoPartRole.Radio:
                return new GizmoValue(ent.Comp.Frequencies.GetValueOrDefault(part, DefaultFrequency));
            case GizmoPartRole.Keyboard:
                return new GizmoValue(ent.Comp.Typed);
        }

        return new GizmoValue(ReadInput(ent, part));
    }

    private static GizmoValue Share(GasMixture mixture, Gas gas)
    {
        var total = mixture.TotalMoles;
        return total <= 0 ? GizmoValue.Zero : new GizmoValue(Math.Round(mixture.GetMoles(gas) / total * 100, 1));
    }

    private GizmoValue ReadHealth(Entity<GizmoRuntimeComponent> ent, string field)
    {
        if (ResolveTarget(ent) is not { } target)
            return field == "name" ? new GizmoValue("") : GizmoValue.Zero;

        if (field == "name")
            return new GizmoValue(Name(target));

        if (TryComp<MobStateComponent>(target, out var state))
        {
            switch (field)
            {
                case "alive":
                    return state.CurrentState == MobState.Alive ? GizmoValue.One : GizmoValue.Zero;
                case "crit":
                    return state.CurrentState == MobState.Critical ? GizmoValue.One : GizmoValue.Zero;
                case "dead":
                    return state.CurrentState == MobState.Dead ? GizmoValue.One : GizmoValue.Zero;
            }
        }

        if (!TryComp<DamageableComponent>(target, out var damage))
            return GizmoValue.Zero;

        foreach (var (group, value) in damage.DamagePerGroup)
        {
            if (group.Equals(field, StringComparison.OrdinalIgnoreCase))
                return new GizmoValue(value.Double());
        }

        return new GizmoValue(damage.TotalDamage.Double());
    }

    private GizmoValue ReadReagents(Entity<GizmoRuntimeComponent> ent, string field)
    {
        var target = ent.Comp.Target is { } scanned && !TerminatingOrDeleted(scanned) ? scanned : (EntityUid?) null;
        if (target == null && Holder(ent) is { } holder && _hands.GetActiveItem(holder) is { } held && held != ent.Owner)
            target = held;
        if (target == null)
            return field.Length > 0 && field != "list" ? GizmoValue.Zero : new GizmoValue("");

        var totals = new Dictionary<string, double>();
        foreach (var (_, solution) in _solutions.EnumerateSolutions(target.Value))
        {
            foreach (var reagent in solution.Comp.Solution.Contents)
                totals[reagent.Reagent.Prototype] = totals.GetValueOrDefault(reagent.Reagent.Prototype) + reagent.Quantity.Double();
        }

        if (field == "list")
            return new GizmoValue(string.Join(",", totals.Select(t => $"{t.Key}:{Math.Round(t.Value, 1)}")));
        if (field.Length > 0)
            return new GizmoValue(totals.FirstOrDefault(t => t.Key.Equals(field, StringComparison.OrdinalIgnoreCase)).Value);
        return new GizmoValue(Math.Round(totals.Values.Sum(), 1));
    }

    private GizmoValue ReadId(Entity<GizmoRuntimeComponent> ent, string field)
    {
        var target = ent.Comp.Target is { } scanned && !TerminatingOrDeleted(scanned) ? scanned : Holder(ent) ?? ResolveTarget(ent);
        if (target == null || !_idCard.TryFindIdCard(target.Value, out var id))
            return field.StartsWith("access:") ? GizmoValue.Zero : new GizmoValue("");

        if (field.StartsWith("access:"))
        {
            var access = field["access:".Length..];
            return TryComp<AccessComponent>(id, out var tags) && tags.Tags.Any(t => t.ToString().Equals(access, StringComparison.OrdinalIgnoreCase))
                ? GizmoValue.One
                : GizmoValue.Zero;
        }

        var text = field == "job" ? id.Comp.LocalizedJobTitle : id.Comp.FullName;
        if (string.IsNullOrEmpty(text))
            return new GizmoValue("");
        return new GizmoValue(text.Length > GizmoInterpreter.MaxText ? text[..GizmoInterpreter.MaxText] : text);
    }

    #endregion

    #region Actions

    private bool Cooldown(Entity<GizmoRuntimeComponent> ent, string key, float seconds) => Ready(ent, key, seconds);

    private void Send(Entity<GizmoRuntimeComponent> ent, string part, string text)
    {
        if (!Usable(ent, part, out var proto) || _timing.CurTime < ent.Comp.NextSend)
            return;

        ent.Comp.NextSend = _timing.CurTime + TimeSpan.FromSeconds(0.25);
        var xform = Transform(ent);
        var origin = _transform.GetWorldPosition(xform);
        var frequency = ent.Comp.Frequencies.GetValueOrDefault(part, DefaultFrequency);
        var gridWide = proto.Role == GizmoPartRole.Wireless && ServerOnGrid(xform.GridUid);

        var query = EntityQueryEnumerator<GizmoRuntimeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var other, out var otherXform))
        {
            if (uid == ent.Owner || otherXform.MapID != xform.MapID)
                continue;

            if (proto.Role == GizmoPartRole.Wireless)
            {
                var near = (_transform.GetWorldPosition(otherXform) - origin).Length() <= WirelessRange;
                if (!near && !(gridWide && otherXform.GridUid == xform.GridUid))
                    continue;
            }

            foreach (var receiver in PartsOf((uid, other), proto.Role))
            {
                if (proto.Role == GizmoPartRole.Radio && Math.Abs(other.Frequencies.GetValueOrDefault(receiver, DefaultFrequency) - frequency) > 0.01)
                    continue;

                Direct((uid, other), other.Parts[receiver], 1);
                Enqueue(uid, GizmoEventKind.Signal, receiver, "signal", new GizmoValue(text));
            }
        }
    }

    private bool ServerOnGrid(EntityUid? grid)
    {
        if (grid == null)
            return false;

        var query = EntityQueryEnumerator<GizmoRuntimeComponent, GizmoCaseComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var gizmo, out var xform))
        {
            if (gizmo.Kind == GizmoCaseKind.Server && xform.GridUid == grid && xform.Anchored)
                return true;
        }

        return false;
    }

    private void Tune(Entity<GizmoRuntimeComponent> ent, string part, double frequency)
    {
        if (Usable(ent, part, out _))
            ent.Comp.Frequencies[part] = Math.Clamp(Math.Round(frequency, 1), 1000, 1600);
    }

    private void Pulse(Entity<GizmoRuntimeComponent> ent, string part)
    {
        if (!Usable(ent, part, out _) || !Ready(ent, part, 0.3f) || !TryComp<GizmoCaseComponent>(ent, out var gizmo))
            return;
        _deviceLink.InvokePort(ent, gizmo.PulsePort);
    }

    private void Play(Entity<GizmoRuntimeComponent> ent, string part, string sound)
    {
        if (!Usable(ent, part, out var proto) || !Ready(ent, part, 0.5f))
            return;
        if (proto.Role == GizmoPartRole.Recorder)
        {
            if (ent.Comp.Clips.TryGetValue(part, out var clip))
                Say(ent, part, clip);
            return;
        }

        if (proto.Role == GizmoPartRole.SoundBank && SoundBank.TryGetValue(sound.ToLowerInvariant(), out var specifier))
            _audio.PlayPvs(specifier, ent);
    }

    private void Point(Entity<GizmoRuntimeComponent> ent, string part)
    {
        if (!Usable(ent, part, out _) || !Ready(ent, part, 1f) || ResolveTarget(ent, ScanRange) is not { } target)
            return;

        Spawn("PointingArrow", Transform(target).Coordinates);
        _popup.PopupEntity(Loc.GetString("gizmo-laser-dot", ("target", target)), target, PopupType.Small);
    }

    private void Pull(Entity<GizmoRuntimeComponent> ent, string part, bool start)
    {
        if (!Usable(ent, part, out _) || !TryComp<PullerComponent>(ent, out var puller))
            return;

        if (!start)
        {
            if (puller.Pulling is { } pulled && TryComp<PullableComponent>(pulled, out var pullable))
                _pulling.TryStopPull(pulled, pullable, ent);
            return;
        }

        if (ResolveTarget(ent, TouchRange) is { } target)
            _pulling.TryStartPull(ent, target, puller);
    }

    private void Throw(Entity<GizmoRuntimeComponent> ent, string part)
    {
        if (!Usable(ent, part, out var proto) || proto.Role != GizmoPartRole.Puller)
            return;
        if (!TryComp<PullerComponent>(ent, out var puller) || puller.Pulling is not { } pulled || pulled == ent.Owner)
            return;
        if (TryComp<PullableComponent>(pulled, out var pullable))
            _pulling.TryStopPull(pulled, pullable, ent);

        var direction = _transform.GetWorldRotation(ent).ToWorldVec();
        if (direction.LengthSquared() < 0.01f)
            direction = Vector2.UnitX;
        _throwing.TryThrow(pulled, direction.Normalized() * 4f, 6f, ent, recoil: false);
    }

    private void Door(Entity<GizmoRuntimeComponent> ent, string mode)
    {
        if (!TryComp<GizmoCaseComponent>(ent, out var gizmo) || gizmo.Kind != GizmoCaseKind.Airlock ||
            gizmo.LinkedDoor is not { } door || TerminatingOrDeleted(door) || !TryComp<DoorComponent>(door, out var doorComp) ||
            !Ready(ent, "door", 0.5f))
            return;

        switch (mode)
        {
            case "open":
                _doors.TryOpen(door, doorComp);
                break;
            case "close":
                _doors.TryClose(door, doorComp);
                break;
            case "toggle":
                if (doorComp.State == DoorState.Closed)
                    _doors.TryOpen(door, doorComp);
                else
                    _doors.TryClose(door, doorComp);
                break;
            case "bolt":
            case "unbolt":
                if (TryComp<DoorBoltComponent>(door, out var bolts))
                    _doors.SetBoltsDown((door, bolts), mode == "bolt");
                break;
        }

        _adminLog.Add(LogType.Action, LogImpact.Low, $"Gizmo {ToPrettyString(ent):gizmo} used {mode} on {ToPrettyString(door):door}");
    }

    private void Dispense(Entity<GizmoRuntimeComponent> ent)
    {
        if (!TryComp<GizmoCaseComponent>(ent, out var gizmo) || gizmo.Kind != GizmoCaseKind.Dispenser || !Ready(ent, "dispense", 0.5f) ||
            !_container.TryGetContainer(ent, gizmo.StorageContainer, out var storage) || storage.ContainedEntities.Count == 0)
            return;

        var items = storage.ContainedEntities.ToList();
        var item = items[_random.Next(items.Count)];
        _container.Remove(item, storage);
        _transform.SetCoordinates(item, Transform(ent).Coordinates);
    }

    private void Pay(Entity<GizmoRuntimeComponent> ent, double amount)
    {
        var sum = (int) amount;
        if (!TryComp<GizmoCaseComponent>(ent, out var gizmo) || gizmo.Kind != GizmoCaseKind.Bank || sum <= 0 ||
            gizmo.Balance < sum || !Ready(ent, "pay", 0.5f))
            return;

        gizmo.Balance -= sum;
        Dirty(ent, gizmo);
        _stack.SpawnMultipleAtPosition(new EntProtoId("SpaceCash"), sum, Transform(ent).Coordinates);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"Gizmo {ToPrettyString(ent):gizmo} paid out {sum} spesos (operator {ToPrettyString(ent.Comp.Operator):user})");
    }

    private void Fire(Entity<GizmoRuntimeComponent> ent)
    {
        if (!ent.Comp.Unlocked || !TryComp<GizmoCaseComponent>(ent, out var gizmo) || gizmo.Kind != GizmoCaseKind.Gun ||
            !Ready(ent, "fire", 1.5f))
            return;

        var origin = _transform.GetMapCoordinates(ent);
        Vector2 direction;
        if (ResolveTarget(ent, ScanRange) is { } target && target != Holder(ent))
            direction = _transform.GetWorldPosition(target) - origin.Position;
        else if (Holder(ent) is { } holder)
            direction = _transform.GetWorldRotation(holder).ToWorldVec();
        else
            direction = _transform.GetWorldRotation(ent).ToWorldVec();

        if (direction.LengthSquared() < 0.01f)
            return;

        var shooter = Holder(ent) ?? ent.Owner;
        var bullet = Spawn(gizmo.Projectile, origin.Offset(Vector2.Normalize(direction) * 0.6f));
        _gun.ShootProjectile(bullet, Vector2.Normalize(direction), Vector2.Zero, ent, shooter);
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Weapons/Guns/Gunshots/pistol.ogg"), ent);
        LogHarm(ent, "gun");
    }

    private void Target(Entity<GizmoRuntimeComponent> ent, string mode)
    {
        ent.Comp.Target = mode switch
        {
            "nearest" => Nearest(ent, ScanRange),
            "holder" => Holder(ent),
            _ => null,
        };
    }

    private EntityUid? UsbTarget(Entity<GizmoRuntimeComponent> ent)
    {
        var coords = Transform(ent).Coordinates;
        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        foreach (var other in _lookup.GetEntitiesInRange<ApcPowerReceiverComponent>(coords, 1.5f))
        {
            if (other.Owner == ent.Owner || !Transform(other).Anchored)
                continue;
            var distance = (_transform.GetWorldPosition(other) - _transform.GetWorldPosition(ent)).LengthSquared();
            if (distance >= bestDistance)
                continue;
            best = other;
            bestDistance = distance;
        }

        return best;
    }

    private void UsbOut(Entity<GizmoRuntimeComponent> ent, bool on)
    {
        if (!Ready(ent, "usb", 0.5f) || UsbTarget(ent) is not { } machine)
            return;

        if (TryComp<EmitterComponent>(machine, out var emitter))
        {
            if (on)
                _emitter.SwitchOn(machine, emitter);
            else
                _emitter.SwitchOff(machine, emitter);
            _adminLog.Add(LogType.Action, LogImpact.High, $"Gizmo {ToPrettyString(ent):gizmo} switched emitter {ToPrettyString(machine):emitter} {(on ? "on" : "off")} (operator {ToPrettyString(ent.Comp.Operator):user})");
            return;
        }

        if (HasComp<MachineMalfunctionComponent>(machine))
            return;

        _power.SetPowerDisabled(machine, !on);
    }

    #endregion
}
