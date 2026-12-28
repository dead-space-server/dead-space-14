// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DoAfter;
using Content.Server.Popups;
using Content.Shared.Body.Components;
using Content.Shared.Changeling.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.DoAfter;
using Content.Server.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using NewStatusEffectsSystem = Content.Shared.StatusEffectNew.StatusEffectsSystem;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Jittering;
using Content.Shared.Mobs.Components;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.PowerCell;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Psychiatry;

public sealed partial class PsychiatryTreatmentSystem : EntitySystem
{
    [Dependency] private NeurologySystem _neurology = default!;
    [Dependency] private BlindableSystem _blinding = default!;
    [Dependency] private NewStatusEffectsSystem _newStatus = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DoAfterSystem _doAfter = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private PsychiatrySystem _psychiatry = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FirmwarePatchComponent, AfterInteractEvent>(OnFirmwareInteract);
        SubscribeLocalEvent<FirmwarePatchComponent, FirmwarePatchDoAfterEvent>(OnFirmwareDoAfter);
        SubscribeLocalEvent<HardResetProbeComponent, AfterInteractEvent>(OnHardResetInteract);
        SubscribeLocalEvent<HardResetProbeComponent, HardResetDoAfterEvent>(OnHardResetDoAfter);
        SubscribeLocalEvent<CascadeSpikeComponent, AfterInteractEvent>(OnCascadeInteract);
        SubscribeLocalEvent<CascadeSpikeComponent, CascadeSpikeDoAfterEvent>(OnCascadeDoAfter);
        SubscribeLocalEvent<AdminCurePatchComponent, AfterInteractEvent>(OnAdminPatchInteract);
        SubscribeLocalEvent<AdminCurePatchComponent, AdminCurePatchDoAfterEvent>(OnAdminPatchDoAfter);
        SubscribeLocalEvent<RegenerativeStasisExitedEvent>(OnStasisExited);
    }

    private static readonly EntProtoId DeafEffect = "StatusEffectDeaf";
    private static readonly EntProtoId MutedEffect = "StatusEffectMuted";

    private void ApplySensoryFault(EntityUid target)
    {
        switch (_random.Next(3))
        {
            case 0:
                DamageOptics(target);
                break;
            case 1:
                ApplyDeaf(target);
                break;
            default:
                ApplyMute(target);
                break;
        }

        _popup.PopupEntity(Loc.GetString("psychiatry-sensory-fault"), target, PopupType.LargeCaution);
    }

    internal void DamageOptics(EntityUid target)
    {
        if (_neurology.Tissue(target) is not { Shape: BrainShape.Processor } brain)
            return;

        var index = Array.IndexOf(brain.Functions, BrainFunction.Vision);
        if (index < 0)
            return;

        _neurology.Injure(brain, index, 2);
        _neurology.Refresh(target, EnsureComp<CranialComponent>(target), brain);
        var changed = new ProcessorFaultChangedEvent();
        RaiseLocalEvent(target, ref changed);
    }

    private void ApplyDeaf(EntityUid target)
    {
        _newStatus.TrySetStatusEffectDuration(target, DeafEffect);
    }

    private void ApplyMute(EntityUid target)
    {
        _newStatus.TrySetStatusEffectDuration(target, MutedEffect);
    }

    private void OnStasisExited(ref RegenerativeStasisExitedEvent args)
    {
        _psychiatry.ClearIllness(args.Target, "stasis");
        _newStatus.TryRemoveStatusEffect(args.Target, DeafEffect);
        _newStatus.TryRemoveStatusEffect(args.Target, MutedEffect);

        if (!TryComp<BlindableComponent>(args.Target, out var blindable) || blindable.EyeDamage <= 0)
            return;

        _blinding.AdjustEyeDamage((args.Target, blindable), -blindable.EyeDamage);
    }

    private bool RefuseUnlessPositronic(EntityUid user, EntityUid target, bool requireIllness, out SchizophreniaComponent? illness)
    {
        illness = null;
        if (target == user)
        {
            _popup.PopupEntity(Loc.GetString("psychiatry-no-self"), user, user);
            return true;
        }

        if (!_psychiatry.IsPositronic(target))
        {
            if (HasComp<MobStateComponent>(target) || HasComp<BodyComponent>(target))
                _popup.PopupEntity(Loc.GetString("psychiatry-cyber-organic"), user, user);
            return true;
        }

        if (!requireIllness)
            return false;

        if (!TryComp(target, out illness) || illness.Kind != PsychiatryIllnessKind.Cyberpsychosis)
        {
            _popup.PopupEntity(Loc.GetString("psychiatry-cyber-none"), user, user);
            return true;
        }

        return false;
    }

    private bool StartToolDoAfter(EntityUid tool, EntityUid user, EntityUid target, float seconds, DoAfterEvent ev)
    {
        var args = new DoAfterArgs(EntityManager, user, seconds, ev, tool, target: target, used: tool)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DistanceThreshold = 1.5f,
        };
        return _doAfter.TryStartDoAfter(args);
    }

    private void OnFirmwareInteract(Entity<FirmwarePatchComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;
        if (RefuseUnlessPositronic(args.User, target, true, out var illness))
            return;
        if (illness!.Stage != SchizophreniaStage.Latent)
        {
            _popup.PopupEntity(Loc.GetString("psychiatry-patch-latent"), args.User, args.User);
            return;
        }

        if (StartToolDoAfter(ent, args.User, target, ent.Comp.Delay, new FirmwarePatchDoAfterEvent()))
            args.Handled = true;
    }

    private void OnFirmwareDoAfter(Entity<FirmwarePatchComponent> ent, ref FirmwarePatchDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;
        args.Handled = true;
        if (RefuseUnlessPositronic(args.User, target, true, out var illness) || illness!.Stage != SchizophreniaStage.Latent)
            return;

        _psychiatry.AdjustStage(target, -1, "firmware-patch");
        QueueDel(ent.Owner);
    }

    private void OnHardResetInteract(Entity<HardResetProbeComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!_toggle.IsActivated(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("psychiatry-probe-not-on"), ent.Owner, args.User);
            return;
        }

        if (target == args.User)
        {
            _popup.PopupEntity(Loc.GetString("psychiatry-no-self"), args.User, args.User);
            return;
        }

        if (RefuseUnlessPositronic(args.User, target, false, out _))
            return;

        if (!_powerCell.HasActivatableCharge(ent.Owner, user: args.User))
            return;

        const int steps = 4;
        var totalSeconds = _random.NextFloat(ent.Comp.DoAfterMinSeconds, ent.Comp.DoAfterMaxSeconds);
        var hit = ent.Comp.ShockDamage / steps;
        var name = Identity.Name(target, EntityManager);
        _popup.PopupEntity(Loc.GetString("psychiatry-probe-target", ("target", name)), ent.Owner, args.User);
        ent.Comp.Progress = 0;
        ent.Comp.ProgressSteps = steps;
        ent.Comp.ProgressHit = hit;
        if (StartProbeStep(ent, args.User, target, 0, steps, totalSeconds / steps, hit))
            args.Handled = true;
    }

    private bool StartProbeStep(
        Entity<HardResetProbeComponent> tool,
        EntityUid user,
        EntityUid target,
        int step,
        int steps,
        float stepSeconds,
        float hitDamage)
    {
        var ev = new HardResetDoAfterEvent
        {
            Step = step,
            Steps = steps,
            StepSeconds = stepSeconds,
            HitDamage = hitDamage,
        };
        var doAfter = new DoAfterArgs(EntityManager, user, stepSeconds, ev, tool, target: target, used: tool)
        {
            BreakOnMove = false,
            BreakOnDamage = false,
            NeedHand = true,
            DistanceThreshold = 1.5f,
        };
        return _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnHardResetDoAfter(Entity<HardResetProbeComponent> ent, ref HardResetDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;
        args.Handled = true;

        if (!_toggle.IsActivated(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("psychiatry-probe-not-on"), ent.Owner, args.User);
            return;
        }

        if (ent.Comp.Progress == 0 && !_powerCell.TryUseActivatableCharge(ent.Owner, user: args.User))
            return;

        ent.Comp.Progress++;
        var shock = new DamageSpecifier();
        shock.DamageDict["Shock"] = FixedPoint2.New(ent.Comp.ProgressHit);
        _damageable.TryChangeDamage(target, shock, origin: args.User);
        _jitter.DoJitter(target, TimeSpan.FromSeconds(0.8), refresh: true, amplitude: 16f, frequency: 8f);
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Items/Defib/defib_zap.ogg"), target);

        var finished = ent.Comp.Progress >= ent.Comp.ProgressSteps;
        if (finished)
        {
            ent.Comp.Progress = 0;
            if (TryComp(target, out SchizophreniaComponent? illness)
                && illness.Kind == PsychiatryIllnessKind.Cyberpsychosis)
            {
                _psychiatry.AdjustStage(target, -(int) SchizophreniaStage.Acute, "hard-reset");
                _psychiatry.HoldOnset(target);
                if (_random.Prob(_cfg.GetCVar(CCCCVars.PsychiatryShockFaultChance)))
                    ApplySensoryFault(target);
                _popup.PopupEntity(Loc.GetString("psychiatry-probe-done"), args.User, args.User, PopupType.Medium);
            }
            else
            {
                _popup.PopupEntity(Loc.GetString("psychiatry-probe-zapped"), args.User, args.User, PopupType.Medium);
            }
        }
        else
        {
            StartProbeStep(ent, args.User, target, ent.Comp.Progress, ent.Comp.ProgressSteps, args.StepSeconds, ent.Comp.ProgressHit);
        }

        if (finished && !_powerCell.HasActivatableCharge(ent.Owner))
            _toggle.TryDeactivate(ent.Owner);
    }

    private void OnCascadeInteract(Entity<CascadeSpikeComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;
        if (RefuseUnlessPositronic(args.User, target, false, out _))
            return;
        if (StartToolDoAfter(ent, args.User, target, ent.Comp.Delay, new CascadeSpikeDoAfterEvent()))
            args.Handled = true;
    }

    private void OnCascadeDoAfter(Entity<CascadeSpikeComponent> ent, ref CascadeSpikeDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;
        args.Handled = true;
        if (RefuseUnlessPositronic(args.User, target, false, out _))
            return;

        _psychiatry.TryApplyCyber(target, SchizophreniaStage.Latent, "cascade-spike", ignoreCooldown: true, forced: true);
        QueueDel(ent.Owner);
    }

    private void OnAdminPatchInteract(Entity<AdminCurePatchComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;
        if (RefuseUnlessPositronic(args.User, target, true, out _))
            return;
        if (StartToolDoAfter(ent, args.User, target, ent.Comp.Delay, new AdminCurePatchDoAfterEvent()))
            args.Handled = true;
    }

    private void OnAdminPatchDoAfter(Entity<AdminCurePatchComponent> ent, ref AdminCurePatchDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;
        args.Handled = true;
        if (RefuseUnlessPositronic(args.User, target, true, out _))
            return;

        _psychiatry.ClearIllness(target, "admin-patch");
        _popup.PopupEntity(Loc.GetString("psychiatry-admin-cured"), target, args.User);
        QueueDel(ent.Owner);
    }
}
