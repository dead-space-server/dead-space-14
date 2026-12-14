using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DeadSpace.Medical.BloodPacks;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;

namespace Content.Shared.Chemistry.EntitySystems;

public sealed partial class InjectorSystem
{
    [Dependency] private SharedHandsSystem _bloodPackHands = default!;
    [Dependency] private SharedStackSystem _bloodPackStacks = default!;

    private static readonly ProtoId<ReagentPrototype> DonorBlood = "DonorBlood";

    private bool TryDrawFromBloodPack(
        Entity<InjectorComponent> injector,
        EntityUid user,
        Entity<DrawableBloodPackStackComponent> pack)
    {
        if (!_solutionContainer.ResolveSolution(injector.Owner, injector.Comp.SolutionName, ref injector.Comp.Solution, out var solution)
            || solution.AvailableVolume <= 0
            || injector.Comp.CurrentTransferAmount <= 0
            || injector.Comp.ReagentWhitelist is { } whitelist && !whitelist.Contains(DonorBlood)
            || !TryComp<StackComponent>(pack, out var stack)
            || stack.Count <= 0)
            return false;

        var openedPack = PredictedSpawnNextToOrDrop(pack.Comp.OpenedPack, pack);
        if (!_solutionContainer.TryGetDrawableSolution(openedPack, out var drawable, out var contents)
            || contents.Volume <= 0
            || !_bloodPackStacks.TryUse((pack.Owner, stack), 1))
        {
            PredictedQueueDel(openedPack);
            return false;
        }

        if (!TryDraw(injector, user, openedPack, drawable.Value))
            return false;

        if (contents.Volume > 0 && _bloodPackHands.IsHolding(user, pack.Owner, out var hand))
            _bloodPackHands.TryForcePickup(user, openedPack, hand, animate: false);

        return true;
    }
}
