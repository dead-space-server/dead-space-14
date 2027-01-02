// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.Electrocution;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Flash;
using Content.Server.NPC.Components;
using Content.Server.NPC.Systems;
using Content.Shared.Chat;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Examine;
using Content.Shared.GameTicking;
using Content.Server.Hands.Systems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared.Popups;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.Throwing;
using Content.Shared.Verbs;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private FlashSystem _flash = default!;
    [Dependency] private GizmoCaseAccessSystem _caseAccess = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NPCSteeringSystem _steering = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private const float SenseRange = 2.5f;
    private const float TouchRange = 1.3f;
    private const int MaxFaults = 20;
    private static readonly ProtoId<DamageTypePrototype> Heat = "Heat";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();
    private readonly Dictionary<EntityUid, EntityUid> _inserters = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GizmoEmbeddedComponent, EntGotInsertedIntoContainerMessage>(OnControllerInserted);
        SubscribeLocalEvent<GizmoEmbeddedComponent, EntGotRemovedFromContainerMessage>(OnControllerRemoved);
        SubscribeLocalEvent<GizmoCaseComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<GizmoCaseComponent, ComponentShutdown>((uid, _, _) => _inserters.Remove(uid));
        SubscribeLocalEvent<GizmoCaseComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<GizmoCaseComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<GizmoCaseComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<GizmoCaseComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<GizmoCaseComponent, ThrownEvent>(OnThrown);
        SubscribeLocalEvent<GizmoCaseComponent, GetVerbsEvent<ActivationVerb>>(OnBeltVerb);
        SubscribeLocalEvent<GizmoCaseComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<GizmoCaseComponent, GetVerbsEvent<AlternativeVerb>>(OnVerbs);
        SubscribeLocalEvent<GizmoRuntimeComponent, ListenEvent>(OnListen);
        SubscribeLocalEvent<GizmoRuntimeComponent, ComponentShutdown>(OnRuntimeShutdown);
        SubscribeLocalEvent<GizmoBoardComponent, ComponentInit>((_, board, _) => ValidateRoute(board));
        SubscribeLocalEvent<GizmoBoardComponent, ExaminedEvent>(OnBoardExamined);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundCleanup);
        InitializeDevices();
        InitializeOperatorModules();
        InitializeScope();
        InitializePanels();
        InitializeInteractions();
        InitializeMedic();
        SubscribeLocalEvent<GizmoDockComponent, GetVerbsEvent<AlternativeVerb>>(DockVerbs);
        SubscribeLocalEvent<Content.Shared.PDA.PdaComponent, GetVerbsEvent<AlternativeVerb>>(PdaCommands);
        SubscribeLocalEvent<GizmoRuntimeComponent, DamageModifyEvent>(OnKitDamage);
        SubscribeLocalEvent<GizmoShieldComponent, DamageModifyEvent>(ShieldHit);
        SubscribeLocalEvent<GizmoRuntimeComponent, Content.Shared.Item.GettingPickedUpAttemptEvent>(OnLiftAttempt);
        SubscribeLocalEvent<GizmoRuntimeComponent, EntityTerminatingEvent>(OnKitLost);
        SubscribeLocalEvent<GizmoCarrierComponent, GetVerbsEvent<AlternativeVerb>>(OnUnclip);
        SubscribeLocalEvent<GizmoCarrierComponent, Content.Shared.Interaction.Events.UseInHandEvent>((uid, clip, _) => CarrierSignal(uid, clip, "use"));
        SubscribeLocalEvent<GizmoCarrierComponent, Content.Shared.Damage.Systems.DamageChangedEvent>((uid, clip, ev) =>
        {
            if (ev.DamageIncreased)
                CarrierSignal(uid, clip, "damage");
        });
        SubscribeLocalEvent<GizmoCarrierComponent, Content.Shared.Storage.Components.StorageAfterOpenEvent>(
            (Entity<GizmoCarrierComponent> host, ref Content.Shared.Storage.Components.StorageAfterOpenEvent _) =>
                CarrierSignal(host.Owner, host.Comp, "open"));
        SubscribeLocalEvent<GizmoRuntimeComponent, RefreshMovementSpeedModifiersEvent>((Entity<GizmoRuntimeComponent> ent, ref RefreshMovementSpeedModifiersEvent ev) => ev.ModifySpeed(ent.Comp.Speed * (TryComp<GizmoCaseComponent>(ent, out var kit) && kit.Guard ? 0.5f : 1f)));
        SubscribeLocalEvent<GizmoRuntimeComponent, RefreshWeightlessModifiersEvent>(OnFlightMovement);
    }

    private void OnRoundCleanup(RoundRestartCleanupEvent args)
    {
        _queue.Clear();
        _processing.Clear();
        _restarts.Clear();
        _broadcast.Clear();
        _pendingRadio.Clear();
        _senders.Clear();
        _bands.Clear();
        _wireless.Clear();
        _servers.Clear();
        _inserters.Clear();
        _busyVents.Clear();
        _reservations.Clear();
        _gateCooldown.Clear();
        _scopes.Clear();
        _viewers.Clear();
        _forms.Clear();
        _matches.Clear();
        _matchCooldown.Clear();
        _mobs.Clear();
        _telemetry.Clear();
        _routeDoors.Clear();
        _refreshRouteDoors = TimeSpan.Zero;
        _due.Clear();
        _elapsed.Clear();
        _pulseDue.Clear();
    }

    #region Lifecycle

    private void OnInsertAttempt(Entity<GizmoCaseComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled)
            return;
        if (args.SlotEntity != ent.Owner)
        {
            if (args.Slot.ID == "gizmo_control" && ent.Comp.Kind == GizmoCaseKind.Embedded &&
                TryComp<GizmoRuntimeComponent>(ent, out var runtime))
                runtime.PendingInstall = args.User is { } installer ? (args.SlotEntity, installer, _timing.CurTime) : null;
            return;
        }
        if (args.Slot.ID is "gizmo_a" or "gizmo_b")
        {
            args.Cancelled = ent.Comp.Kind != GizmoCaseKind.Server ||
                !TryComp<GizmoCaseComponent>(args.Item, out var module) || module.Kind != GizmoCaseKind.Handheld;
            return;
        }
        if (args.User is { } user && args.Slot.ID == ent.Comp.BoardSlot)
            _inserters[ent] = user;
        if (args.Slot.ID != ent.Comp.BoardSlot || !TryComp<GizmoBoardComponent>(args.Item, out var board))
            return;
        if (board.MaxParts <= ent.Comp.MaxBoard)
            return;

        args.Cancelled = true;
        if (args.User is { } who)
            _popup.PopupEntity(Loc.GetString("gizmo-case-board-big", ("board", board.MaxParts), ("max", ent.Comp.MaxBoard)), ent, who);
    }

    private void OnInserted(Entity<GizmoCaseComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        Interaction(ent, "insert", item: args.Entity, value: args.Container.ID);
        if (args.Container.ID == "head")
            Enqueue(ent, GizmoEventKind.Event, "hat", "value", GizmoValue.One, args.Entity);
        if (args.Container.ID == ent.Comp.MmiSlot)
        {
            if (TryComp<GizmoRuntimeComponent>(ent, out var piloted))
                ConnectMmi((ent, piloted), args.Entity);
            return;
        }

        if (args.Container.ID != ent.Comp.BoardSlot)
            return;

        var user = _inserters.GetValueOrDefault(ent);
        _inserters.Remove(ent);
        if (ent.Comp.Deploys != null)
        {
            if (user != default)
                LogDangerous(ent, args.Entity, user, "put a dangerous board into");
            return;
        }

        if (ent.Comp.Kind == GizmoCaseKind.Grenade)
            return;

        Boot(ent, args.Entity, user == default ? null : user);
    }

    private void LogDangerous(EntityUid gizmo, EntityUid board, EntityUid user, string action)
    {
        if (!TryComp<GizmoBoardComponent>(board, out var boardComp) || !boardComp.Harmful || boardComp.Stage != GizmoBoardStage.Soldered)
            return;

        var parts = new List<string>();
        var attack = boardComp.Source.Length <= GizmoTerminalComponent.BoardLimit &&
            (boardComp.Source.Contains("attack") || boardComp.Source.Contains("атака"));
        foreach (var part in boardComp.Layout.Parts)
        {
            if (_proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto) && proto.Harmful)
                parts.Add($"{part.Name} ({proto.ID})");
        }

        if (parts.Count == 0 && !attack)
            return;

        if (attack)
            parts.Add("robot attack mode");

        var impact = EnsureComp<GizmoAlertComponent>(board).Impact(GizmoAlert.Assembly, user, action, _timing.CurTime);
        _adminLog.Add(LogType.Action, impact,
            $"{ToPrettyString(user == default ? null : user):user} {action} gizmo {ToPrettyString(gizmo):gizmo}: dangerous to people ({string.Join(", ", parts)})");
    }

    private void OnRemoved(Entity<GizmoCaseComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        Interaction(ent, "remove", item: args.Entity, value: args.Container.ID);
        if (args.Container.ID == "gizmo_game" && !TerminatingOrDeleted(ent) && TryComp<GizmoPanelComponent>(ent, out var panel))
        {
            _scopeUi.CloseUi(ent.Owner, GizmoPanelKey.Screen);
            if (_matches.Remove(ent.Owner, out var game) && game.CustomMap)
                RemComp<GizmoMapSourceComponent>(ent);
            PublishFace(ent, panel, null);
        }
        if (args.Container.ID == "head")
            Enqueue(ent, GizmoEventKind.Event, "hat", "value", GizmoValue.Zero, args.Entity);
        if (args.Container.ID == ent.Comp.MmiSlot)
        {
            if (_mind.TryGetMind(ent, out var mindId, out var mind))
            {
                _mind.TransferTo(mindId, args.Entity, true, mind: mind);
                if (TryComp<GizmoRuntimeComponent>(ent, out var live))
                    foreach (var port in PartsOf((ent, live), GizmoPartRole.Mmi))
                        Enqueue(ent, GizmoEventKind.Pilot, port, "value", GizmoValue.Zero);
            }
            return;
        }

        if (args.Container.ID != ent.Comp.BoardSlot)
            return;

        RemComp<GizmoRuntimeComponent>(ent);
        ent.Comp.Display = "";
        Dirty(ent);
    }

    private void OnRuntimeShutdown(Entity<GizmoRuntimeComponent> ent, ref ComponentShutdown args)
    {
        ReleaseDevice(ent.Owner);
        ClearShortcuts(ent.Comp);
        StopSiren(ent);
        if (ent.Comp.NoteSource != null)
            ent.Comp.NoteSource = _audio.Stop(ent.Comp.NoteSource);
        DropGuard(ent.Comp);
        if (ent.Comp.Cycle != null)
            EndCycle(ent, "cancelled");
        if (TerminatingOrDeleted(ent))
        {
            RemoveRegistrations(ent);
            return;
        }

        if (TryComp<GizmoPanelComponent>(ent, out var panel) && panel.FromDisplay)
        {
            _scopeUi.CloseUi(ent.Owner, GizmoPanelKey.Screen);
            RemComp<GizmoPanelComponent>(ent);
        }
        if (ent.Comp.SeatMode != "auto")
            SetSeatMode(ent, "auto");
        _light.SetEnabled(ent, false);
        if (ent.Comp.Beam is { } beam)
        {
            QueueDel(beam);
            ent.Comp.Beam = null;
        }
        _steering.Unregister(ent);
        SetMedicReverse(ent, false);
        RemComp<ActiveListenerComponent>(ent);
        RemComp<ActiveNPCComponent>(ent);
        if (Attached(ent, DaughterSlot) is { } child && _container.TryGetContainer(ent, DaughterSlot, out var port))
            _container.Remove(child, port);
        ReleaseSocket(ent.Comp.Board);
        RemoveRobotEquipment(ent);
        StopOperatorModules(ent);
        if (ent.Comp.AddedSpeech)
            RemComp<Content.Shared.Corvax.TTS.TTSComponent>(ent);
        StopAutomation(ent);
        UnregisterDevices(ent);
        ShutdownDevices(ent);
    }

    private static void ValidateRoute(GizmoBoardComponent board)
    {
        const int max = GizmoRuntimeComponent.MaxBeacons;
        if (board.Route.Count <= max && board.Route.Keys.All(slot => slot is >= 1 and <= max))
            return;

        var route = new Dictionary<int, EntityCoordinates>();
        for (var slot = 1; slot <= max; slot++)
        {
            if (board.Route.TryGetValue(slot, out var point))
                route.Add(slot, point);
        }
        board.Route = route;
    }

    public void Boot(Entity<GizmoCaseComponent> ent, EntityUid board, EntityUid? user)
    {
        RemComp<GizmoRuntimeComponent>(ent);
        if (!TryComp<GizmoBoardComponent>(board, out var boardComp) || boardComp.Stage != GizmoBoardStage.Soldered)
            return;

        var net = new GizmoNetlist(boardComp.Layout, boardComp.Width, boardComp.Height, _proto, boardComp.Joints);
        if (net.HasShort)
        {
            Burn(ent, (board, boardComp));
            return;
        }

        var runtime = AddComp<GizmoRuntimeComponent>(ent);
        ValidateRoute(boardComp);
        runtime.Beacons = boardComp.Route;
        runtime.Board = board;
        runtime.Net = net;
        runtime.Unlocked = boardComp.Harmful;
        runtime.Started = _timing.CurTime;
        runtime.NextTick = _timing.CurTime + TimeSpan.FromSeconds(1);
        runtime.NextSense = _timing.CurTime;
        runtime.Operator = user;
        runtime.Home = Transform(ent).Coordinates;

        for (var i = 0; i < boardComp.Layout.Parts.Count; i++)
        {
            if (net.Protos[i] is not { } proto)
                continue;

            var name = boardComp.Layout.Parts[i].Name;
            runtime.Parts[name] = i;
            runtime.Inputs[name] = 0;
            if (boardComp.Condition.GetValueOrDefault(name, 100) <= 0)
                net.Powered[i] = false;
            if (!net.Powered[i])
                continue;
            if (!runtime.Roles.TryGetValue(proto.Role, out var names))
                runtime.Roles[proto.Role] = names = new();
            names.Add(name);
            if (proto.Role is GizmoPartRole.Microphone or GizmoPartRole.Recorder && net.Powered[i])
                EnsureComp<ActiveListenerComponent>(ent).Range = 4f;
            if (proto.Role == GizmoPartRole.Puller && !HasComp<PullerComponent>(ent))
            {
                AddComp(ent.Owner, new PullerComponent(ent.Comp.Kind != GizmoCaseKind.Robot));
                runtime.AddedPuller = true;
            }
            if (proto.Role == GizmoPartRole.Motor && net.Powered[i] && runtime.Motor.Length == 0)
                runtime.Motor = name;
        }

        var processor = runtime.Parts.Values.Any(i => net.Protos[i]?.Role == GizmoPartRole.Processor && net.Powered[i]);
        if (boardComp.Source.Length > GizmoTerminalComponent.BoardLimit)
            runtime.LastError = Loc.GetString("gizmo-script-error-too-long");
        else if (processor && boardComp.Source.Length > 0)
        {
            var info = new List<GizmoTerminalPartInfo>();
            foreach (var (name, i) in runtime.Parts)
            {
                var proto = net.Protos[i]!;
                info.Add(new GizmoTerminalPartInfo(name, proto.ID, proto.Role, net.LinkedToProcessor(i), proto.Harmful));
            }

            var program = GizmoTerminalSystem.Compile(boardComp.Source, info, out var errors);
            if (errors.Count == 0 && (!program.Harmful || runtime.Unlocked))
                runtime.Vm = new GizmoInterpreter(program, new Host(this, (ent, runtime)));
            else if (errors.Count != 0)
                runtime.LastError = errors[0].ToString();
        }

        if (ent.Comp.Kind == GizmoCaseKind.Robot)
            EnsureComp<ActiveNPCComponent>(ent);

        InstallRobotEquipment((ent, runtime));
        BootDevices((ent, runtime));
        StartModules((ent, runtime));
        SetupAutomation((ent, runtime), boardComp);

        if (runtime.Unlocked)
            LogDangerous(ent, board, user ?? default, ent.Comp.Kind == GizmoCaseKind.Robot ? "deployed a dangerous robot" : "assembled a dangerous");

        if (Operational(ent, ent.Comp))
            Fire((ent, runtime), GizmoEventKind.Start);
        else
        {
            runtime.PendingStart = true;
            if (user is { } installer)
                _popup.PopupEntity(Loc.GetString("gizmo-case-unpowered"), ent, installer);
        }
    }

    private void Burn(Entity<GizmoCaseComponent> ent, Entity<GizmoBoardComponent> board)
    {
        board.Comp.Stage = GizmoBoardStage.Burnt;
        Dirty(board);
        Spawn("EffectSparks", Transform(ent).Coordinates);
        _audio.PlayPvs(ent.Comp.ShortSound, ent);
        _popup.PopupEntity(Loc.GetString("gizmo-short-circuit"), ent, PopupType.MediumCaution);
        if (Holder(ent) is { } holder)
            _damage.TryChangeDamage(holder, new DamageSpecifier(_proto.Index(Heat), 4), origin: ent);
    }

    #endregion

    #region Interaction

    private void OnUseInHand(Entity<GizmoCaseComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<GizmoPanelComponent>(ent, out var panel) && (panel.Portable || panel.FromDisplay) && HasPanelContent(ent))
        {
            args.Handled = true;
            OpenPanel(ent, args.User);
            return;
        }
        if (ent.Comp.Deploys is { } deploys)
        {
            args.Handled = Deploy(ent, deploys, args.User);
            return;
        }

        if (!TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        args.Handled = true;
        Press((ent, runtime), args.User);
    }

    private void OnActivate(Entity<GizmoCaseComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || !Operational(ent, ent.Comp))
            return;
        if (TryComp<GizmoPanelComponent>(ent, out var panel) && (panel.Wall || HasPanelContent(ent)))
        {
            args.Handled = true;
            OpenPanel(ent, args.User);
            return;
        }
        if (!TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;
        args.Handled = true;
        Press((ent, runtime), args.User);
    }

    private void OnThrown(Entity<GizmoCaseComponent> ent, ref ThrownEvent args)
    {
        Interaction(ent, "throw", args.User);
        if (TryComp<GizmoRuntimeComponent>(ent, out var live))
            live.Thrown++;
        if (ent.Comp.Kind != GizmoCaseKind.Grenade || TryComp<GizmoRuntimeComponent>(ent, out _))
            return;
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is not { } board)
            return;
        Boot(ent, board, args.User);
    }

    private void OnBeltVerb(Entity<GizmoCaseComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (ent.Comp.Kind is not (GizmoCaseKind.Belt or GizmoCaseKind.Wrist or GizmoCaseKind.Glasses or GizmoCaseKind.Earpiece or GizmoCaseKind.Pack or GizmoCaseKind.Boots or GizmoCaseKind.Mask) || !args.CanAccess || !args.CanInteract)
            return;
        if (!TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;
        var uid = ent.Owner;
        var user = args.User;
        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString("gizmo-belt-press"),
            Act = () => Press((uid, runtime), user),
        });
    }

    private bool Deploy(Entity<GizmoCaseComponent> ent, EntProtoId deploys, EntityUid user)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is not { } board)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-case-no-board"), ent, user);
            return true;
        }

        var robot = Spawn(deploys, _transform.GetMoverCoordinates(user));
        if (!TryComp<GizmoCaseComponent>(robot, out var robotCase))
        {
            QueueDel(robot);
            return true;
        }
        CopyChassis(ent.Comp, robotCase);
        Dirty(robot, robotCase);
        if (!_itemSlots.TryInsert(robot, robotCase.BoardSlot, board, user) ||
            _itemSlots.GetItemOrNull(robot, robotCase.BoardSlot) != board)
        {
            QueueDel(robot);
            return true;
        }

        if (ent.Comp.CustomName.Length > 0)
            SetCaseName((robot, robotCase), ent.Comp.CustomName);
        if (TryComp<GizmoRuntimeComponent>(robot, out var runtime))
            runtime.Operator = user;

        _adminLog.Add(LogType.EntitySpawn, LogImpact.Medium, $"{ToPrettyString(user):user} deployed gizmo robot {ToPrettyString(robot):robot}");
        QueueDel(ent);
        return true;
    }

    private void OnVerbs(Entity<GizmoCaseComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        if (TryComp<GizmoPanelComponent>(ent, out var panel) && panel.Mobile &&
            HasPanelContent(ent) && PanelAccess(ent, user))
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-open-controls"),
                Act = () => OpenPanel(ent, user),
            });
        AddOffer(ent.Owner, user, args);
        AddUnpair(ent.Owner, user, args);
        DaughterVerbs(ent, user, args);
        if (TryComp<GizmoRuntimeComponent>(ent, out var liveKit))
        {
            PanelVerbs((ent.Owner, liveKit), user, args);
            AddCardControls(ent, liveKit, args);
            AddInjectorVerb(ent, liveKit, ref args);
            if (_hands.TryGetActiveItem(user, out var activeTool) && activeTool is { } tool && _tools.HasQuality(tool, PulseTool) &&
                (liveKit.Operator == user || Researcher(ent, user)))
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("gizmo-access-kit"),
                    Act = () => Configure((ent.Owner, liveKit), user, tool),
                });
            if (liveKit.Hardware.Contains("Companion"))
                foreach (var touch in new[] { "pet", "hug" })
                    args.Verbs.Add(new AlternativeVerb
                    {
                        Text = Loc.GetString("gizmo-access-" + touch),
                        Act = () => PetRobot(ent.Owner, user, touch),
                    });
        }
        if (_caseAccess.IsOpenFor(ent.Comp, user) && _hands.IsHolding(user, ent.Owner))
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-case-rename"),
                Priority = -10,
                Act = () => RenameCase(ent, user),
            });
        }

        if (TryComp<GizmoRuntimeComponent>(ent, out var runtime))
        {
            AddWeaponVerbs(ent, ref args);
            if (!ent.Comp.Locked)
            foreach (var bin in Compartments(ent))
            {
                var binId = bin.ID;
                if (binId.StartsWith(BinPrefix, StringComparison.Ordinal) && ManagedBay(runtime, binId[BinPrefix.Length..]))
                    continue;
                foreach (var cargo in bin.ContainedEntities)
                {
                    args.Verbs.Add(new AlternativeVerb
                    {
                        Text = Loc.GetString("gizmo-cargo-remove", ("item", cargo)),
                        IconEntity = GetNetEntity(cargo),
                        Act = () =>
                        {
                            if (ent.Comp.Locked || !InReach(user, ent) || !bin.Contains(cargo) || !ReleaseCargo(ent, cargo, Transform(ent).Coordinates))
                                return;
                            _hands.TryPickupAnyHand(user, cargo);
                            ent.Comp.Loaded = Compartments(ent).Any(b => b.ContainedEntities.Count != 0);
                            Dirty(ent);
                        },
                    });
                }
            }
            var buttons = runtime.Parts.Where(p => runtime.Net.Protos[p.Value]?.Role == GizmoPartRole.Button).Select(p => p.Key).OrderBy(n => n).ToList();
            if (panel is { FromDisplay: true } && runtime.Roles.ContainsKey(GizmoPartRole.Keyboard))
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("gizmo-keyboard-title"),
                    Act = () =>
                    {
                        if (PanelAccess(ent, user) && TryComp<GizmoRuntimeComponent>(ent, out var live) && live == runtime)
                            OpenKeyboard((ent, live), user);
                    },
                });
            if (buttons.Count > 1 || ent.Comp.IndividualButtons || panel is { FromDisplay: true })
            {
                var priority = 10;
                foreach (var button in buttons)
                {
                    var name = button;
                    var label = Setting((ent, runtime), name, "label").Text;
                    args.Verbs.Add(new AlternativeVerb
                    {
                        Text = Loc.GetString("gizmo-press-verb", ("button", string.IsNullOrWhiteSpace(label) ? name : label)),
                        Priority = priority--,
                        Act = () =>
                        {
                            if (TryComp<GizmoRuntimeComponent>(ent, out var live))
                                Press((ent, live), user, name);
                        },
                    });
                }
            }
        }

        if (ent.Comp.Kind != GizmoCaseKind.Robot || ent.Comp.Deploys != null)
            return;

        if (_inventory.TryGetSlotEntity(ent, "head", out var hat))
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-hat-remove"),
                Act = () =>
                {
                    if (InReach(user, ent) && _inventory.TryGetSlotEntity(ent, "head", out var current) && current == hat &&
                        _inventory.TryUnequip(user, ent, "head", silent: true))
                        _hands.TryPickupAnyHand(user, hat.Value);
                },
            });
        }
        AddRobotControls(ent, args);
        if (!MayFold(ent, user))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-robot-fold"),
            Act = () => Fold(ent, user),
        });
    }

    private void Fold(Entity<GizmoCaseComponent> ent, EntityUid user)
    {
        if (!MayFold(ent, user))
            return;
        if (_inventory.TryGetSlotEntity(ent, "head", out _) && !_inventory.TryUnequip(user, ent, "head", silent: true))
            return;
        var chassis = SpawnAtPosition(ent.Comp.FoldsTo, Transform(ent).Coordinates);
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is { } board &&
            (!TryComp<GizmoCaseComponent>(chassis, out var chassisCase) ||
             !_itemSlots.TryInsert(chassis, chassisCase.BoardSlot, board, null) ||
             _itemSlots.GetItemOrNull(chassis, chassisCase.BoardSlot) != board))
        {
            QueueDel(chassis);
            return;
        }

        if (TryComp<GizmoCaseComponent>(chassis, out var folded))
        {
            CopyChassis(ent.Comp, folded);
            Dirty(chassis, folded);
            if (ent.Comp.CustomName.Length > 0)
                SetCaseName((chassis, folded), ent.Comp.CustomName);
        }

        _hands.TryPickupAnyHand(user, chassis);
        QueueDel(ent);
    }

    private void OnExamined(Entity<GizmoCaseComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (HasComp<Robust.Shared.Player.ActorComponent>(args.Examiner) && InReach(args.Examiner, ent))
            Interaction(ent, "examine", args.Examiner);
        args.PushMarkup(Loc.GetString("gizmo-case-fits", ("max", ent.Comp.MaxBoard)));
        args.PushMarkup(Loc.GetString(_caseAccess.IsOpenFor(ent.Comp, args.Examiner)
            ? "gizmo-case-service-open"
            : "gizmo-case-service-closed"));

        if (TryComp<GizmoRuntimeComponent>(ent, out var unit) && (unit.Task != "" || unit.Face != "" || unit.Status != ""))
            args.PushMarkup(FormattedMessage.EscapeText($"{unit.Face} {unit.Task} {unit.Status}".Trim()));
        if (unit != null)
            PanelExamine((ent.Owner, unit), args);
        if (ent.Comp.Display.Length > 0)
            args.PushMarkup(Loc.GetString("gizmo-case-display", ("text", FormattedMessage.EscapeText(ent.Comp.Display))));

        if (ent.Comp.Deploys != null)
        {
            args.PushMarkup(Loc.GetString("gizmo-case-deploy-hint"));
            return;
        }

        if (!TryComp<GizmoRuntimeComponent>(ent, out var runtime))
        {
            var board = _itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot);
            args.PushMarkup(Loc.GetString(board == null ? "gizmo-case-empty" : "gizmo-case-dead"));
            return;
        }

        if (args.IsInDetailsRange && runtime.Roles.ContainsKey(GizmoPartRole.Injector))
            args.PushMarkup(InjectorLevel(runtime.Board));

        if (runtime.Suspended || runtime.OutOfPower)
            args.PushMarkup(Loc.GetString(runtime.Suspended ? "gizmo-robot-stopped" : "gizmo-robot-flat"));
        else if (!Operational(ent, ent.Comp))
            args.PushMarkup(Loc.GetString("gizmo-case-unpowered"));
        else if (runtime.Faults > MaxFaults)
            args.PushMarkup(Loc.GetString("gizmo-runtime-halted"));
        else
            args.PushMarkup(Loc.GetString(runtime.Vm != null ? "gizmo-case-running" : "gizmo-case-no-program"));
        if (runtime.Roles.ContainsKey(GizmoPartRole.Arm) && ent.Comp.Kind is not (GizmoCaseKind.Manipulator or GizmoCaseKind.Robot))
            args.PushMarkup(Loc.GetString("gizmo-case-arm-incompatible"));
        if (runtime.Armed || runtime.FanArmed)
            args.PushMarkup(Loc.GetString("gizmo-charge-armed"));
        if (runtime.Roles.TryGetValue(GizmoPartRole.Light, out var lights) && lights.Count > 1)
            args.PushMarkup(Loc.GetString("gizmo-light-shared"));
        if (runtime.Dropped > 0)
            args.PushMarkup(Loc.GetString("gizmo-over-budget", ("count", runtime.Dropped)));
    }

    private void OnBoardExamined(Entity<GizmoBoardComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("gizmo-board-stage-" + ent.Comp.Stage.ToString().ToLowerInvariant()));
        if (ent.Comp.Source.Length > 0)
            args.PushMarkup(Loc.GetString("gizmo-board-programmed"));
        if (ent.Comp.Harmful && args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("gizmo-board-unlocked"));
    }

    private void Press(Entity<GizmoRuntimeComponent> ent, EntityUid user, string? only = null)
    {
        if (!Operational(ent, Comp<GizmoCaseComponent>(ent)))
            return;
        if (only == null && Comp<GizmoCaseComponent>(ent).IndividualButtons)
        {
            _popup.PopupEntity(Loc.GetString("gizmo-control-buttons"), ent, user);
            return;
        }
        var pressed = false;
        Interaction(ent, "use", user);
        Contact(ent, user, null);
        foreach (var (name, i) in ent.Comp.Parts)
        {
            if (only != null && name != only)
                continue;
            if (ent.Comp.Net.Protos[i]?.Role != GizmoPartRole.Button || !ent.Comp.Net.Powered[i] || Flake(ent, i))
                continue;

            pressed = true;
            var momentary = Setting(ent, name, "mode").ToString() == "pulse";
            var state = !momentary && ent.Comp.Inputs[name] > 0 ? 0 : 1;
            ent.Comp.Inputs[name] = state;
            if (ent.Comp.Operator == null)
                ent.Comp.Operator = user;
            Direct(ent, i, state);
            if (ent.Comp.Net.LinkedToProcessor(i))
                Fire(ent, GizmoEventKind.Press, name);
            if (momentary)
            {
                ent.Comp.Inputs[name] = 0;
                Direct(ent, i, 0);
            }
        }

        if (only == null)
            pressed |= OpenKeyboard(ent, user);

        _popup.PopupEntity(Loc.GetString(pressed ? "gizmo-press" : "gizmo-press-nothing"), ent, user);
    }

    private void OnListen(Entity<GizmoRuntimeComponent> ent, ref ListenEvent args)
    {
        if (args.Source == ent.Owner || args.Looc)
            return;
        var fromGizmo = TryComp<GizmoRuntimeComponent>(args.Source, out var source);
        if (source?.ReplyingToGizmo == true)
            return;

        var previous = ent.Comp.ReplyingToGizmo;
        ent.Comp.ReplyingToGizmo |= fromGizmo;
        try
        {
            HearSpeech(ent, args);
        }
        finally
        {
            ent.Comp.ReplyingToGizmo = previous;
        }
    }

    private void HearSpeech(Entity<GizmoRuntimeComponent> ent, ListenEvent args)
    {
        Noise(ent, args.Source, "speech", 1);

        foreach (var (name, i) in ent.Comp.Parts)
        {
            var role = ent.Comp.Net.Protos[i]?.Role;
            if (role is not (GizmoPartRole.Microphone or GizmoPartRole.Recorder) || !ent.Comp.Net.Powered[i] || Flake(ent, i))
                continue;

            var heard = args.Message.Length > 120 ? args.Message[..120] : args.Message;
            if (Setting(ent, name, "mute").Truthy ||
                Setting(ent, name, "prefix") is { IsText: true } filter && !heard.StartsWith(filter.ToString(), StringComparison.OrdinalIgnoreCase))
                continue;
            ent.Comp.Inputs[name] = 1;
            Direct(ent, i, 1);
            if (role == GizmoPartRole.Recorder && heard.Length > 0)
            {
                ent.Comp.Clips[name] = heard;
                Enqueue(ent, GizmoEventKind.Ready, name);
            }
            if (ent.Comp.Vm == null || !ent.Comp.Net.LinkedToProcessor(i))
                continue;

            Enqueue(ent, GizmoEventKind.Hear, name, "heard", new GizmoValue(heard), sender: Name(args.Source), fromOperator: args.Source == ent.Comp.Operator, actor: args.Source);
        }
    }

    #endregion

    #region Update

    private readonly List<string> _due = new(16);

    private readonly List<(EntityUid Id, GizmoRuntimeComponent Runtime)> _restarts = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        foreach (var (id, current) in _restarts)
        {
            if (TryComp<GizmoRuntimeComponent>(id, out var live) && live == current && TryComp<GizmoCaseComponent>(id, out var body))
                Boot((id, body), current.Board, current.Operator);
        }
        _restarts.Clear();
        var now = _timing.CurTime;
        RescueTick(now);
        UpdateScopes(now);
        UpdatePanels(now);
        ProcessQueue();
        DrainBroadcasts();
        var query = EntityQueryEnumerator<GizmoRuntimeComponent, GizmoCaseComponent>();
        var due = _due;
        while (query.MoveNext(out var uid, out var runtime, out var gizmo))
        {
            if (runtime.HardwareChanged)
            {
                runtime.HardwareChanged = false;
                _restarts.Add((uid, runtime));
                continue;
            }
            var ent = (uid, runtime);
            if (runtime.ReverseLock != null && (runtime.Drive != GizmoDriveMode.Selected ||
                runtime.Destination == null || runtime.Arrived || PilotedByMind(uid)))
                SetMedicReverse(ent, false);
            if (runtime.Shortcuts.Length > 0 && now >= runtime.NextShortcut)
                SyncShortcuts(ent, now);
            if (gizmo.FlightEngine || runtime.Roles.ContainsKey(GizmoPartRole.Charger))
                UpdateCharge(ent, now);
            if (gizmo.FlightEngine)
                UpdateFlight(ent, gizmo);
            if (runtime.SirenLight != null || runtime.SirenAudio != null)
                CheckSiren(ent, gizmo, now);
            if (!Operational(uid, gizmo) || runtime.DebugPaused && !runtime.DebugStep)
                continue;
            if (runtime.Lamp != null || runtime.Score != null || runtime.NoteSource != null)
                UpdateEffects(ent, gizmo, now);
            if (runtime.PendingStart)
            {
                runtime.PendingStart = false;
                Fire(ent, GizmoEventKind.Start);
            }
            if (runtime.WaitingDoor != null)
                OpenRouteDoor(ent);
            AutomationTick(ent, gizmo, now);
            UpdateModules(ent, gizmo, now);
            if (runtime.HasSensors && now >= runtime.NextSense)
            {
                runtime.NextSense = now + TimeSpan.FromSeconds(0.5);
                Sense(ent);
            }

            if (runtime.WakeOn == null && (runtime.HasTick || runtime.Vm?.NeedsClock == true) && now >= runtime.NextTick)
            {
                runtime.NextTick = now + TimeSpan.FromSeconds(1);
                Fire(ent, GizmoEventKind.Tick);
            }

            if (runtime.Timers.Count > 0)
            {
                due.Clear();
                foreach (var (name, time) in runtime.Timers)
                {
                    if (now >= time)
                        due.Add(name);
                }

                foreach (var name in due)
                {
                    if (runtime.DebugPaused && !runtime.DebugStep)
                        break;
                    runtime.Timers.Remove(name);
                    Fire(ent, GizmoEventKind.Timer, name);
                }
            }

            if (!runtime.DebugPaused && gizmo.Kind == GizmoCaseKind.Robot && now >= runtime.NextDrive)
            {
                runtime.NextDrive = now + TimeSpan.FromSeconds(0.8);
                DriveTick((uid, runtime));
            }
        }
    }

    private void Sense(Entity<GizmoRuntimeComponent> ent)
    {
        Poll(ent);
        var holder = Holder(ent);
        foreach (var (name, i) in ent.Comp.Parts)
        {
            if (ent.Comp.Net.Protos[i]?.Role is not { } role)
                continue;

            if (role == GizmoPartRole.Microphone && ent.Comp.Inputs[name] > 0)
            {
                ent.Comp.Inputs[name] = 0;
                continue;
            }

            if (role != GizmoPartRole.Sensor || !ent.Comp.Net.Powered[i])
                continue;

            _mobs.Clear();
            var radius = Setting(ent, name, "radius").AsNumber();
            _lookup.GetEntitiesInRange(Transform(ent).Coordinates, radius > 0 ? (float) Math.Clamp(radius, 1, 5) : SenseRange, _mobs);
            var count = _mobs.Count(m => m.Owner != ent.Owner && m.Owner != holder && _mobState.IsAlive(m, m.Comp));
            ent.Comp.Settings[name + ".count"] = new GizmoValue(count);
            var seen = count > 0;
            var value = seen ? 1 : 0;
            if (Math.Abs(ent.Comp.Inputs[name] - value) < 0.5)
                continue;

            ent.Comp.Inputs[name] = value;
            Direct(ent, i, value);
            Enqueue(ent, seen ? GizmoEventKind.Enter : GizmoEventKind.Leave, name);
            if (value > 0 && ent.Comp.Net.LinkedToProcessor(i))
                Fire(ent, GizmoEventKind.Sense, name);
        }
    }

    private void Fire(Entity<GizmoRuntimeComponent> ent, GizmoEventKind kind, string target = "")
    {
        if (ent.Comp.Vm is not { } vm || ent.Comp.Faults > MaxFaults || !Operational(ent, Comp<GizmoCaseComponent>(ent)))
            return;

        if (!vm.Has(kind, target) || !Wake(ent.Comp, kind, target) || ent.Comp.DebugPaused && !ent.Comp.DebugStep)
            return;
        RefreshBudget(ent.Comp);
        if (ent.Comp.Budget <= 0 || ent.Comp.Depth > 0)
        {
            ent.Comp.Dropped++;
            return;
        }
        ent.Comp.DebugStep = false;
        ent.Comp.LastEvent = kind.ToString().ToLowerInvariant() + " " + target;
        ent.Comp.Depth++;
        var before = ent.Comp.Budget;
        GizmoScriptError? error;
        try
        {
            error = vm.Fire(kind, target, before);
            ent.Comp.Budget = Math.Max(0, vm.Capacity - vm.Spent);
        }
        finally
        {
            ent.Comp.Depth--;
        }
        if (kind != GizmoEventKind.Tick || error != null)
            Note(ent, kind.ToString().ToLowerInvariant() + (target.Length == 0 ? "" : " " + target));
        if (error == null)
            return;

        ent.Comp.LastError = error.Line + ": " + error.Message;
        Note(ent, error.Line + ": " + error.Message);
        ent.Comp.Faults++;
        _popup.PopupEntity(Loc.GetString("gizmo-runtime-error", ("line", error.Line), ("message", error.Message)), ent, PopupType.SmallCaution);
        if (ent.Comp.Faults > MaxFaults)
        {
            Note(ent, "halted");
            _popup.PopupEntity(Loc.GetString("gizmo-runtime-halted"), ent, PopupType.MediumCaution);
        }
    }

    private void Note(Entity<GizmoRuntimeComponent> ent, string line)
    {
        if (!TryComp<GizmoBoardComponent>(ent.Comp.Board, out var board))
            return;
        if (line.Length > GizmoOs.MaxLine)
            line = line[..GizmoOs.MaxLine];
        board.Trace.Add(line);
        while (board.Trace.Count > 16)
            board.Trace.RemoveAt(0);
    }

    #endregion

    #region Outputs

    private bool Flake(Entity<GizmoRuntimeComponent> ent, int part)
    {
        return ent.Comp.Net.IsFlaky(part) && _random.Prob(0.25f);
    }

    private bool Ready(Entity<GizmoRuntimeComponent> ent, string key, float seconds)
    {
        var now = _timing.CurTime;
        if (ent.Comp.Cooldowns.TryGetValue(key, out var next) && now < next)
            return false;
        ent.Comp.Cooldowns[key] = now + TimeSpan.FromSeconds(seconds);
        return true;
    }

    private void Direct(Entity<GizmoRuntimeComponent> ent, int input, double value)
    {
        if (!Operational(ent, Comp<GizmoCaseComponent>(ent)))
            return;
        RefreshBudget(ent.Comp);
        foreach (var (output, pin) in ent.Comp.Net.Routes(input))
        {
            if (++ent.Comp.LogicSteps > 128)
            {
                ent.Comp.Dropped++;
                return;
            }
            if (ent.Comp.Net.Protos[output]!.IsLogic)
            {
                Logic(ent, output, pin, value);
                continue;
            }
            var name = ent.Comp.Net.Layout.Parts[output].Name;
            switch (ent.Comp.Net.Protos[output]?.Role)
            {
                case GizmoPartRole.Speaker when value > 0:
                    Beep(ent, name);
                    break;
                case GizmoPartRole.Display:
                    Show(ent, name, new GizmoValue(value).ToString());
                    break;
                case GizmoPartRole.Motor:
                    Drive(ent, name, value > 0 ? GizmoDriveMode.Wander : GizmoDriveMode.Stop);
                    break;
                default:
                    Output(ent, name, new GizmoValue(value));
                    break;
            }
        }
    }

    private bool Usable(Entity<GizmoRuntimeComponent> ent, string part, out GizmoPartPrototype proto)
    {
        proto = default!;
        if (!ent.Comp.Parts.TryGetValue(part, out var i) || ent.Comp.Net.Protos[i] is not { } found || !ent.Comp.Net.Powered[i])
            return false;
        if (found.Harmful && (!ent.Comp.Unlocked || Restricted(ent, "weapons")) || BlockedPart(ent, found.Role))
            return false;

        proto = found;
        return !Flake(ent, i);
    }

    private double ReadInput(Entity<GizmoRuntimeComponent> ent, string part)
    {
        return ent.Comp.Inputs.GetValueOrDefault(part);
    }

    private void Output(Entity<GizmoRuntimeComponent> ent, string part, GizmoValue value)
    {
        if (ent.Comp.Roles.ContainsKey(GizmoPartRole.Injector) &&
            ent.Comp.Parts.TryGetValue(part, out var pin) && ent.Comp.Net.Protos[pin]?.Role == GizmoPartRole.Injector)
        {
            ent.Comp.Settings[part + ".status"] = new GizmoValue("denied");
            ent.Comp.Settings[part + ".last"] = GizmoValue.Zero;
        }

        if (!Usable(ent, part, out var proto) || ent.Comp.Tripped && proto.Role != GizmoPartRole.Fuse)
            return;

        if (proto.Role is >= GizmoPartRole.WeaponMount and <= GizmoPartRole.FanCharge)
        {
            CombatOutput(ent, proto.Role, value);
            return;
        }
        if (proto.Harmful && proto.Role != GizmoPartRole.Injector && value.Truthy && value.Text != "disarm" && !CanEngage(ent))
            return;

        if (proto.Role >= GizmoPartRole.Illuminance || proto.Role is GizmoPartRole.Recorder or GizmoPartRole.RemoteCamera
            or GizmoPartRole.Display or GizmoPartRole.StationLink or GizmoPartRole.Radio or GizmoPartRole.Wireless)
        {
            Command(ent, part, proto.Role, value);
            return;
        }
        var on = value.Truthy;
        switch (proto.Role)
        {
            case GizmoPartRole.Light:
                ent.Comp.Inputs[part] = on ? 1 : 0;
                _light.SetEnabled(ent.Comp.Beam ?? ent.Owner, on);
                if (on && value.AsNumber() > 1)
                    SetLamp(ent, energy: (float) Math.Clamp(value.AsNumber(), 1, 3));
                break;
            case GizmoPartRole.Shocker when on && Ready(ent, part, 2f):
                var hit = false;
                foreach (var target in Targets(ent))
                    if (!Protected(ent, target))
                        hit |= _electrocution.TryDoElectrocution(target, ent, 10, TimeSpan.FromSeconds(2), true);
                ent.Comp.Settings[part + ".result"] = Flag(hit);
                Enqueue(ent, hit ? GizmoEventKind.Ready : GizmoEventKind.Failed, part, "result", Flag(hit));
                LogHarm(ent, part);
                break;
            case GizmoPartRole.Heater when on && Ready(ent, part, 1f):
                if (_itemSlots.GetItemOrNull(ent, "gizmo_in") is { } inlet)
                {
                    if (_solutions.TryGetDrainableSolution(inlet, out var solution, out var contents) && contents.Volume > 0)
                    {
                        var goal = (float) Math.Clamp(value.AsNumber(), 273, 373);
                        if (contents.Temperature < goal)
                            _solutions.SetTemperature(solution.Value, Math.Min(contents.Temperature + 5, goal));
                    }
                    break;
                }
                foreach (var target in Targets(ent))
                    if (!Protected(ent, target))
                        _damage.TryChangeDamage(target, new DamageSpecifier(_proto.Index(Heat), 6), origin: ent);
                LogHarm(ent, part);
                break;
            case GizmoPartRole.Flasher when on && Ready(ent, part, 6f):
                _flash.FlashArea(ent, null, 3f, TimeSpan.FromSeconds(3));
                LogHarm(ent, part);
                break;
            case GizmoPartRole.Usb:
                UsbOut(ent, on);
                break;
            case GizmoPartRole.Charge when !on || value.Text is "arm" or "disarm":
                ent.Comp.Armed = value.Text == "arm";
                break;
            case GizmoPartRole.Charge when on && !ent.Comp.Discharged:
                if (value.Text == "trigger" && !ent.Comp.Armed)
                    return;
                ent.Comp.Armed = false;
                ent.Comp.Discharged = true;
                LogHarm(ent, part);
                _explosion.QueueExplosion(_transform.GetMapCoordinates(ent), "Default", 20f, 5f, 6f, ent);
                QueueDel(ent);
                break;
        }
    }

    private void LogHarm(Entity<GizmoRuntimeComponent> ent, string part)
    {
        var impact = EnsureComp<GizmoAlertComponent>(ent.Comp.Board)
            .Impact(GizmoAlert.Activation, ent.Comp.Operator, part, _timing.CurTime);
        _adminLog.Add(LogType.Action, impact, $"Gizmo {ToPrettyString(ent):gizmo} activated {part} (owner {ToPrettyString(ent.Comp.Operator):user})");
    }

    private void Say(Entity<GizmoRuntimeComponent> ent, string part, string text)
    {
        if (!Usable(ent, part, out var proto) || string.IsNullOrWhiteSpace(text) || _timing.CurTime < ent.Comp.NextSpeak)
            return;

        var limit = Comp<GizmoCaseComponent>(ent).VolumeLimit;
        if (limit == 0 || Restricted(ent, "audio"))
            return;
        ent.Comp.NextSpeak = _timing.CurTime + TimeSpan.FromSeconds(2);
        if (proto.Role != GizmoPartRole.SpeechSynthesizer)
        {
            _chat.TrySendInGameICMessage(ent, text, limit < 50 ? InGameICChatType.Whisper : InGameICChatType.Speak, ChatTransmitRange.Normal, ignoreActionBlocker: true);
            return;
        }

        var mode = limit < 50 || Setting(ent, part, "whisper").Truthy ? InGameICChatType.Whisper : InGameICChatType.Speak;
        WithVoice(ent, part, text, () => _chat.TrySendInGameICMessage(ent, text, mode, ChatTransmitRange.Normal,
            checkRadioPrefix: false, ignoreActionBlocker: true));
    }

    private void Show(Entity<GizmoRuntimeComponent> ent, string part, string text)
    {
        if (!Usable(ent, part, out _) || !TryComp<GizmoCaseComponent>(ent, out var gizmo) || gizmo.Display == text)
            return;

        Panel(ent, part, text, false);
        if (Ready(ent, "$panel", 1f))
            _popup.PopupEntity(text, ent);
    }

    private void Beep(Entity<GizmoRuntimeComponent> ent, string part)
    {
        if (!Usable(ent, part, out _) || !Ready(ent, part, 0.5f) || !TryComp<GizmoCaseComponent>(ent, out var gizmo))
            return;

        if (gizmo.Kind == GizmoCaseKind.Earpiece && Holder(ent) is { } listener)
            _audio.PlayEntity(gizmo.BeepSound, listener, ent);
        else
            if (gizmo.VolumeLimit > 0)
                _audio.PlayPvs(gizmo.BeepSound, ent, Robust.Shared.Audio.AudioParams.Default.WithVolume(Volume(gizmo)));
    }

    private void SetTimer(Entity<GizmoRuntimeComponent> ent, string name, double seconds)
    {
        if (ent.Comp.Timers.Count >= 16 && !ent.Comp.Timers.ContainsKey(name))
            return;
        ent.Comp.Timers[name] = _timing.CurTime + TimeSpan.FromSeconds(seconds);
    }

    private void Drive(Entity<GizmoRuntimeComponent> ent, string part, GizmoDriveMode mode)
    {
        if (!Usable(ent, part, out _))
            return;
        if (mode == GizmoDriveMode.Attack && (!ent.Comp.Unlocked || Restricted(ent, "weapons") || Restricted(ent, "people")))
            return;

        if (ent.Comp.Drive == mode)
            return;
        ent.Comp.Arrived = false;
        ent.Comp.OperatorLost = false;
        ent.Comp.NavigationError = "";
        ent.Comp.Drive = mode;
        ent.Comp.MissedStops = 0;
        if (mode == GizmoDriveMode.Patrol)
            ent.Comp.BeaconIndex = NextBeacon(ent.Comp, 0);
        ent.Comp.NextDrive = TimeSpan.Zero;
        if (mode == GizmoDriveMode.Stop)
            _steering.Unregister(ent);
    }

    private void Go(EntityUid uid, EntityCoordinates coordinates, float range, bool direct = false)
    {
        if (!WithinFence(uid, coordinates) || Restricted(uid, "move"))
        {
            _steering.Unregister(uid);
            if (TryComp<GizmoRuntimeComponent>(uid, out var blocked))
                blocked.NavigationError = "BOUNDARY";
            return;
        }
        if (TryComp<NPCSteeringComponent>(uid, out var stuck) && stuck.Status == SteeringStatus.NoPath)
            RemComp<NPCSteeringComponent>(uid);

        if (TryComp<GizmoRuntimeComponent>(uid, out var live))
            ScanDoors((uid, live));
        var steering = _steering.Register(uid, coordinates);
        steering.Range = range;
        steering.RepathRange = direct ? 16f : 1.5f;
        if (steering.Status == SteeringStatus.NoPath)
        {
            steering.Status = SteeringStatus.Moving;
            steering.FailedPathCount = 0;
        }
    }

    private EntityUid? Holder(EntityUid uid)
    {
        if (!_container.TryGetContainingContainer((uid, null, null), out var container))
            return null;
        return HasComp<MobStateComponent>(container.Owner) ? container.Owner : null;
    }

    private List<EntityUid> Targets(Entity<GizmoRuntimeComponent> ent)
    {
        var list = new List<EntityUid>();
        if (Holder(ent) is { } holder)
        {
            list.Add(holder);
            return list;
        }

        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, TouchRange, _mobs);
        foreach (var mob in _mobs)
        {
            if (mob.Owner != ent.Owner)
                list.Add(mob);
        }

        return list;
    }

    private EntityUid? Nearest(Entity<GizmoRuntimeComponent> ent, float range)
    {
        _mobs.Clear();
        var coords = Transform(ent).Coordinates;
        _lookup.GetEntitiesInRange(coords, range, _mobs);
        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        var origin = _transform.GetWorldPosition(ent);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner || !_mobState.IsAlive(mob, mob.Comp) || HasComp<GizmoCaseComponent>(mob))
                continue;
            var distance = (_transform.GetWorldPosition(mob) - origin).LengthSquared();
            if (distance >= bestDistance)
                continue;
            best = mob;
            bestDistance = distance;
        }

        return best;
    }

    private void DriveTick(Entity<GizmoRuntimeComponent> ent)
    {
        if (ent.Comp.Motor.Length == 0 || PilotedByMind(ent))
            return;

        var xform = Transform(ent);
        switch (ent.Comp.Drive)
        {
            case GizmoDriveMode.Stop:
                return;
            case GizmoDriveMode.Wander:
            {
                if (_random.Prob(0.4f))
                {
                    var offset = _random.NextAngle().ToVec() * _random.NextFloat(1.5f, 4f);
                    Go(ent, xform.Coordinates.Offset(offset), 0.4f);
                }

                break;
            }
            case GizmoDriveMode.Follow:
            {
                if (ent.Comp.Operator is not { } owner || TerminatingOrDeleted(owner) || !InPointRange(ent.Owner, owner))
                {
                    _steering.Unregister(ent);
                    if (!ent.Comp.OperatorLost)
                        Enqueue(ent, GizmoEventKind.Lost, ent.Comp.Motor);
                    ent.Comp.OperatorLost = true;
                    break;
                }
                ent.Comp.OperatorLost = false;
                Go(ent, new EntityCoordinates(owner, Vector2.Zero), 1.2f);
                break;
            }
            case GizmoDriveMode.Flee:
            {
                if (Nearest(ent, 6f) is not { } threat)
                    break;
                var away = _transform.GetWorldPosition(ent) - _transform.GetWorldPosition(threat);
                if (away.LengthSquared() < 0.01f)
                    away = new Vector2(1, 0);
                Go(ent, xform.Coordinates.Offset(Vector2.Normalize(away) * 4f), 0.4f);
                break;
            }
            case GizmoDriveMode.Selected:
            case GizmoDriveMode.Beacon:
            case GizmoDriveMode.Patrol:
            case GizmoDriveMode.Home:
                Navigate(ent);
                break;
            case GizmoDriveMode.Attack:
            {
                if (!CanEngage(ent) || Nearest(ent, 8f) is not { } victim || Protected(ent, victim))
                    break;
                Go(ent, Transform(victim).Coordinates, 1.2f);
                var distance = (_transform.GetWorldPosition(victim) - _transform.GetWorldPosition(ent)).Length();
                if (distance <= TouchRange && Ready(ent, "attack", 1.5f))
                {
                    _damage.TryChangeDamage(victim, new DamageSpecifier(_proto.Index(Blunt), 8), origin: ent);
                    _popup.PopupEntity(Loc.GetString("gizmo-robot-attack", ("target", victim)), ent, PopupType.MediumCaution);
                    var impact = EnsureComp<GizmoAlertComponent>(ent.Comp.Board)
                        .Impact(GizmoAlert.Attack, ent.Comp.Operator, victim.ToString(), _timing.CurTime);
                    _adminLog.Add(LogType.AttackArmedClick, impact, $"Gizmo robot {ToPrettyString(ent):robot} hit {ToPrettyString(victim):target} (owner {ToPrettyString(ent.Comp.Operator):user})");
                }

                break;
            }
        }
    }

    #endregion

    private sealed class Host : IGizmoHost, IGizmoAutomation
    {
        private readonly GizmoRuntimeSystem _system;
        private readonly Entity<GizmoRuntimeComponent> _ent;

        public Host(GizmoRuntimeSystem system, Entity<GizmoRuntimeComponent> ent)
        {
            _system = system;
            _ent = ent;
        }

        public double Time => (_system._timing.CurTime - _ent.Comp.Started).TotalSeconds;

        public double Random(double min, double max)
        {
            if (max < min)
                (min, max) = (max, min);
            return min + _system._random.NextDouble() * (max - min);
        }

        public double ReadInput(string part) => _system.ReadInput(_ent, part);

        public void Output(string part, GizmoValue value) => _system.Output(_ent, part, value);

        public void Say(string part, string text) => _system.Say(_ent, part, text);

        public void Show(string part, string text) => _system.Show(_ent, part, text);

        public void Beep(string part) => _system.Beep(_ent, part);

        public void SetTimer(string name, double seconds) => _system.SetTimer(_ent, name, seconds);

        public void Drive(string part, GizmoDriveMode mode) => _system.Drive(_ent, part, mode);

        public GizmoValue Read(string part, string field) => _system.Read(_ent, part, field);

        public void Send(string part, string text) => _system.Send(_ent, part, text);

        public void Tune(string part, double frequency) => _system.Tune(_ent, part, frequency);

        public void Pulse(string part) => _system.Pulse(_ent, part);

        public void Play(string part, string sound) => _system.Play(_ent, part, sound);

        public void Point(string part) => _system.Point(_ent, part);

        public void Pull(string part, bool start) => _system.Pull(_ent, part, start);

        public void Door(string mode) => _system.Door(_ent, mode);

        public void Dispense() => _system.Dispense(_ent);

        public void Write(string part, string key, GizmoValue value) => _system.Write(_ent, part, key, value);

        public void Fire() => _system.Fire(_ent);

        public void Target(string mode) => _system.Target(_ent, mode);

        public void Throw(string part) => _system.Throw(_ent, part);
        public bool Exists(EntityUid id) => !_system.TerminatingOrDeleted(id);
        public GizmoValue Execute(string command, GizmoValue[] args) => _system.Execute(_ent, command, args);
    }
}
