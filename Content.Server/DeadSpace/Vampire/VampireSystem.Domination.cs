// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private SharedMoverController _mover = default!;

    private bool BeginDomination(Entity<VampireComponent> caster, EntityUid target, VampireInvocation spell, TimeSpan duration)
    {
        if (caster.Comp.DominatedTarget != null || HasComp<VampireComponent>(target) ||
            (spell.Effect != VampireEffect.Lure && !HasComp<ActorComponent>(target)) ||
            !HasComp<InputMoverComponent>(target) ||
            HasComp<RelayInputMoverComponent>(caster) || HasComp<RelayInputMoverComponent>(target) ||
            HasComp<MovementRelayTargetComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("vampire-domination-invalid"), caster, caster);
            return false;
        }

        if (spell.Effect == VampireEffect.Lure && !IsInShadow(Transform(caster).Coordinates))
        {
            _popup.PopupEntity(Loc.GetString("vampire-needs-shadow"), caster, caster);
            return false;
        }

        caster.Comp.DominatedTarget = target;
        caster.Comp.DominationViaFamiliar = spell.Effect == VampireEffect.FamiliarPuppet;
        caster.Comp.DominationEnds = _timing.CurTime + duration;
        EnsureComp<VampireDominatedComponent>(target);
        _mover.SetRelay(caster, target);
        _popup.PopupEntity(Loc.GetString("vampire-domination-victim"), target, target);
        _popup.PopupEntity(Loc.GetString("vampire-domination-caster"), caster, caster);
        return true;
    }

    private void UpdateDomination(Entity<VampireComponent> caster)
    {
        if (caster.Comp.DominatedTarget is { } target &&
            (!HasComp<MovementRelayTargetComponent>(target) || _timing.CurTime >= caster.Comp.DominationEnds || !_mobs.IsAlive(caster) || !_mobs.IsAlive(target) ||
             (caster.Comp.DominationViaFamiliar
                 ? !CanCastThroughFamiliar(caster, target, 8f)
                 : !_interaction.InRangeUnobstructed(caster.Owner, target, range: 10f))))
            EndDomination(caster);
    }

    private void EndDomination(Entity<VampireComponent> caster)
    {
        if (caster.Comp.DominatedTarget is not { } target)
            return;

        caster.Comp.DominatedTarget = null;
        if (!TerminatingOrDeleted(target))
            RemComp<VampireDominatedComponent>(target);

        if (!TerminatingOrDeleted(caster) && TryComp<RelayInputMoverComponent>(caster, out var relay) && relay.RelayEntity == target)
            RemComp(caster, relay);
    }
}
