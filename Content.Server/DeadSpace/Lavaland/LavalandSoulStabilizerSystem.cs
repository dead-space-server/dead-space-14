// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.DeadSpace.Surgery;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.Examine;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>
/// Stabilizing serum: injected into a legion core, it stops the core from decaying into an inert husk. The core
/// itself (<see cref="LavalandRegenerativeCoreComponent"/>), while it has not faded, heals all of someone's wounds.
/// </summary>
public sealed partial class LavalandSoulStabilizerSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private LimbRestorerSystem _restorer = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandSoulStabilizerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<LavalandStabilizableComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<LavalandRegenerativeCoreComponent, UseInHandEvent>(OnCoreUseInHand);
        SubscribeLocalEvent<LavalandRegenerativeCoreComponent, AfterInteractEvent>(OnCoreAfterInteract);
        SubscribeLocalEvent<LavalandRegenerativeCoreComponent, LavalandCoreHealActionEvent>(OnCoreAction);
        SubscribeLocalEvent<LavalandImplantableCoreComponent, UseInHandEvent>(OnImplantCoreUseInHand);
    }

    private void OnCoreUseInHand(Entity<LavalandRegenerativeCoreComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (TryHeal(ent.Comp, args.User, args.User))
            QueueDel(ent);
    }

    private void OnCoreAfterInteract(Entity<LavalandRegenerativeCoreComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<MobStateComponent>(target))
            return;

        args.Handled = true;
        if (TryHeal(ent.Comp, args.User, target))
            QueueDel(ent);
    }

    /// <summary>The special core, grown into the body: it heals its host and is not spent.</summary>
    private void OnCoreAction(Entity<LavalandRegenerativeCoreComponent> ent, ref LavalandCoreHealActionEvent args)
    {
        if (args.Handled || !TryComp<SubdermalImplantComponent>(ent, out var implant) || implant.ImplantedEntity is not { } host)
            return;

        args.Handled = TryHeal(ent.Comp, host, host);
    }

    private void OnImplantCoreUseInHand(Entity<LavalandImplantableCoreComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (HasCoreImplant(args.User))
        {
            _popup.PopupEntity(Loc.GetString("lavaland-implant-core-already"), args.User, args.User);
            return;
        }

        if (_implants.AddImplant(args.User, ent.Comp.Implant) == null)
            return;

        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg"), args.User);
        _popup.PopupEntity(Loc.GetString("lavaland-implant-core-done"), args.User, args.User, PopupType.Medium);
        QueueDel(ent);
    }

    private bool HasCoreImplant(EntityUid user)
    {
        if (!TryComp<ImplantedComponent>(user, out var implanted))
            return false;

        foreach (var implant in implanted.ImplantContainer.ContainedEntities)
        {
            if (HasComp<LavalandRegenerativeCoreComponent>(implant))
                return true;
        }

        return false;
    }

    /// <summary>The core's power closes the wounds at once, inner ones too; the dead it does not bring back.</summary>
    public bool TryHeal(LavalandRegenerativeCoreComponent core, EntityUid user, EntityUid target)
    {
        if (!TryComp<MobStateComponent>(target, out var mob) || _mobState.IsDead(target, mob))
        {
            _popup.PopupEntity(Loc.GetString("lavaland-regenerative-core-dead"), target, user);
            return false;
        }

        if (core.HealGroups is { } groups)
        {
            foreach (var (group, amount) in groups)
                _damageable.HealEvenly(target, -amount, group, user);
        }
        else
            _damageable.ClearAllDamage(target);
        // With a set amount to heal, the limbs must not hand back the rest of the damage they remember.
        _restorer.Restore(target, core.HealLimbs, keepLedger: core.HealGroups != null);
        _bloodstream.TryModifyBleedAmount(target, -1000f);
        _audio.PlayPvs(core.HealSound, target);
        if (user == target)
            _popup.PopupEntity(Loc.GetString("lavaland-regenerative-core-self"), target, user, PopupType.Medium);
        else
            _popup.PopupEntity(Loc.GetString("lavaland-regenerative-core-other", ("target", target)), target, PopupType.Medium);
        return true;
    }

    private void OnAfterInteract(Entity<LavalandSoulStabilizerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        args.Handled = true;
        if (!TryComp<LavalandStabilizableComponent>(target, out var stabilizable))
        {
            _popup.PopupEntity(Loc.GetString("lavaland-stabilizer-invalid"), target, args.User);
            return;
        }

        if (stabilizable.Stabilized)
        {
            _popup.PopupEntity(Loc.GetString("lavaland-stabilizer-already"), target, args.User);
            return;
        }

        RemComp<PerishableComponent>(target);
        RemComp<RotIntoComponent>(target);
        stabilizable.Stabilized = true;
        _popup.PopupEntity(Loc.GetString("lavaland-stabilizer-success"), target, args.User);
        QueueDel(ent);
    }

    private void OnExamine(Entity<LavalandStabilizableComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.Stabilized
            ? "lavaland-stabilizer-examine-stable"
            : "lavaland-stabilizer-examine-decaying"));
    }
}
