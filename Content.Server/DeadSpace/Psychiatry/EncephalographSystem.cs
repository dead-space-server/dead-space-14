// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Surgery;
using System.Linq;
using Content.Server.DeadSpace.Surgery;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Server.DeadSpace.Body.Neurology;
using System.Numerics;
using Content.Server.Popups;
using Content.Shared.Body.Components;
using Content.Shared.Chat;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Ghost;
using Content.Shared.Hands;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Psychiatry;

public sealed partial class EncephalographSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SurgerySystem _surgery = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    [Dependency] private NeurologySystem _neurology = default!;

    private const float HearRange = 6f;
    private const float ScanRange = 4f;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EncephalographSubjectComponent, BrainStimulusEvent>(OnStimulus);
        SubscribeLocalEvent<EncephalographComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<EncephalographComponent, BoundUIClosedEvent>(OnUiClosed);
        SubscribeLocalEvent<EncephalographComponent, StartSignalMessage>(OnStartSignal);
        SubscribeLocalEvent<EncephalographComponent, PrintEncephalographMessage>(OnPrint);
        SubscribeLocalEvent<EncephalographComponent, SignalReactionMessage>(OnSignalReaction);
        SubscribeNetworkEvent<PsychiatryUnrealSoundEvent>(OnUnrealSound);
        SubscribeLocalEvent<EncephalographSubjectComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<EncephalographSubjectComponent, DamageChangedEvent>(OnDamaged);
        SubscribeLocalEvent<EncephalographSubjectComponent, MeleeAttackEvent>(OnAttack);
        SubscribeLocalEvent<EncephalographSubjectComponent, BeforeInteractHandEvent>(OnLook);
        SubscribeLocalEvent<EncephalographSubjectComponent, UserInteractUsingEvent>(OnUse);
        SubscribeLocalEvent<EncephalographSubjectComponent, PsychiatryBrainActivityEvent>(OnBrainActivity);
        SubscribeLocalEvent<EntitySpokeEvent>(OnSpoke);
        SubscribeLocalEvent<MemoryCardComponent, BoundUIOpenedEvent>(OnCardOpened);
        SubscribeLocalEvent<MemoryCardComponent, GotEquippedHandEvent>(OnCardPickedUp);
        _xform.OnGlobalMoveEvent += OnAnyMove;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _xform.OnGlobalMoveEvent -= OnAnyMove;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<EncephalographSubjectComponent>();
        while (query.MoveNext(out var uid, out var subject))
        {
            if (DropIfFar(uid, subject))
                continue;

            Decay(subject, frameTime);
            UpdateSignal(uid, subject);

            var fear = _psychiatry.InkblotFear(uid);
            if (FearHeld(uid))
                fear = Math.Max(fear, 0.9f);
            if (IsSick(uid) && GhostNearby(uid))
                fear = Math.Max(fear, 0.85f);
            if (fear > subject.Activity.GetValueOrDefault(PsychiatryBrainRegion.Fear))
                subject.Activity[PsychiatryBrainRegion.Fear] = fear;

            if (_timing.CurTime < subject.NextUiPush)
                continue;

            subject.NextUiPush = _timing.CurTime + TimeSpan.FromSeconds(0.1);
            Push(uid, subject);
        }
    }

    private void OnAfterInteract(Entity<EncephalographComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (ent.Comp.Oscilloscope && !HasComp<BodyComponent>(target))
            return;

        if (ConnectionError(target, ent.Comp) is { } error)
        {
            _popup.PopupEntity(Loc.GetString(error), args.User, args.User);
            args.Handled = true;
            return;
        }

        if (!_ui.HasUi(ent.Owner, EncephalographUiKey.Key))
            return;

        if (ent.Comp.ScanTarget is { } previous && previous != target)
            Detach(ent, previous);

        var subject = EnsureComp<EncephalographSubjectComponent>(target);
        foreach (var region in Enum.GetValues<PsychiatryBrainRegion>())
            subject.Activity.TryAdd(region, 0f);
        subject.Scanners.Add(ent.Owner);
        ent.Comp.ScanTarget = target;

        _ui.OpenUi(ent.Owner, EncephalographUiKey.Key, args.User);
        Push(target, subject);
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Items/Medical/healthscanner.ogg"), ent.Owner);
        args.Handled = true;
    }

    private void OnUiClosed(Entity<EncephalographComponent> ent, ref BoundUIClosedEvent args)
    {
        if (args.UiKey is not EncephalographUiKey.Key)
            return;
        if (_ui.IsUiOpen(ent.Owner, EncephalographUiKey.Key))
            return;
        if (ent.Comp.ScanTarget is not { } target)
            return;

        Detach(ent, target);
    }

    private void Detach(Entity<EncephalographComponent> scanner, EntityUid target)
    {
        scanner.Comp.ScanTarget = null;
        scanner.Comp.Readings.Clear();
        if (!TryComp<EncephalographSubjectComponent>(target, out var subject))
            return;

        if (subject.SignalSource == scanner.Owner)
            StopSignal(target, subject);

        subject.Scanners.Remove(scanner.Owner);
        if (subject.Scanners.Count == 0)
            RemComp<EncephalographSubjectComponent>(target);
    }

    private void OnMove(Entity<EncephalographSubjectComponent> ent, ref MoveEvent args)
    {
        if (!args.NewPosition.Position.Equals(args.OldPosition.Position))
            Pulse(ent, PsychiatryBrainRegion.Movement, 1f);
        else if (!args.NewRotation.Equals(args.OldRotation))
            Pulse(ent, PsychiatryBrainRegion.Vision, 0.7f);
    }

    private void OnDamaged(Entity<EncephalographSubjectComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased)
            return;
        if (IsSick(ent) || _mobState.IsCritical(ent))
            Pulse(ent, PsychiatryBrainRegion.Fear, 1f);
    }

    private void OnAttack(Entity<EncephalographSubjectComponent> ent, ref MeleeAttackEvent args)
    {
        Pulse(ent, PsychiatryBrainRegion.Arousal, 0.9f);
    }

    private void OnLook(Entity<EncephalographSubjectComponent> ent, ref BeforeInteractHandEvent args)
    {
        Pulse(ent, PsychiatryBrainRegion.Vision, 0.75f);
    }

    private void OnUse(Entity<EncephalographSubjectComponent> ent, ref UserInteractUsingEvent args)
    {
        Pulse(ent, PsychiatryBrainRegion.Vision, 0.8f);
    }

    private void OnBrainActivity(Entity<EncephalographSubjectComponent> ent, ref PsychiatryBrainActivityEvent args)
    {
        Pulse(ent, args.Region, args.Strength);
    }

    private void OnSpoke(EntitySpokeEvent args)
    {
        var localSpeech = !args.IsRadioSpeech && args.ObfuscatedMessage == null;
        if (localSpeech && TryComp<EncephalographSubjectComponent>(args.Source, out var speaker))
            speaker.PatientSpeech++;
        Pulse(args.Source, PsychiatryBrainRegion.Voice, 1f);
        Pulse(args.Source, PsychiatryBrainRegion.Hearing, 0.9f);

        var origin = _xform.GetWorldPosition(args.Source);
        var map = Transform(args.Source).MapID;
        var query = EntityQueryEnumerator<EncephalographSubjectComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var subject, out var xform))
        {
            if (uid == args.Source || xform.MapID != map)
                continue;
            if ((_xform.GetWorldPosition(xform) - origin).LengthSquared() > HearRange * HearRange)
                continue;
            Pulse(uid, PsychiatryBrainRegion.Hearing, 0.85f);
            if (!localSpeech)
                continue;
            foreach (var scanner in subject.Scanners)
            {
                if (TerminatingOrDeleted(scanner) || !_ui.IsUiOpen(scanner, EncephalographUiKey.Key, args.Source))
                    continue;
                subject.OperatorSpeech++;
                break;
            }
        }
    }

    private void Pulse(EntityUid uid, PsychiatryBrainRegion region, float strength)
    {
        if (!TryComp<EncephalographSubjectComponent>(uid, out var subject))
            return;

        subject.Activity.TryGetValue(region, out var current);
        var next = MathF.Max(current, Math.Clamp(strength, 0f, 1f));
        if (next <= current + 0.02f)
            return;

        subject.Activity[region] = next;
        subject.NextUiPush = TimeSpan.Zero;
    }

    private static void Decay(EncephalographSubjectComponent subject, float frameTime)
    {
        foreach (var region in Enum.GetValues<PsychiatryBrainRegion>())
        {
            subject.Activity.TryGetValue(region, out var value);
            if (value <= 0f)
                continue;

            var next = value * MathF.Exp(-2.4f * frameTime);
            if (next < 0.04f)
                next = 0f;
            subject.Activity[region] = next;
        }
    }

    private void OnStimulus(Entity<EncephalographSubjectComponent> ent, ref BrainStimulusEvent args)
    {
        Pulse(ent.Owner, (PsychiatryBrainRegion) args.Function, 1f);
    }

    internal void Sample(EntityUid uid, EncephalographBoundUserInterfaceState state)
    {
        if (_neurology.Tissue(uid) is not { } brain)
            return;

        state.Shape = brain.Shape;
        state.Positronic = brain.Shape == BrainShape.Processor;
        state.Coverage = 0;
        Array.Clear(state.Signals);
        state.Palette = brain.Palette;
        var head = CompOrNull<CranialComponent>(uid);
        state.Pressure = head?.Pressure ?? 0;
        state.Heat = 0;
        var contacts = CompOrNull<CorticalContactsComponent>(uid);
        state.Contacts = contacts?.Items.Values.ToArray() ?? [];
        var covered = BrainCovered(uid);
        state.Mesh = covered && !state.Positronic && WearsMesh(uid);
        state.Direct = covered && state.Positronic;
        var full = state.Mesh || state.Direct;
        var query = new BrainActivityQuery();
        RaiseLocalEvent(uid, ref query);
        var activity = state.Activity;
        state.Activity = new();
        var memoryPeak = TryComp<EncephalographSubjectComponent>(uid, out var subject) &&
                         _timing.CurTime < subject.MemoryPeakUntil;
        var now = _timing.CurTime.TotalSeconds;
        for (var i = 0; i < BrainMap.Count; i++)
        {
            var region = (PsychiatryBrainRegion) brain.Functions[i % BrainMap.Half];
            if (!full && !state.Contacts.Any(p => BrainMap.Locate(p, brain.Shape) == i))
                continue;
            state.Coverage |= BrainMap.Bit(i);
            if (state.Positronic)
                state.Heat = Math.Max(state.Heat, brain.Heat[i]);
            var level = activity.GetValueOrDefault(region);
            if ((query.Foci & BrainMap.Bit(i)) != 0 && (now + i * 0.6) % 7 < 1.15)
                level = Math.Max(level, full ? 0.58f * (1f - 0.65f * query.Response) : 0.98f);
            if (memoryPeak && region == PsychiatryBrainRegion.Memory && (query.Foci & BrainMap.Bit(i)) != 0)
                level = 1f;
            if (head != null && head.Probe >= 0 && head.Probe != i
                && brain.Functions[head.Probe % BrainMap.Half] == (BrainFunction) region)
                level *= 0.15f;
            var strength = 1f - brain.Damage[i] / (float) BrainMap.Destroyed;
            if ((brain.Hot & BrainMap.Bit(i)) != 0)
                strength *= 0.5f;
            state.Signals[i] = level * strength;
            state.Activity[region] = Math.Max(state.Activity.GetValueOrDefault(region), state.Signals[i]);
        }
    }

    private void Push(EntityUid target, EncephalographSubjectComponent subject)
    {
        var activity = new Dictionary<PsychiatryBrainRegion, float>(subject.Activity);
        var state = new EncephalographBoundUserInterfaceState(GetNetEntity(target), activity, false);
        state.OperatorSpeech = subject.OperatorSpeech;
        state.PatientSpeech = subject.PatientSpeech;
        Sample(target, state);
        if (state.Direct)
        {
            state.CanTransmit = subject.Signal == null && _timing.CurTime >= subject.NextSignal && CanReceive(target, subject);
            state.Signal = subject.Signal;
        }
        foreach (var scanner in subject.Scanners.ToArray())
        {
            if (TerminatingOrDeleted(scanner) || !TryComp<EncephalographComponent>(scanner, out var device))
            {
                subject.Scanners.Remove(scanner);
                continue;
            }

            if (state.Coverage == 0 || device.Oscilloscope != state.Positronic)
            {
                _ui.CloseUi(scanner, EncephalographUiKey.Key);
                continue;
            }

            if (!_ui.TryGetUiState<EncephalographBoundUserInterfaceState>(scanner, EncephalographUiKey.Key, out var current) ||
                !SameReadout(current, state))
            {
                current = state;
                _ui.SetUiState(scanner, EncephalographUiKey.Key, current);
            }

            Record(device, current, _timing.CurTime);
        }
        if (subject.Scanners.Count == 0)
            RemComp<EncephalographSubjectComponent>(target);
    }

    private static bool SameReadout(EncephalographBoundUserInterfaceState a, EncephalographBoundUserInterfaceState b)
    {
        if (a.Target != b.Target || a.Positronic != b.Positronic || a.Shape != b.Shape || a.Palette != b.Palette ||
            a.Pressure != b.Pressure || a.Heat != b.Heat || a.Coverage != b.Coverage || a.Mesh != b.Mesh ||
            a.Direct != b.Direct || a.Signal != b.Signal || a.CanTransmit != b.CanTransmit ||
            a.OperatorSpeech != b.OperatorSpeech || a.PatientSpeech != b.PatientSpeech ||
            !a.Signals.AsSpan().SequenceEqual(b.Signals) || !a.Contacts.AsSpan().SequenceEqual(b.Contacts) ||
            a.Activity.Count != b.Activity.Count)
            return false;

        foreach (var (region, level) in a.Activity)
        {
            if (!b.Activity.TryGetValue(region, out var other) || level != other)
                return false;
        }

        return true;
    }

    private bool BrainCovered(EntityUid uid)
    {
        return !TryComp<SurgerySiteComponent>(uid, out var site) || !_surgery.BrainUncovered(uid, site);
    }

    private bool WearsMesh(EntityUid uid)
    {
        return _inventory.TryGetSlotEntity(uid, "head", out var head) && HasComp<NeuroMeshComponent>(head);
    }

    internal string? ConnectionError(EntityUid target, EncephalographComponent device)
    {
        var shape = _neurology.Tissue(target)?.Shape;
        var cpu = shape == BrainShape.Processor;
        if (cpu != device.Oscilloscope)
            return cpu ? "neuro-needs-scope" : "neuro-no-port";
        if (shape == null)
            return "neuro-no-signal";
        if (BrainCovered(target))
            return cpu || WearsMesh(target) ? null : "psychiatry-enceph-no-mesh";
        if (TryComp<CorticalContactsComponent>(target, out var contacts) && contacts.Items.Count > 0)
            return null;

        return cpu ? "neuro-needs-clip" : "neuro-needs-electrode";
    }

    private bool DropIfFar(EntityUid patient, EncephalographSubjectComponent subject)
    {
        var map = Transform(patient).MapID;
        var pos = _xform.GetWorldPosition(patient);
        var scanners = new List<EntityUid>(subject.Scanners);
        foreach (var scanner in scanners)
        {
            if (TryComp(scanner, out TransformComponent? xform)
                && xform.MapID == map
                && (_xform.GetWorldPosition(scanner) - pos).LengthSquared() <= ScanRange * ScanRange)
                continue;

            _popup.PopupEntity(Loc.GetString("psychiatry-enceph-too-far"), scanner);
            _ui.CloseUi(scanner, EncephalographUiKey.Key);
        }

        return !HasComp<EncephalographSubjectComponent>(patient);
    }

    private bool IsSick(EntityUid uid)
    {
        return HasComp<SchizophreniaComponent>(uid);
    }

    private bool GhostNearby(EntityUid uid)
    {
        foreach (var other in _lookup.GetEntitiesInRange(uid, 8f))
        {
            if (other != uid && HasComp<GhostComponent>(other))
                return true;
        }

        return false;
    }

    private void OnUnrealSound(PsychiatryUnrealSoundEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } uid)
            return;
        if (!TryComp<SchizophreniaComponent>(uid, out var schizo) || schizo.Stage < SchizophreniaStage.Acute)
            return;

        var gap = TimeSpan.FromSeconds(_cfg.GetCVar(CCCCVars.PsychiatryUnrealSoundCooldownSec));
        if (_timing.CurTime < schizo.NextUnrealSound)
            return;

        schizo.NextUnrealSound = _timing.CurTime + gap;
        Pulse(uid, PsychiatryBrainRegion.Hearing, _cfg.GetCVar(CCCCVars.PsychiatryUnrealHearing));
        Pulse(uid, PsychiatryBrainRegion.Fear, _cfg.GetCVar(CCCCVars.PsychiatryUnrealFear));
    }

    private bool FearHeld(EntityUid uid)
    {
        if (IsSick(uid))
            return IsHealthBelowHalf(uid);

        return _mobState.IsCritical(uid);
    }

    private bool IsHealthBelowHalf(EntityUid uid)
    {
        if (!TryComp<DamageableComponent>(uid, out var damage))
            return false;
        return _thresholds.TryGetIncapPercentage(uid, damage.TotalDamage, out var percent)
               && percent != null
               && percent.Value >= 0.5f;
    }

    private void OnAnyMove(ref MoveEvent args)
    {
        if (args.NewPosition.Position.Equals(args.OldPosition.Position))
            return;

        var mover = args.Sender;
        var moverXform = args.Component;
        var pos = _xform.GetWorldPosition(moverXform);
        var flying = HasComp<ProjectileComponent>(mover) || HasComp<GhostComponent>(mover);
        var velocity = TryComp<PhysicsComponent>(mover, out var body) ? body.LinearVelocity : Vector2.Zero;

        var query = EntityQueryEnumerator<EncephalographSubjectComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (uid == mover || xform.MapID != moverXform.MapID)
                continue;

            var to = _xform.GetWorldPosition(xform) - pos;
            var dist2 = to.LengthSquared();
            if (dist2 > 25f || dist2 < 0.04f)
                continue;

            if (IsSick(uid))
                Pulse(uid, PsychiatryBrainRegion.Fear, 0.7f);
            if (!flying || velocity.LengthSquared() < 0.25f)
                continue;

            if (Vector2.Dot(Vector2.Normalize(velocity), Vector2.Normalize(to)) > 0.35f)
                Pulse(uid, PsychiatryBrainRegion.Arousal, 0.85f);
        }
    }
}
