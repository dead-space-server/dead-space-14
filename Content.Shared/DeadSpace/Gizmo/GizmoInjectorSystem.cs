// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;

namespace Content.Shared.Chemistry.EntitySystems;

public sealed partial class InjectorSystem
{
    public bool TryGizmoInjection(Entity<InjectorComponent> injector, EntityUid user, EntityUid target, FixedPoint2 amount)
    {
        if (amount <= 0 || injector.Comp.ActiveModeProtoId.Id != "HyposprayInjectMode" ||
            _useDelay.IsDelayed(injector.Owner) ||
            !_solutionContainer.ResolveSolution(injector.Owner, injector.Comp.SolutionName, ref injector.Comp.Solution, out var stock) ||
            stock.Volume < amount)
            return false;

        var bloodstream = HasComp<BloodstreamComponent>(target);
        if (!_solutionContainer.TryGetInjectableSolution(target, out _, out var destination) &&
            (bloodstream || !_solutionContainer.TryGetRefillableSolution(target, out _, out destination)))
            return false;
        if (destination.AvailableVolume < amount || bloodstream && injector.Comp.IgnoreMobs)
            return false;

        injector.Comp.CurrentTransferAmount = amount;
        Dirty(injector);
        if (bloodstream)
        {
            if (!GetMobsDoAfterTime(injector, user, target, out var delay, out var dose) ||
                delay != TimeSpan.Zero || dose != amount || IsInjectBlockedBeforeDoAfter(injector, user, target))
                return false;
        }
        else if (!GetContainerDoAfterTime(injector, user, target, out var containerDelay) || containerDelay != TimeSpan.Zero)
            return false;

        var before = stock.Volume;
        return TryUseInjector(injector, user, target) && before - stock.Volume == amount;
    }
}
