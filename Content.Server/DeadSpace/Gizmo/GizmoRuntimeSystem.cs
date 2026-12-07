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
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared.Popups;
using Content.Shared.Movement.Pulling.Components;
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
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly ElectrocutionSystem _electrocution = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly ExplosionSystem _explosion = default!;
    [Dependency] private readonly FlashSystem _flash = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly NPCSteeringSystem _steering = default!;
    [Dependency] private readonly PointLightSystem _light = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly ThrowingSystem _throwing = default!;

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
        SubscribeLocalEvent<GizmoBoardComponent, ExaminedEvent>(OnBoardExamined);
        InitializeDevices();
    }

    #region Lifecycle

    private void OnInsertAttempt(Entity<GizmoCaseComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled)
            return;
        if (args.User is { } user)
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
        var attack = boardComp.Source.Contains("attack") || boardComp.Source.Contains("атака");
        foreach (var part in boardComp.Layout.Parts)
        {
            if (_proto.TryIndex<GizmoPartPrototype>(part.Part, out var proto) && proto.Harmful)
                parts.Add($"{part.Name} ({proto.ID})");
        }

        if (parts.Count == 0 && !attack)
            return;

        if (attack)
            parts.Add("robot attack mode");

        _adminLog.Add(LogType.Action, LogImpact.Extreme,
            $"{ToPrettyString(user == default ? null : user):user} {action} gizmo {ToPrettyString(gizmo):gizmo}: dangerous to people ({string.Join(", ", parts)})");
    }

    private void OnRemoved(Entity<GizmoCaseComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.MmiSlot)
        {
            if (_mind.TryGetMind(ent, out var mindId, out var mind))
                _mind.TransferTo(mindId, args.Entity, true, mind: mind);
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
        if (TerminatingOrDeleted(ent))
            return;

        _light.SetEnabled(ent, false);
        _steering.Unregister(ent);
        RemComp<ActiveListenerComponent>(ent);
        RemComp<ActiveNPCComponent>(ent);
        ShutdownDevices(ent);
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
            if (proto.Role is GizmoPartRole.Microphone or GizmoPartRole.Recorder && net.Powered[i])
                EnsureComp<ActiveListenerComponent>(ent).Range = 4f;
            if (proto.Role == GizmoPartRole.Puller && net.Powered[i])
                EnsureComp<PullerComponent>(ent);
            if (proto.Role == GizmoPartRole.Motor && net.Powered[i] && runtime.Motor.Length == 0)
                runtime.Motor = name;
        }

        var processor = runtime.Parts.Values.Any(i => net.Protos[i]?.Role == GizmoPartRole.Processor && net.Powered[i]);
        if (processor && boardComp.Source.Length > 0)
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
        }

        if (ent.Comp.Kind == GizmoCaseKind.Robot)
            EnsureComp<ActiveNPCComponent>(ent);

        BootDevices((ent, runtime));

        if (runtime.Unlocked)
            LogDangerous(ent, board, user ?? default, ent.Comp.Kind == GizmoCaseKind.Robot ? "deployed a dangerous robot" : "assembled a dangerous");

        Fire((ent, runtime), GizmoEventKind.Start);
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
        if (args.Handled || !args.Complex || ent.Comp.Kind is not (GizmoCaseKind.Mounted or GizmoCaseKind.Robot))
            return;
        if (!TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        args.Handled = true;
        Press((ent, runtime), args.User);
    }

    private void OnThrown(Entity<GizmoCaseComponent> ent, ref ThrownEvent args)
    {
        if (ent.Comp.Kind != GizmoCaseKind.Grenade || TryComp<GizmoRuntimeComponent>(ent, out _))
            return;
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.BoardSlot) is not { } board)
            return;
        Boot(ent, board, args.User);
    }

    private void OnBeltVerb(Entity<GizmoCaseComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (ent.Comp.Kind != GizmoCaseKind.Belt || !args.CanAccess || !args.CanInteract)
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
        if (!TryComp<GizmoCaseComponent>(robot, out var robotCase) ||
            !_itemSlots.TryGetSlot(robot, robotCase.BoardSlot, out var slot) ||
            !_itemSlots.TryGetSlot(ent, ent.Comp.BoardSlot, out var oldSlot))
        {
            QueueDel(robot);
            return true;
        }

        _itemSlots.TryEject(ent, oldSlot, null, out _, true);
        _itemSlots.TryInsert(robot, slot, board, user);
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
        if (TryComp<GizmoRuntimeComponent>(ent, out var runtime))
        {
            var buttons = runtime.Parts.Where(p => runtime.Net.Protos[p.Value]?.Role == GizmoPartRole.Button).Select(p => p.Key).OrderBy(n => n).ToList();
            if (buttons.Count > 1)
            {
                var priority = 10;
                foreach (var button in buttons)
                {
                    var name = button;
                    args.Verbs.Add(new AlternativeVerb
                    {
                        Text = Loc.GetString("gizmo-press-verb", ("button", name)),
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

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-robot-fold"),
            Act = () => Fold(ent, user),
        });
    }

    private void Fold(Entity<GizmoCaseComponent> ent, EntityUid user)
    {
        var chassis = Spawn(ent.Comp.FoldsTo, Transform(ent).Coordinates);
        if (_itemSlots.TryGetSlot(ent, ent.Comp.BoardSlot, out var slot) && slot.Item is { } board &&
            TryComp<GizmoCaseComponent>(chassis, out var chassisCase) &&
            _itemSlots.TryGetSlot(chassis, chassisCase.BoardSlot, out var chassisSlot))
        {
            _itemSlots.TryEject(ent, slot, null, out _, true);
            _itemSlots.TryInsert(chassis, chassisSlot, board, null);
        }

        _hands.TryPickupAnyHand(user, chassis);
        QueueDel(ent);
    }

    private void OnExamined(Entity<GizmoCaseComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("gizmo-case-fits", ("max", ent.Comp.MaxBoard)));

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

        args.PushMarkup(Loc.GetString(runtime.Vm != null ? "gizmo-case-running" : "gizmo-case-no-program"));
    }

    private void OnBoardExamined(Entity<GizmoBoardComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("gizmo-board-stage-" + ent.Comp.Stage.ToString().ToLowerInvariant()));
        if (ent.Comp.Stage is GizmoBoardStage.Etched or GizmoBoardStage.Soldered)
            args.PushMarkup(Loc.GetString("gizmo-board-etch-quality", ("quality", (int) (ent.Comp.EtchQuality * 100))));
        if (ent.Comp.Source.Length > 0)
            args.PushMarkup(Loc.GetString("gizmo-board-programmed"));
        if (ent.Comp.Harmful && args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("gizmo-board-unlocked"));
    }

    private void Press(Entity<GizmoRuntimeComponent> ent, EntityUid user, string? only = null)
    {
        var pressed = false;
        foreach (var (name, i) in ent.Comp.Parts)
        {
            if (ent.Comp.Net.Protos[i]?.Role != GizmoPartRole.Button || !ent.Comp.Net.Powered[i] || Flake(ent, i))
                continue;
            if (only != null && name != only)
                continue;

            pressed = true;
            var state = ent.Comp.Inputs[name] > 0 ? 0 : 1;
            ent.Comp.Inputs[name] = state;
            if (ent.Comp.Operator == null)
                ent.Comp.Operator = user;
            Direct(ent, i, state);
            if (ent.Comp.Net.LinkedToProcessor(i))
                Fire(ent, GizmoEventKind.Press, name);
        }

        if (only == null)
            pressed |= OpenKeyboard(ent, user);

        _popup.PopupEntity(Loc.GetString(pressed ? "gizmo-press" : "gizmo-press-nothing"), ent, user);
    }

    private void OnListen(Entity<GizmoRuntimeComponent> ent, ref ListenEvent args)
    {
        if (args.Source == ent.Owner)
            return;

        foreach (var (name, i) in ent.Comp.Parts)
        {
            var role = ent.Comp.Net.Protos[i]?.Role;
            if (role is not (GizmoPartRole.Microphone or GizmoPartRole.Recorder) || !ent.Comp.Net.Powered[i] || Flake(ent, i))
                continue;

            var heard = args.Message.Length > 120 ? args.Message[..120] : args.Message;
            ent.Comp.Inputs[name] = 1;
            Direct(ent, i, 1);
            if (role == GizmoPartRole.Recorder && heard.Length > 0)
                ent.Comp.Clips[name] = heard;
            if (ent.Comp.Vm == null || !ent.Comp.Net.LinkedToProcessor(i))
                continue;

            ent.Comp.Vm.Variables["heard"] = new GizmoValue(heard);
            Fire(ent, GizmoEventKind.Hear, name);
        }
    }

    #endregion

    #region Update

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        ProcessQueue();
        var query = EntityQueryEnumerator<GizmoRuntimeComponent, GizmoCaseComponent>();
        var due = new List<string>();
        while (query.MoveNext(out var uid, out var runtime, out var gizmo))
        {
            var ent = (uid, runtime);
            if (now >= runtime.NextSense)
            {
                runtime.NextSense = now + TimeSpan.FromSeconds(0.5);
                Sense(ent);
            }

            if (now >= runtime.NextTick)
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
                    runtime.Timers.Remove(name);
                    Fire(ent, GizmoEventKind.Timer, name);
                }
            }

            if (gizmo.Kind == GizmoCaseKind.Robot && now >= runtime.NextDrive)
            {
                runtime.NextDrive = now + TimeSpan.FromSeconds(0.8);
                DriveTick((uid, runtime));
            }
        }
    }

    private void Sense(Entity<GizmoRuntimeComponent> ent)
    {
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
            _lookup.GetEntitiesInRange(Transform(ent).Coordinates, SenseRange, _mobs);
            var seen = _mobs.Any(m => m.Owner != ent.Owner && m.Owner != holder && _mobState.IsAlive(m, m.Comp));
            var value = seen ? 1 : 0;
            if (Math.Abs(ent.Comp.Inputs[name] - value) < 0.5)
                continue;

            ent.Comp.Inputs[name] = value;
            Direct(ent, i, value);
            if (value > 0 && ent.Comp.Net.LinkedToProcessor(i))
                Fire(ent, GizmoEventKind.Sense, name);
        }
    }

    private void Fire(Entity<GizmoRuntimeComponent> ent, GizmoEventKind kind, string target = "")
    {
        if (ent.Comp.Vm is not { } vm || ent.Comp.Faults > MaxFaults)
            return;

        var error = vm.Fire(kind, target);
        if (kind != GizmoEventKind.Tick || error != null)
            Note(ent, kind.ToString().ToLowerInvariant() + (target.Length == 0 ? "" : " " + target));
        if (error == null)
            return;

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
        foreach (var output in ent.Comp.Net.DirectOutputs(input))
        {
            var name = ent.Comp.Net.Layout.Parts[output].Name;
            switch (ent.Comp.Net.Protos[output]?.Role)
            {
                case GizmoPartRole.Speaker when value > 0:
                    Beep(ent, name);
                    break;
                case GizmoPartRole.Display:
                    Show(ent, name, value > 0 ? "1" : "0");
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
        if (found.Harmful && !ent.Comp.Unlocked)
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
        if (!Usable(ent, part, out var proto))
            return;

        var on = value.Truthy;
        switch (proto.Role)
        {
            case GizmoPartRole.Light:
                ent.Comp.Inputs[part] = on ? 1 : 0;
                _light.SetEnabled(ent, on);
                if (on && value.AsNumber() > 1)
                    _light.SetEnergy(ent, (float) Math.Clamp(value.AsNumber(), 1, 3));
                break;
            case GizmoPartRole.Shocker when on && Ready(ent, part, 2f):
                foreach (var target in Targets(ent))
                    _electrocution.TryDoElectrocution(target, ent, 10, TimeSpan.FromSeconds(2), true);
                LogHarm(ent, part);
                break;
            case GizmoPartRole.Heater when on && Ready(ent, part, 1f):
                foreach (var target in Targets(ent))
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
            case GizmoPartRole.Charge when on:
                LogHarm(ent, part);
                _explosion.QueueExplosion(_transform.GetMapCoordinates(ent), "Default", 20f, 5f, 6f, ent);
                QueueDel(ent);
                break;
        }
    }

    private void LogHarm(Entity<GizmoRuntimeComponent> ent, string part)
    {
        _adminLog.Add(LogType.Action, LogImpact.High, $"Gizmo {ToPrettyString(ent):gizmo} fired harmful part {part} (owner {ToPrettyString(ent.Comp.Operator):user})");
    }

    private void Say(Entity<GizmoRuntimeComponent> ent, string part, string text)
    {
        if (!Usable(ent, part, out _) || text.Length == 0 || _timing.CurTime < ent.Comp.NextSpeak)
            return;

        ent.Comp.NextSpeak = _timing.CurTime + TimeSpan.FromSeconds(2);
        _chat.TrySendInGameICMessage(ent, text, InGameICChatType.Speak, ChatTransmitRange.Normal, ignoreActionBlocker: true);
    }

    private void Show(Entity<GizmoRuntimeComponent> ent, string part, string text)
    {
        if (!Usable(ent, part, out _) || !TryComp<GizmoCaseComponent>(ent, out var gizmo) || gizmo.Display == text)
            return;

        gizmo.Display = text;
        Dirty(ent, gizmo);
        _popup.PopupEntity(text, ent);
    }

    private void Beep(Entity<GizmoRuntimeComponent> ent, string part)
    {
        if (!Usable(ent, part, out _) || !Ready(ent, part, 0.5f) || !TryComp<GizmoCaseComponent>(ent, out var gizmo))
            return;

        _audio.PlayPvs(gizmo.BeepSound, ent);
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
        if (mode == GizmoDriveMode.Attack && !ent.Comp.Unlocked)
            return;

        ent.Comp.Drive = mode;
        ent.Comp.NextDrive = TimeSpan.Zero;
        if (mode == GizmoDriveMode.Stop)
            _steering.Unregister(ent);
    }

    private void Go(EntityUid uid, EntityCoordinates coordinates, float range)
    {
        if (TryComp<NPCSteeringComponent>(uid, out var stuck) && stuck.Status == SteeringStatus.NoPath)
            RemComp<NPCSteeringComponent>(uid);

        var steering = _steering.Register(uid, coordinates);
        steering.Range = range;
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
                var target = ent.Comp.Operator is { } owner && Exists(owner) &&
                             (_transform.GetWorldPosition(owner) - _transform.GetWorldPosition(ent)).Length() < 15f
                    ? owner
                    : Nearest(ent, 8f);
                if (target != null)
                    Go(ent, Transform(target.Value).Coordinates, 1.2f);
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
            case GizmoDriveMode.Home:
                Go(ent, ent.Comp.Home, 0.5f);
                break;
            case GizmoDriveMode.Attack:
            {
                if (!ent.Comp.Unlocked || Nearest(ent, 8f) is not { } victim)
                    break;
                Go(ent, Transform(victim).Coordinates, 1.2f);
                var distance = (_transform.GetWorldPosition(victim) - _transform.GetWorldPosition(ent)).Length();
                if (distance <= TouchRange && Ready(ent, "attack", 1.5f))
                {
                    _damage.TryChangeDamage(victim, new DamageSpecifier(_proto.Index(Blunt), 8), origin: ent);
                    _popup.PopupEntity(Loc.GetString("gizmo-robot-attack", ("target", victim)), ent, PopupType.MediumCaution);
                    _adminLog.Add(LogType.AttackArmedClick, LogImpact.High, $"Gizmo robot {ToPrettyString(ent):robot} hit {ToPrettyString(victim):target} (owner {ToPrettyString(ent.Comp.Operator):user})");
                }

                break;
            }
        }
    }

    #endregion

    private sealed class Host : IGizmoHost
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

        public void Pay(double amount) => _system.Pay(_ent, amount);

        public void Fire() => _system.Fire(_ent);

        public void Target(string mode) => _system.Target(_ent, mode);

        public void Throw(string part) => _system.Throw(_ent, part);
    }
}
