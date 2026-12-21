// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Cargo.Prototypes;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Mobs.Components;

namespace Content.Server.Cargo.Systems;

/// <summary>
/// Bounty entries that ask for a reagent by the unit, or for an entity of a given prototype.
/// </summary>
public sealed partial class CargoSystem
{
    [Dependency] private SharedSolutionContainerSystem _bountySolutions = default!;

    private bool IsBountyPrototype(EntityUid entity, CargoBountyItemEntry entry)
    {
        if (entry.Prototypes is not { Count: > 0 } prototypes)
            return true;

        return MetaData(entity).EntityPrototype is { } proto && prototypes.Contains(proto.ID);
    }

    /// <summary>Whole units of the entry's reagent in all the solutions of the entity.</summary>
    private int BountyReagentUnits(EntityUid entity, CargoBountyItemEntry entry)
    {
        // The venom in a live spider's glands is not a delivery.
        if (HasComp<MobStateComponent>(entity))
            return 0;

        if (entry.Reagent is not { } reagent || !TryComp<SolutionContainerManagerComponent>(entity, out var manager))
            return 0;

        var total = 0f;
        foreach (var (_, solution) in _bountySolutions.EnumerateSolutions((entity, manager)))
        {
            total += solution.Comp.Solution.GetTotalPrototypeQuantity(reagent).Float();
        }

        return (int) total;
    }
}
