// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Server.Administration;
using Content.Server.Atmos.EntitySystems;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Singularity.EntitySystems;
using Content.Server.Stack;
using Content.Server.SurveillanceCamera;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Construction.Components;
using Content.Shared.SubFloor;
using Content.Shared.Wall;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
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
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private DeviceLinkSystem _deviceLink = default!;
    [Dependency] private PowerStateSystem _powerState = default!;
    [Dependency] private EmitterSystem _emitter = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;
    [Dependency] private SharedDoorSystem _doors = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SurveillanceCameraSystem _camera = default!;

    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private MetaDataSystem _metadata = default!;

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

    private readonly record struct Queued(EntityUid Gizmo, GizmoEventKind Kind, string Target, string Variable, GizmoValue Value, EntityUid? Subject, GizmoRuntimeComponent Runtime, string Sender, int Sequence, GizmoWeaponScan WeaponScan, bool FromOperator, EntityCoordinates? Position, bool FromGizmo, EntityUid? Actor, EntityUid? Held);

    private readonly List<Queued> _queue = new();
    private readonly List<Queued> _processing = new();
    private readonly Dictionary<(EntityUid, EntityUid), TimeSpan> _gateCooldown = new();

    private void InitializeDevices()
    {
        SubscribeLocalEvent<GizmoRuntimeComponent, EndCollideEvent>(EndContact);
        SubscribeLocalEvent<GizmoRuntimeComponent, Content.Shared.Emp.EmpPulseEvent>(OnEmp);
        SubscribeLocalEvent<GizmoCaseComponent, SignalReceivedEvent>(OnSignal);
        SubscribeLocalEvent<GizmoCaseComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<GizmoCaseComponent, UserUnanchoredEvent>(OnUnscrewed);
        SubscribeLocalEvent<GizmoCaseComponent, AnchorStateChangedEvent>(OnMountChanged);
        SubscribeLocalEvent<GizmoCaseComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<GizmoCaseComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<GizmoCaseComponent, ActivateImplantEvent>(OnImplantActivated);
    }

    private void Enqueue(EntityUid gizmo, GizmoEventKind kind, string target, string variable = "", GizmoValue value = default, EntityUid? subject = null, string sender = "", int sequence = 0, bool fromOperator = false, EntityCoordinates? position = null, bool fromGizmo = false, EntityUid? actor = null, EntityUid? held = null)
    {
        if (!TryComp<GizmoRuntimeComponent>(gizmo, out var r) || r.Vm == null || !r.Vm.Has(kind, target))
            return;
        if (_queue.Count >= (kind == GizmoEventKind.Signal ? 192 : 512) || r.Queued >= 32)
        {
            r.Dropped++;
            var priority = r.Vm.Priority(kind, target);
            if (priority == 0)
                return;
            var index = _queue.FindLastIndex(q => q.Runtime == r && r.Vm.Priority(q.Kind, q.Target) < priority);
            if (index < 0)
                return;
            _queue.RemoveAt(index);
            r.Queued--;
        }
        if (value.Text is { Length: > GizmoInterpreter.MaxText } text)
            value = new GizmoValue(GizmoInterpreter.Clip(text));
        sender = GizmoInterpreter.Clip(sender);
        r.Queued++;
        _queue.Add(new Queued(gizmo, kind, target, variable, value, subject, r, sender, sequence, r.WeaponScan, fromOperator, position, fromGizmo || r.ReplyingToGizmo, actor, held));
    }

    private void ProcessQueue()
    {
        if (_queue.Count == 0)
            return;

        try
        {
            ProcessBatch();
        }
        finally
        {
            _processing.Clear();
        }
    }

    private void ProcessBatch()
    {
        if (_queue.Count > 1 && _queue.Any(q => q.Runtime.Vm?.Priority(q.Kind, q.Target) > 0))
            _processing.AddRange(_queue.OrderByDescending(q => q.Runtime.Vm?.Priority(q.Kind, q.Target) ?? 0));
        else
            _processing.AddRange(_queue);
        _queue.Clear();
        foreach (var item in _processing)
        {
            if (!TryComp<GizmoRuntimeComponent>(item.Gizmo, out var runtime))
                continue;
            if (runtime != item.Runtime)
                continue;
            runtime.Queued--;
            if (runtime.Suspended || runtime.OutOfPower || runtime.DebugPaused && !runtime.DebugStep)
                continue;
            if (item.Subject is { } subject && TerminatingOrDeleted(subject))
                continue;
            if (!Wake(runtime, item.Kind, item.Target))
                continue;
            if (item.Kind == GizmoEventKind.Touch)
            {
                runtime.TouchObject = item.Held;
                runtime.TouchItem = item.Held is { } held && !TerminatingOrDeleted(held) ? Name(held) : "";
                runtime.TouchUser = item.Value.ToString();
                runtime.Samples.Clear();
            }
            if (item.Kind == GizmoEventKind.Point)
            {
                runtime.Pointed = item.Subject;
                runtime.PointLocation = item.Position;
                runtime.Samples.Clear();
            }
            else if (item.Subject != null)
            {
                runtime.Target = item.Subject;
                runtime.Samples.Clear();
            }
            if (item.Kind == GizmoEventKind.Hear)
            {
                runtime.Settings[item.Target + ".source"] = new GizmoValue(item.Sender);
                runtime.Settings[item.Target + ".operator"] = Flag(item.FromOperator);
            }
            if (item.Kind == GizmoEventKind.Event)
                runtime.Sender = item.Sender;
            if (item.Kind == GizmoEventKind.Signal)
            {
                if (runtime.Roles.TryGetValue(GizmoPartRole.StationRadio, out var radios) && radios.Contains(item.Target))
                {
                    runtime.Settings[item.Target + ".sender"] = new GizmoValue(item.Sender);
                    runtime.Settings[item.Target + ".message"] = item.Value;
                }
                runtime.ReceivedPosition = item.Position;
                runtime.Sender = item.Sender;
                runtime.ReceivedSequence = item.Sequence;
                runtime.Message = item.Value.ToString();
            }
            if (item.Variable.Length > 0 && runtime.Vm != null)
                runtime.Vm.Variables[item.Variable] = item.Value;
            var latest = runtime.WeaponScan;
            if (item.Kind == GizmoEventKind.Scan)
                runtime.WeaponScan = item.WeaponScan;
            runtime.EventUser = item.Actor;
            runtime.EventItem = item.Held;
            runtime.ReplyingToGizmo = item.FromGizmo;
            try
            {
                Fire((item.Gizmo, runtime), item.Kind, item.Target);
            }
            finally
            {
                runtime.ReplyingToGizmo = false;
                runtime.WeaponScan = latest;
                runtime.EventUser = null;
                runtime.EventItem = null;
            }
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
        StartStationRadio(ent);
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
        foreach (var port in PartsOf(ent, GizmoPartRole.Mmi))
            Enqueue(ent, GizmoEventKind.Pilot, port, "value", GizmoValue.One);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(mind.OwnedEntity):player} took control of gizmo robot {ToPrettyString(ent):robot} through a pilot interface");
    }

    private bool PilotedByMind(EntityUid uid)
    {
        return _mind.TryGetMind(uid, out _, out _);
    }

    #endregion

    #region Events from the world

    private void OnSignal(Entity<GizmoCaseComponent> ent, ref SignalReceivedEvent args)
    {
        if (!Operational(ent, ent.Comp) || args.Port is not ("GizmoTrigger" or "GizmoInB" or "GizmoInC" or "GizmoInD") || !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        var channel = args.Port switch { "GizmoInB" => "2", "GizmoInC" => "3", "GizmoInD" => "4", _ => "1" };
        foreach (var part in PartsOf((ent, runtime), GizmoPartRole.StationLink).Concat(PartsOf((ent, runtime), GizmoPartRole.Peripheral)))
        {
            Direct((ent, runtime), runtime.Parts[part], 1);
            Enqueue(ent, GizmoEventKind.Signal, part, "signal", new GizmoValue(channel), sender: args.Trigger?.ToString() ?? "");
        }
    }

    private void MountOnWall(Entity<GizmoCaseComponent> ent, EntityUid user, EntityUid wall)
    {
        var xform = Transform(wall);
        if (!xform.Anchored || xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var mapGrid) ||
            !_hands.IsHolding(user, ent.Owner))
            return;

        foreach (var other in _map.GetAnchoredEntities(grid, mapGrid, xform.Coordinates))
        {
            if (!HasComp<WallMountComponent>(other))
                continue;
            _popup.PopupEntity(Loc.GetString("gizmo-mount-occupied"), wall, user);
            return;
        }

        if (!_hands.TryDrop(user, ent.Owner))
            return;
        if (!_transform.AnchorEntity(ent.Owner, xform.Coordinates))
        {
            _hands.TryPickupAnyHand(user, ent.Owner);
            return;
        }

        var mount = EnsureComp<WallMountComponent>(ent);
        mount.Direction = (_transform.GetWorldPosition(user) - _transform.GetWorldPosition(wall)).ToWorldAngle()
                          - _transform.GetWorldRotation(ent.Owner);
        Dirty(ent.Owner, mount);
    }

    private void OnMountChanged(Entity<GizmoCaseComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored && ent.Comp.Kind == GizmoCaseKind.Mounted && HasComp<WallMountComponent>(ent))
            RemCompDeferred<WallMountComponent>(ent);
    }

    private void OnUnscrewed(Entity<GizmoCaseComponent> ent, ref UserUnanchoredEvent args)
    {
        if (ent.Comp.Kind != GizmoCaseKind.Mounted || HasComp<SubFloorHideComponent>(ent))
            return;

        _transform.SetCoordinates(ent.Owner, _transform.GetMoverCoordinates(args.User));
        _hands.TryPickupAnyHand(args.User, ent.Owner);
    }

    private void RenameCase(Entity<GizmoCaseComponent> ent, EntityUid user)
    {
        if (!_caseAccess.IsOpenFor(ent.Comp, user) || !_hands.IsHolding(user, ent.Owner) ||
            !TryComp<ActorComponent>(user, out var actor))
            return;

        var session = actor.PlayerSession;
        _dialog.OpenDialog<string>(session, Loc.GetString("gizmo-case-rename"), Loc.GetString("gizmo-case-rename-prompt"), text =>
        {
            if (session.AttachedEntity != user || !Exists(ent.Owner) || !_hands.IsHolding(user, ent.Owner) ||
                !_caseAccess.IsOpenFor(ent.Comp, user))
                return;

            var name = text.Trim();
            if (name.Length > 40 || name.Any(c => char.IsControl(c) || c is '[' or ']' || char.GetUnicodeCategory(c) == UnicodeCategory.Format))
            {
                _popup.PopupEntity(Loc.GetString("gizmo-case-invalid-name"), user, user);
                return;
            }

            SetCaseName(ent, name);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} renamed {ToPrettyString(ent):gizmo} to {name}");
        });
    }

    private void SetCaseName(Entity<GizmoCaseComponent> ent, string name)
    {
        ent.Comp.CustomName = name;
        _metadata.SetEntityName(ent.Owner, name.Length == 0 ? Prototype(ent.Owner)?.Name ?? "" : name);
    }

    private void OnAfterInteract(Entity<GizmoCaseComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (TryComp<GizmoRuntimeComponent>(ent, out var attachment) && attachment.Hardware.Contains("Clip") &&
            AttachTo((ent.Owner, attachment), args.User, target))
        {
            args.Handled = true;
            return;
        }

        if (ent.Comp.Kind == GizmoCaseKind.Mounted && !HasComp<SubFloorHideComponent>(ent) && HasComp<WallComponent>(target))
        {
            args.Handled = true;
            MountOnWall(ent, args.User, target);
            return;
        }

        if (!TryComp<GizmoRuntimeComponent>(ent, out var binding))
            return;

        if (PairFeed((ent.Owner, binding), args.User, target))
            args.Handled = true;

        if ((ent.Comp.Kind == GizmoCaseKind.Airlock || binding.Roles.ContainsKey(GizmoPartRole.DoorControl)) &&
            HasComp<DoorComponent>(target))
        {
            ent.Comp.LinkedDoor = target;
            binding.DoorGrant = InReach(ent, target) ? Authorize(args.User, target) : null;
            var text = binding.DoorGrant == null ? Loc.GetString("gizmo-control-read-only") :
                Loc.GetString("gizmo-airlock-linked", ("door", target));
            _popup.PopupEntity(text, ent, args.User);
            args.Handled = true;
            return;
        }

        if (args.Handled)
            return;

        if (ent.Comp.Kind != GizmoCaseKind.Manipulator && binding.Roles.Keys.Any(k =>
            k is GizmoPartRole.Machine or GizmoPartRole.Usb or GizmoPartRole.Relay or GizmoPartRole.Diagnostics
                or GizmoPartRole.Latch or GizmoPartRole.Conveyor or GizmoPartRole.Energy or GizmoPartRole.Arm))
        {
            ent.Comp.Machine = target;
            binding.Target = target;
            binding.Samples.Clear();
            binding.PowerGrant = null;
            var message = Name(target);
            if (ent.Comp.Kind != GizmoCaseKind.Embedded && HasComp<ApcPowerReceiverComponent>(target) &&
                HasPowerOutput(binding))
            {
                binding.PowerGrant = InReach(ent, target) && CanSwitch(target) ? Authorize(args.User, target) : null;
                if (binding.PowerGrant == null)
                    message = Loc.GetString("gizmo-control-read-only");
            }
            _popup.PopupEntity(message, ent, args.User);
            args.Handled = true;
        }

        if (ent.Comp.Kind != GizmoCaseKind.Scanner && !binding.Roles.ContainsKey(GizmoPartRole.ItemScanner))
            return;

        args.Handled = true;
        Scan((ent, binding), target);
        _popup.PopupEntity(Loc.GetString("gizmo-scanner-scanned", ("target", target)), ent, args.User);
    }

    private void Scan(Entity<GizmoRuntimeComponent> ent, EntityUid target)
    {
        ent.Comp.Target = target;
        ent.Comp.Samples.Clear();
        Enqueue(ent, GizmoEventKind.Scan, "", "scanned", new GizmoValue(Name(target)), target);
    }

    private void OnCollide(Entity<GizmoCaseComponent> ent, ref StartCollideEvent args)
    {
        Collision(ent, args.OtherEntity);
        if (TryComp<GizmoRuntimeComponent>(ent, out var sensor) && sensor.Hardware.Contains("Bumper") &&
            Ready((ent.Owner, sensor), "bumper", 0.4f))
        {
            sensor.Bumped = args.OtherEntity;
            var normal = args.WorldNormal;
            sensor.ImpactSide = normal.LengthSquared() < 0.01f ? "" :
                (normal.ToWorldAngle() - _transform.GetWorldRotation(ent)).GetCardinalDir().ToString();
            sensor.ImpactSpeed = Math.Abs(Vector2.Dot(args.OurBody.LinearVelocity - args.OtherBody.LinearVelocity, normal)) *
                Math.Min(1000f, args.OurBody.Mass);
            Enqueue(ent, GizmoEventKind.Event, "bump", subject: args.OtherEntity);
        }
        if (ent.Comp.Kind == GizmoCaseKind.Gate && TryComp<GizmoRuntimeComponent>(ent, out var judge) &&
            judge.Hardware.Contains("RaceClock") && judge.RaceMode is "gate" or "post" or "finish" &&
            Operational(ent.Owner, ent.Comp) && !judge.Tripped && !judge.Suspended &&
            TryComp<GizmoCaseComponent>(args.OtherEntity, out var runner) && runner.Kind == GizmoCaseKind.Robot)
        {
            var target = judge.Target;
            judge.Target = args.OtherEntity;
            Race((ent.Owner, judge), judge.RaceMode == "gate" ? "start" : judge.RaceMode == "post" ? "check" : "end",
                new GizmoValue(judge.RaceNumber));
            judge.Target = target;
        }
        if (ent.Comp.Kind != GizmoCaseKind.Gate || !HasComp<MobStateComponent>(args.OtherEntity) ||
            !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        var now = _timing.CurTime;
        if (_gateCooldown.TryGetValue((ent.Owner, args.OtherEntity), out var next) && now < next)
            return;

        _gateCooldown[(ent.Owner, args.OtherEntity)] = now + TimeSpan.FromSeconds(2);
        if (_gateCooldown.Count > 128)
            _gateCooldown.Clear();
        DetectWeapons((ent, runtime), args.OtherEntity);
        Scan((ent, runtime), args.OtherEntity);
    }

    private void OnInteractUsing(Entity<GizmoCaseComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<GizmoRuntimeComponent>(ent, out var host) &&
            PairRemote((ent.Owner, host), args.Used, args.User))
        {
            args.Handled = true;
            return;
        }

        if (_tools.HasQuality(args.Used, PulseTool) && TryComp<GizmoRuntimeComponent>(ent, out var programmable) &&
            programmable.Vm is { Config.Count: > 0 } && Configure((ent.Owner, programmable), args.User, args.Used))
        {
            args.Handled = true;
            return;
        }

        if (ent.Comp.Kind == GizmoCaseKind.Robot && ent.Comp.Deploys == null &&
            HasComp<Content.Shared.Clothing.Components.ClothingComponent>(args.Used) &&
            _hands.IsHolding(args.User, args.Used) && InReach(args.User, ent) &&
            _inventory.TryEquip(args.User, ent, args.Used, "head", silent: true))
        {
            args.Handled = true;
            return;
        }
        if (HasComp<GizmoScopeComponent>(args.Used))
        {
            args.Handled = true;
            ConnectScope(ent, args.Used, args.User);
            return;
        }

        if (HasComp<Content.Shared.Radio.Components.EncryptionKeyHolderComponent>(ent) &&
            HasComp<Content.Shared.Radio.Components.EncryptionKeyComponent>(args.Used))
            return;

        if (ent.Comp.Kind == GizmoCaseKind.Robot && ent.Comp.Deploys == null &&
            _tools.HasQuality(args.Used, PulseTool))
        {
            args.Handled = true;
            DiagnoseRobot(ent, args.User);
            return;
        }

        if (_idCard.TryGetIdCard(args.Used, out var card))
        {
            args.Handled = true;
            if (!_caseAccess.HasResearchAccess(card.Owner))
            {
                _popup.PopupEntity(Loc.GetString("gizmo-case-service-denied"), ent, args.User);
                return;
            }

            var close = _caseAccess.IsOpenFor(ent.Comp, args.User);
            ent.Comp.ServiceUser = close ? null : args.User;
            ent.Comp.ServiceCard = close ? null : card.Owner;
            Dirty(ent);
            _popup.PopupEntity(Loc.GetString(close ? "gizmo-case-service-locked" : "gizmo-case-service-unlocked"), ent, args.User);
            return;
        }

        if (!TryFillInjector(ent, ref args) && !MountItem(ent, ref args))
            HandleContact(ent, ref args);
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
        _dialog.OpenDialog<string>(actor.PlayerSession, Loc.GetString("gizmo-keyboard-title"), ent.Comp.Prompt.Length > 0 ? ent.Comp.Prompt : Loc.GetString("gizmo-keyboard-prompt"), text =>
        {
            if (!TryComp<GizmoRuntimeComponent>(gizmo, out var live))
                return;
            if (live != ent.Comp || !_examine.InRangeUnOccluded(user, gizmo, 2f))
                return;
            var clipped = text.Length > 120 ? text[..120] : text;
            var numeric = Setting(ent, keyboard, "mode").ToString() == "number";
            var number = 0d;
            if (numeric && (!double.TryParse(clipped, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || !double.IsFinite(number)))
            {
                live.KeyboardStatus = "invalid";
                live.Samples.Clear();
                Enqueue(gizmo, GizmoEventKind.Failed, keyboard, "result", new GizmoValue("invalid"));
                return;
            }
            live.Typed = clipped;
            live.KeyboardStatus = "ok";
            live.Samples.Clear();
            Enqueue(gizmo, GizmoEventKind.Type, keyboard, "typed", numeric ? new GizmoValue(number) : new GizmoValue(clipped));
        }, () =>
        {
            if (!TryComp<GizmoRuntimeComponent>(gizmo, out var live) || live != ent.Comp)
                return;
            live.KeyboardStatus = "cancel";
            live.Samples.Clear();
            Enqueue(gizmo, GizmoEventKind.Failed, keyboard, "result", new GizmoValue("cancel"));
        });
        return true;
    }

    #endregion

    #region Sensors

    private EntityUid? ResolveTarget(Entity<GizmoRuntimeComponent> ent, float range = 3f)
    {
        if (ent.Comp.Target != null)
            return ValidTarget(ent, range <= TouchRange ? TouchRange : ScanRange);
        if (_timing.CurTime >= ent.Comp.NextNearest && AccessWorld(ent.Comp))
        {
            ent.Comp.NextNearest = _timing.CurTime + TimeSpan.FromSeconds(0.25);
            ent.Comp.NearestMob = Nearest(ent, ScanRange);
        }
        if (ent.Comp.NearestMob is not { } mob || TerminatingOrDeleted(mob))
            return null;
        return Vector2.DistanceSquared(_transform.GetWorldPosition(mob), _transform.GetWorldPosition(ent)) <= range * range
            ? mob : null;
    }

    private const int MaxDeviceName = 200;
    private const int MaxViewTargets = 12;

    private string Name(EntityUid uid)
    {
        if (!TryComp(uid, out MetaDataComponent? meta))
            return "";
        return NamePrefix(meta.EntityName, MaxDeviceName);
    }

    private static string NamePrefix(string text, int limit)
    {
        if (text.Length <= limit)
            return text;
        return text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }

    private string ViewNames(List<EntityUid> seen)
    {
        var count = Math.Min(seen.Count, MaxViewTargets);
        if (count == 0)
            return "";

        var names = new string[count];
        Span<int> lengths = stackalloc int[count];
        var budget = GizmoInterpreter.MaxText - (count - 1);
        var total = 0;
        for (var i = 0; i < count; i++)
        {
            names[i] = Name(seen[i]);
            lengths[i] = names[i].Length;
            total += lengths[i];
        }

        if (total > budget)
        {
            lengths.Sort();
            var limit = budget / count;
            for (var i = 0; i < count - 1 && lengths[i] <= limit; i++)
            {
                budget -= lengths[i];
                limit = budget / (count - i - 1);
            }

            for (var i = 0; i < count; i++)
            {
                if (names[i].Length > limit)
                    names[i] = NamePrefix(names[i], limit - 1) + "…";
            }
        }

        return string.Join(',', names);
    }

    private GizmoValue Read(Entity<GizmoRuntimeComponent> ent, string part, string field)
    {
        if (!ent.Comp.Parts.TryGetValue(part, out var index) || ent.Comp.Net.Protos[index] is not { } proto || !ent.Comp.Net.Powered[index])
            return GizmoValue.Zero;

        field = field.ToLowerInvariant();
        var r = ent.Comp;
        if (proto.Role == GizmoPartRole.Injector)
            return ReadInjector(ent, part, field);
        if (proto.Role is >= GizmoPartRole.PowerFeed and <= GizmoPartRole.ShiftClock)
            return ReadFeed(ent, proto.Role, index, field);
        if (proto.Role == GizmoPartRole.Automation)
            return HardwareRead(ent, proto.ID, field);
        if (proto.Role == GizmoPartRole.MetalDetector)
            return r.WeaponScan.Read(field);
        if (proto.Role is >= GizmoPartRole.WeaponMount and <= GizmoPartRole.FanCharge)
            return CombatRead(ent, proto.Role, field);
        if (field == "armed" && proto.Role == GizmoPartRole.Charge)
            return Flag(r.Armed);
        if (field is "delivered" or "skipped" && proto.Role is GizmoPartRole.Wireless or GizmoPartRole.Radio)
            return new GizmoValue(field == "delivered" ? ent.Comp.Delivered : ent.Comp.Skipped);
        if (field == "result")
            return Setting(ent, part, "result");
        if (field == "passenger" && proto.Role == GizmoPartRole.Microphone)
            return Flag(ent.Comp.EventUser is { } speaker && !Restricted(ent, "people") &&
                TryComp<Content.Shared.Buckle.Components.StrapComponent>(ent, out var chair) && Enumerable.Contains(chair.BuckledEntities, speaker));
        if (field is "source" or "operator" && proto.Role == GizmoPartRole.Microphone)
            return Setting(ent, part, field);
        if (proto.Role == GizmoPartRole.Gps && field.Contains(':'))
            return ReadBeacon(ent, field);
        if (proto.Role == GizmoPartRole.Gps && field is "count" or "beacon")
            return new GizmoValue(field == "count" ? r.Beacons.Count : r.BeaconIndex);
        if (proto.Role == GizmoPartRole.Charger)
            return ReadCharge(ent, field);
        if (proto.Role == GizmoPartRole.IdReader && field.StartsWith("access:", StringComparison.Ordinal))
            return AccessWorld(r) ? ReadId(ent, field) : GizmoValue.Zero;
        if (proto.Role == GizmoPartRole.SpeechSynthesizer)
            return ReadSpeech(ent, part, field);
        if (proto.Role == GizmoPartRole.Pointer)
            return ReadPoint(ent, field);
        if (proto.Role == GizmoPartRole.Light && field is "color" or "direction" or "brightness" or "blink" or "fade")
            return Setting(ent, part, field);
        if (proto.Role == GizmoPartRole.Intake && field == "type")
            return new GizmoValue(Cargo(ent) is { } stored ? Prototype(stored)?.ID ?? "" : "");
        if (proto.Role == GizmoPartRole.StackControl)
        {
            if (field == "count")
                return Cargo(ent) is { } item && TryComp<Content.Shared.Stacks.StackComponent>(item, out var stack)
                    ? new GizmoValue(stack.Count) : GizmoValue.Zero;
            return Setting(ent, part, field == "result" ? "result" : "issued");
        }
        if (proto.Role == GizmoPartRole.StationRadio)
            return ReadStationRadio(ent, part, field);
        if (field == "ready" && proto.Harmful)
            return new GizmoValue(r.Unlocked && !r.Discharged && r.Cooldowns.GetValueOrDefault(part) <= _timing.CurTime ? 1 : 0);
        if (field == "cooldown")
            return new GizmoValue(Math.Max(0, (r.Cooldowns.GetValueOrDefault(part) - _timing.CurTime).TotalSeconds));
        if (proto.Role >= GizmoPartRole.Magnet && proto.Role is not (GizmoPartRole.Barcode or GizmoPartRole.Machine) || proto.Role is GizmoPartRole.Motor or GizmoPartRole.Puller
            or GizmoPartRole.Mmi or GizmoPartRole.RemoteCamera or GizmoPartRole.Recorder or GizmoPartRole.Display
            or GizmoPartRole.Wireless or GizmoPartRole.StationLink or GizmoPartRole.Sensor || proto.Role == GizmoPartRole.Radio && field != "")
            return ModuleRead(ent, part, proto.Role, field);
        if (_timing.CurTime >= r.NextSample)
        {
            r.Samples.Clear();
            r.NextSample = _timing.CurTime + TimeSpan.FromSeconds(0.25);
        }
        if (r.Samples.TryGetValue((part, field), out var cached))
            return cached;
        if (!AccessWorld(r))
            return GizmoValue.Zero;
        return r.Samples[(part, field)] = Sample(ent, part, proto.Role, field);
    }

    private GizmoValue Sample(Entity<GizmoRuntimeComponent> ent, string part, GizmoPartRole role, string field)
    {
        switch (role)
        {
            case GizmoPartRole.Gps:
            {
                var map = _transform.GetMapCoordinates(ent);
                if (field == "room")
                {
                    var beacons = _lookup.GetEntitiesInRange<Content.Shared.Pinpointer.NavMapBeaconComponent>(Transform(ent).Coordinates, 12f);
                    foreach (var marker in beacons.Where(b => b.Comp.Enabled && Transform(b).GridUid == Transform(ent).GridUid)
                                 .OrderBy(b => Vector2.DistanceSquared(_transform.GetWorldPosition(b), map.Position)))
                        return new GizmoValue(marker.Comp.Text ?? Name(marker));
                    return new GizmoValue("");
                }
                if (field is "distance" or "angle" && ent.Comp.Beacon is { } beacon && beacon.IsValid(EntityManager))
                {
                    var offset = _transform.ToMapCoordinates(beacon).Position - map.Position;
                    return new GizmoValue(Math.Round(field == "distance" ? offset.Length() : Math.Atan2(offset.Y, offset.X) * 180 / Math.PI, 1));
                }
                if (field is "gridx" or "gridy")
                {
                    var pos = _transform.GetMoverCoordinates(ent).Position;
                    return new GizmoValue(Math.Round(field == "gridx" ? pos.X : pos.Y, 1));
                }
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
                    "present" => GizmoValue.One,
                    "temp" or "temperature" => new GizmoValue(Math.Round(mixture.Temperature, 1)),
                    "oxygen" => Share(mixture, Gas.Oxygen),
                    "nitrogen" => Share(mixture, Gas.Nitrogen),
                    "co2" => Share(mixture, Gas.CarbonDioxide),
                    "plasma" => Share(mixture, Gas.Plasma),
                    "delta" => new GizmoValue(Math.Round(ent.Comp.PressureDelta, 2)),
                    _ when Enum.TryParse<Gas>(field, true, out var gas) && Enum.IsDefined(gas) => Share(mixture, gas),
                    "" or "pressure" => new GizmoValue(Math.Round(mixture.Pressure, 1)),
                    _ => new GizmoValue(""),
                };
            }
            case GizmoPartRole.ReagentScanner:
                return ReadReagents(ent, field);
            case GizmoPartRole.MaterialScanner:
            {
                if ((Held(ent) ?? Cargo(ent) ?? ResolveTarget(ent)) is not { } target || !TryComp<PhysicalCompositionComponent>(target, out var composition))
                    return field == "present" ? GizmoValue.Zero : new GizmoValue("");
                if (field == "present")
                    return GizmoValue.One;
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
                if (field == "present")
                    return GizmoValue.One;
                if (field == "distance")
                    return new GizmoValue(Math.Round(delta.Length(), 1));
                var angle = Math.Atan2(delta.Y, delta.X) * 180 / Math.PI;
                if (field == "relative")
                    angle = Math.IEEERemainder(angle + 90 - _transform.GetWorldRotation(ent).Theta * 180 / Math.PI, 360);
                return new GizmoValue(Math.Round(angle));
            }
            case GizmoPartRole.ViewSensor:
            {
                if (field == "objects" || field.StartsWith("object:", StringComparison.Ordinal))
                {
                    var objects = Objects(ent);
                    if (field == "objects")
                        return new GizmoValue(objects.Count);
                    var keys = field.Split(':', 3);
                    if (keys.Length != 3 || !int.TryParse(keys[2], out var n) || n < 1 || n > objects.Count ||
                        TerminatingOrDeleted(objects[n - 1]))
                        return GizmoValue.Zero;
                    var obj = objects[n - 1];
                    var delta = _transform.GetWorldPosition(obj) - _transform.GetWorldPosition(ent);
                    return keys[1] switch
                    {
                        "name" => new GizmoValue(Name(obj)),
                        "kind" => new GizmoValue(ObjectKind(obj)),
                        "id" => new GizmoValue(MetaData(obj).EntityPrototype?.ID ?? ""),
                        "distance" => new GizmoValue(Math.Round(delta.Length(), 1)),
                        "dx" => new GizmoValue(Math.Round(delta.X, 1)),
                        "dy" => new GizmoValue(Math.Round(delta.Y, 1)),
                        _ => GizmoValue.Zero,
                    };
                }
                var seen = View(ent);
                seen.RemoveAll(uid => TerminatingOrDeleted(uid));
                var split = field.IndexOf(':');
                if (split > 0 && int.TryParse(field.AsSpan(split + 1), out var slot) && slot is >= 1 and <= MaxViewTargets && slot <= seen.Count)
                {
                    var mob = seen[slot - 1];
                    return field[..split] switch
                    {
                        "name" => new GizmoValue(Name(mob)),
                        "distance" => new GizmoValue(Math.Round(Vector2.Distance(_transform.GetWorldPosition(ent), _transform.GetWorldPosition(mob)), 1)),
                        "crit" => Flag(_mobState.IsCritical(mob)),
                        _ => GizmoValue.Zero,
                    };
                }
                return field switch
                {
                    "selected" => new GizmoValue(ent.Comp.Target is { } chosen ? seen.IndexOf(chosen) + 1 : 0),
                    "names" => new GizmoValue(ViewNames(seen)),
                    _ => new GizmoValue(seen.Count),
                };
            }
            case GizmoPartRole.Usb:
            {
                if (ItemHost(ent) is { } host)
                    return HostReading(host, field);
                if (UsbReadTarget(ent) is not { } machine)
                    return GizmoValue.Zero;
                if (field == "name")
                    return new GizmoValue(Name(machine));
                if (field == "broken")
                    return Flag(HasComp<MachineMalfunctionComponent>(machine));
                return TryComp<ApcPowerReceiverComponent>(machine, out var receiver) && receiver.Powered ? GizmoValue.One : GizmoValue.Zero;
            }
            case GizmoPartRole.Radio:
                return new GizmoValue(ent.Comp.Frequencies.GetValueOrDefault(part, DefaultFrequency));
            case GizmoPartRole.Keyboard:
                return new GizmoValue(field == "status" ? ent.Comp.KeyboardStatus : ent.Comp.Typed);
        }

        return ModuleRead(ent, part, role, field);
    }

    private static GizmoValue Share(GasMixture mixture, Gas gas)
    {
        var total = mixture.TotalMoles;
        return total <= 0 ? GizmoValue.Zero : new GizmoValue(Math.Round(mixture.GetMoles(gas) / total * 100, 1));
    }

    [Dependency] private Content.Shared.Body.Systems.SharedBodySystem _bodyScanner = default!;

    private GizmoValue ReadHealth(Entity<GizmoRuntimeComponent> ent, string field)
    {
        if (ResolveTarget(ent) is not { } target)
            return field == "name" ? new GizmoValue("") : GizmoValue.Zero;

        if (field == "name")
            return new GizmoValue(Name(target));

        if (field == "present")
            return Flag(HasComp<MobStateComponent>(target));
        if (field == "temp")
            return new GizmoValue(TryComp<Content.Shared.Temperature.Components.TemperatureComponent>(target, out var temp)
                ? Math.Round(temp.CurrentTemperature, 1) : 0);
        if (field is "blood" or "bleeding")
        {
            if (!TryComp<Content.Shared.Body.Components.BloodstreamComponent>(target, out var blood))
                return GizmoValue.Zero;
            if (field == "bleeding")
                return new GizmoValue(Math.Round(blood.BleedAmount, 2));
            return blood.BloodSolution is { } solution ? new GizmoValue(solution.Comp.Solution.Volume.Double()) : GizmoValue.Zero;
        }
        if (field is "organs" or "damagedorgans")
        {
            var organs = _bodyScanner.GetBodyOrgans(target).Where(o => field == "organs" ||
                TryComp<DamageableComponent>(o.Id, out var organ) && organ.TotalDamage > 0);
            return new GizmoValue(string.Join(",", organs.Select(o => Name(o.Id))));
        }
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
        var target = _itemSlots.GetItemOrNull(ent, "gizmo_in") ?? Held(ent) ?? Cargo(ent) ?? ValidTarget(ent);
        if (target == null && Holder(ent) is { } holder && _hands.GetActiveItem(holder) is { } held && held != ent.Owner)
            target = held;
        if (target == null)
            return field.Length > 0 && field != "list" ? GizmoValue.Zero : new GizmoValue("");

        var totals = new Dictionary<string, double>();
        var index = 0;
        var capacity = 0d;
        foreach (var (_, solution) in _solutions.EnumerateSolutions(target.Value))
        {
            index++;
            var liquid = solution.Comp.Solution;
            capacity += liquid.MaxVolume.Double();
            if (field == "temp" || field == "temp:" + index)
                return new GizmoValue(Math.Round(liquid.Temperature, 1));
            if (field == "volume:" + index)
                return new GizmoValue(liquid.Volume.Double());
            foreach (var reagent in solution.Comp.Solution.Contents)
                totals[reagent.Reagent.Prototype] = totals.GetValueOrDefault(reagent.Reagent.Prototype) + reagent.Quantity.Double();
        }

        if (field == "capacity")
            return new GizmoValue(capacity);
        if (field == "count")
            return new GizmoValue(index);
        if (field == "list")
            return new GizmoValue(string.Join(",", totals.Select(t => $"{t.Key}:{Math.Round(t.Value, 1)}")));
        if (field.Length > 0)
            return new GizmoValue(totals.FirstOrDefault(t => t.Key.Equals(field, StringComparison.OrdinalIgnoreCase)).Value);
        return new GizmoValue(Math.Round(totals.Values.Sum(), 1));
    }

    private GizmoValue ReadId(Entity<GizmoRuntimeComponent> ent, string field)
    {
        var target = ent.Comp.Target != null ? ValidTarget(ent) : Holder(ent) ?? ResolveTarget(ent);
        if (target == null || !_idCard.TryFindIdCard(target.Value, out var id))
            return field.StartsWith("access:") || field == "present" ? GizmoValue.Zero : new GizmoValue("");
        if (field == "present")
            return GizmoValue.One;
        if (field == "source")
            return new GizmoValue(ent.Comp.Target != null ? "scan" : target == Holder(ent) ? "holder" : "near");

        if (field.StartsWith("access:"))
        {
            var access = field["access:".Length..];
            return TryComp<AccessComponent>(id, out var tags) && tags.Enabled && tags.Tags.Any(t => t.ToString().Equals(access, StringComparison.OrdinalIgnoreCase))
                ? GizmoValue.One
                : GizmoValue.Zero;
        }

        var text = field == "job" ? id.Comp.LocalizedJobTitle : id.Comp.FullName;
        if (string.IsNullOrEmpty(text))
            return new GizmoValue("");
        return new GizmoValue(GizmoInterpreter.Clip(text));
    }

    #endregion

    #region Actions

    private bool Cooldown(Entity<GizmoRuntimeComponent> ent, string key, float seconds) => Ready(ent, key, seconds);

    private readonly Queue<(EntityUid Id, GizmoRuntimeComponent Source, string Part, string Message, TimeSpan Deadline)> _broadcast = new();
    private readonly HashSet<EntityUid> _pendingRadio = new();

    private void DrainBroadcasts()
    {
        var count = Math.Min(32, _broadcast.Count);
        while (count-- > 0 && _queue.Count < 144 && (_signalsRemaining > 0 || _timing.CurTime >= _nextWorldWindow) &&
            _broadcast.TryDequeue(out var pending))
        {
            _pendingRadio.Remove(pending.Id);
            var r = pending.Source;
            if (!TryComp<GizmoRuntimeComponent>(pending.Id, out var current) || current != r ||
                _timing.CurTime > pending.Deadline || r.Tripped || r.Suspended || r.OutOfPower ||
                r.Recipient != "" || Restricted(pending.Id, "radio"))
            {
                r.Dropped++;
                continue;
            }
            Send((pending.Id, r), pending.Part, pending.Message, true);
        }
    }

    private void Send(Entity<GizmoRuntimeComponent> ent, string part, string text, bool pending = false)
    {
        ent.Comp.Settings[part + ".result"] = GizmoValue.Zero;
        if (!Usable(ent, part, out var proto) || !pending && _timing.CurTime < ent.Comp.NextSend)
            return;

        if (!pending)
        {
            ent.Comp.NextSend = _timing.CurTime + TimeSpan.FromSeconds(0.25);
            if (proto.Role != GizmoPartRole.StationRadio && ent.Comp.Recipient == "" &&
                (_queue.Count >= 144 || _broadcast.Count > 0 || _signalsRemaining <= 0 && _timing.CurTime < _nextWorldWindow))
            {
                if (_broadcast.Count < 256 && _pendingRadio.Add(ent.Owner))
                    _broadcast.Enqueue((ent.Owner, ent.Comp, part, text, _timing.CurTime + TimeSpan.FromSeconds(0.5)));
                else
                    ent.Comp.Dropped++;
                return;
            }
        }
        if (proto.Role == GizmoPartRole.StationRadio)
        {
            SendStationRadio(ent, part, text);
            return;
        }
        var xform = Transform(ent);
        var origin = _transform.GetWorldPosition(xform);
        var frequency = ent.Comp.Frequencies.GetValueOrDefault(part, DefaultFrequency);
        var gridWide = proto.Role == GizmoPartRole.Wireless && ServerOnGrid(xform.GridUid);

        var sequence = ++ent.Comp.Sent;
        EntityCoordinates? position = Setting(ent, part, "gps").Truthy &&
            PartsOf(ent, GizmoPartRole.Gps).Any(gps => ent.Comp.Net.LinkedToProcessor(ent.Comp.Parts[gps]))
            ? _transform.GetMoverCoordinates(ent) : null;
        var receivers = proto.Role == GizmoPartRole.Wireless ? _wireless : _bands.GetValueOrDefault((int) Math.Round(frequency * 10));
        if (receivers == null)
            return;
        var paired = proto.Role == GizmoPartRole.Wireless && ent.Comp.PairedDevice != null && ent.Comp.Recipient == "";
        var destinations = paired
            ? Peer(ent) is { } target ? new[] { target.Owner } : Array.Empty<EntityUid>()
            : receivers.Take(256).ToArray();
        var offset = ent.Comp.SendOffset;
        if (offset < 0)
            offset = Array.IndexOf(destinations, ent.Owner) + 1;
        ent.Comp.Delivered = ent.Comp.Skipped = 0;
        var senders = _lastSenders > 0 ? _lastSenders : destinations.Length;
        var quota = ent.Comp.Recipient != "" ? 4 : Math.Clamp(768 / Math.Max(1, senders), 3, 64);
        _senders.Add(ent.Owner);
        for (var n = 0; n < destinations.Length; n++)
        {
            var uid = destinations[(offset + n) % destinations.Length];
            if (uid == ent.Owner || !TryComp<GizmoRuntimeComponent>(uid, out var other) ||
                !Exists(uid) || Transform(uid).MapID != xform.MapID ||
                ent.Comp.Recipient != "" && other.Address != ent.Comp.Recipient ||
                proto.Role == GizmoPartRole.Wireless && !paired &&
                (other.PairedDevice != null ? Peer((uid, other))?.Owner != ent.Owner : ent.Comp.Channel != other.Channel))
                continue;

            if (proto.Role == GizmoPartRole.Wireless)
            {
                var near = (_transform.GetWorldPosition(uid) - origin).Length() <= WirelessRange;
                if (!near && !(gridWide && Transform(uid).GridUid == xform.GridUid))
                    continue;
            }

            foreach (var receiver in PartsOf((uid, other), proto.Role))
            {
                if (proto.Role == GizmoPartRole.Radio && Math.Abs(other.Frequencies.GetValueOrDefault(receiver, DefaultFrequency) - frequency) > 0.01)
                    continue;

                if (other.Suspended || other.Tripped || other.OutOfPower || other.Depth > 0 || other.Queued >= 32)
                    continue;
                if (Restricted(uid, "radio"))
                    continue;
                if (ent.Comp.Delivered >= quota || _queue.Count >= 192 || !SpendGlobal(ref _signalsRemaining))
                {
                    ent.Comp.Skipped++;
                    continue;
                }
                ent.Comp.SendOffset = (offset + n + 1) % destinations.Length;
                var before = other.Queued;
                Direct((uid, other), other.Parts[receiver], 1);
                Enqueue(uid, GizmoEventKind.Signal, receiver, "signal", new GizmoValue(text), sender: ent.Comp.Address, sequence: sequence, position: position);
                if (before == other.Queued && other.Vm?.Has(GizmoEventKind.Signal, receiver) == true)
                {
                    ent.Comp.Skipped++;
                    continue;
                }
                ent.Comp.Delivered++;
                ent.Comp.Settings[part + ".result"] = GizmoValue.One;
            }
        }
    }

    private bool ServerOnGrid(EntityUid? grid)
    {
        if (grid == null)
            return false;

        foreach (var server in _servers)
        {
            if (TryComp<GizmoRuntimeComponent>(server, out var runtime) && !runtime.Suspended && !runtime.OutOfPower &&
                Transform(server).GridUid == grid && Transform(server).Anchored)
                return true;
        }

        return false;
    }

    private void Tune(Entity<GizmoRuntimeComponent> ent, string part, double frequency)
    {
        if (Usable(ent, part, out _) && Ready(ent, part, 0.1f))
        {
            ent.Comp.Frequencies[part] = Math.Clamp(Math.Round(frequency, 1), 1000, 1600);
            RegisterRadio(ent);
        }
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

        if (proto.Role != GizmoPartRole.SoundBank || ent.Comp.Tones.Count != 0)
            return;
        foreach (var tone in sound.ToLowerInvariant().Split(',', 9).Take(8))
            if (SoundBank.ContainsKey(tone.Trim()))
                ent.Comp.Tones.Enqueue(tone.Trim());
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
        if (!Usable(ent, part, out _) || !TryComp<PullerComponent>(ent, out var puller) || !AccessWorld(ent.Comp))
            return;

        if (!start)
        {
            if (puller.Pulling is { } pulled && TryComp<PullableComponent>(pulled, out var pullable))
                _pulling.TryStopPull(pulled, pullable, ent);
            return;
        }

        var target = ResolveTarget(ent, TouchRange);
        if (puller.Pulling == null && target is { } item && InReach(ent, item) &&
            !(Restricted(ent, "people") && HasComp<MobStateComponent>(item)) &&
            (item != ent.Comp.Pointed || _pulling.GetPuller(item) == null && !_container.IsEntityInContainer(item)))
            _pulling.TryStartPull(ent, item, puller);
        var success = target != null && puller.Pulling == target;
        ent.Comp.Settings[part + ".result"] = Flag(success);
        Enqueue(ent, success ? GizmoEventKind.Grabbed : GizmoEventKind.Failed, part, "result", Flag(success));
    }

    private void Throw(Entity<GizmoRuntimeComponent> ent, string part)
    {
        if (!Usable(ent, part, out var proto))
            return;
        if (proto.Role == GizmoPartRole.Arm)
        {
            StartArm(ent, part, "throw");
            return;
        }
        if (proto.Role != GizmoPartRole.Puller || !Ready(ent, "$throw", 0.5f))
            return;
        if (!TryComp<PullerComponent>(ent, out var puller) || puller.Pulling is not { } pulled || pulled == ent.Owner ||
            Restricted(ent, "people") && HasComp<MobStateComponent>(pulled))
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
        ent.Comp.DoorResult = "unavailable";
        if (Restricted(ent, "station"))
            return;
        if (Kind(ent) == GizmoCaseKind.Robot && Attached(ent, RobotCard) is { } card)
        {
            UseRobotCard(ent, card, mode);
            return;
        }
        if (ent.Comp.DoorGrant is not { } grant || !TryComp<GizmoCaseComponent>(ent, out var gizmo) ||
            gizmo.LinkedDoor != grant.Target || gizmo.Kind != GizmoCaseKind.Airlock && !Has(ent, GizmoPartRole.DoorControl, out _) ||
            !Ready(ent, "door", 0.5f) || !InReach(ent, grant.Target) || !TryComp<DoorComponent>(grant.Target, out var door))
            return;

        var bolting = mode is "bolt" or "unbolt";
        if (!CanControl(grant, bolting))
        {
            ent.Comp.DoorResult = "denied";
            return;
        }

        if (mode == "toggle")
            mode = door.State == DoorState.Closed ? "open" : "close";

        var changed = mode switch
        {
            "open" => _doors.TryOpen(grant.Target, door, grant.Card),
            "close" => _doors.TryClose(grant.Target, door, grant.Card),
            "bolt" or "unbolt" => TryComp<DoorBoltComponent>(grant.Target, out var bolts) &&
                _doors.TrySetBoltDown((grant.Target, bolts), mode == "bolt", grant.Card),
            _ => false
        };
        ent.Comp.DoorResult = changed ? "ok" : door.State == DoorState.Welded ? "welded" :
            TryComp<DoorBoltComponent>(grant.Target, out var latch) && latch.BoltsDown ? "bolted" :
            TryComp<ApcPowerReceiverComponent>(grant.Target, out var supply) && !supply.Powered ? "unpowered" : "blocked";
        if (changed)
            _adminLog.Add(LogType.Action, bolting ? LogImpact.High : LogImpact.Low,
                $"Gizmo {ToPrettyString(ent):gizmo} used {mode} on {ToPrettyString(grant.Target):door} authorized by {ToPrettyString(grant.User):user} with {ToPrettyString(grant.Card):card}");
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

    private void Target(Entity<GizmoRuntimeComponent> ent, string mode)
    {
        if (!AccessWorld(ent.Comp))
            return;
        ent.Comp.Samples.Clear();
        var visible = mode is "first" or "next" or "critical" && ent.Comp.Roles.ContainsKey(GizmoPartRole.ViewSensor) ? View(ent) : null;
        visible?.RemoveAll(uid => TerminatingOrDeleted(uid));
        ent.Comp.Destination = null;
        ent.Comp.Target = mode switch
        {
            "first" when visible?.Count > 0 => visible[0],
            "next" when visible?.Count > 0 => visible[(visible.IndexOf(ent.Comp.Target ?? default) + 1) % visible.Count],
            "critical" when visible != null => visible.Cast<EntityUid?>().FirstOrDefault(m => m != null && _mobState.IsCritical(m.Value)),
            "operator" => ent.Comp.Operator,
            "pointed" => ent.Comp.Pointed ?? EntityUid.Invalid,
            "item" or "door" or "machine" or "object" or "nextobject" => SelectObject(ent, mode),
            "nearest" => ResolveNearest(ent),
            "holder" => Holder(ent),
            _ => null,
        };
        if (ent.Comp.Drive == GizmoDriveMode.Selected)
        {
            ent.Comp.Arrived = false;
            ent.Comp.NextDrive = TimeSpan.Zero;
        }
    }

    private EntityUid? ResolveNearest(Entity<GizmoRuntimeComponent> ent)
    {
        ent.Comp.Target = null;
        return ResolveTarget(ent, ScanRange);
    }

    private EntityUid? UsbReadTarget(Entity<GizmoRuntimeComponent> ent)
    {
        if (Kind(ent) == GizmoCaseKind.Embedded && Machine(ent) is { } host && HasComp<ApcPowerReceiverComponent>(host))
            return host;
        if (Comp<GizmoCaseComponent>(ent).Machine is { } machine)
            return InReach(ent, machine) && HasComp<ApcPowerReceiverComponent>(machine) ? machine : null;
        var coords = Transform(ent).Coordinates;
        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        foreach (var other in _lookup.GetEntitiesInRange<ApcPowerReceiverComponent>(coords, 1.5f))
        {
            if (other.Owner == ent.Owner || !Transform(other).Anchored || !InReach(ent, other))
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
        if (ControlHost(ent, on) || ent.Comp.PowerGrant is not { } grant || !Ready(ent, "usb", 0.5f))
            return;

        var machine = grant.Target;
        if (Kind(ent) == GizmoCaseKind.Embedded)
        {
            if (!_container.TryGetContainingContainer((ent.Owner, null, null), out var slot) ||
                slot.ID != "gizmo_control" || slot.Owner != machine)
                return;
        }
        else if (Comp<GizmoCaseComponent>(ent).Machine != machine || !InReach(ent, machine))
            return;

        if (!TryComp<ApcPowerReceiverComponent>(machine, out var receiver) || !CanSwitch(machine))
            return;

        if (TryComp<EmitterComponent>(machine, out var emitter))
        {
            if (_powerState.GetWorkingState(machine) == on || !Transform(machine).Anchored ||
                !TryComp<PhysicsComponent>(machine, out var physics) || physics.BodyType != BodyType.Static ||
                !CanControl(grant))
                return;
            if (on)
                _emitter.SwitchOn(machine, emitter);
            else
                _emitter.SwitchOff(machine, emitter);
        }
        else
        {
            if (receiver.PowerDisabled != on || !CanControl(grant))
                return;

            _power.SetPowerDisabled(machine, !on);
        }

        _adminLog.Add(LogType.Action, LogImpact.High,
            $"Gizmo {ToPrettyString(ent):gizmo} switched {ToPrettyString(machine):machine} {(on ? "on" : "off")} authorized by {ToPrettyString(grant.User):user} with {ToPrettyString(grant.Card):card}");
    }

    #endregion
}
