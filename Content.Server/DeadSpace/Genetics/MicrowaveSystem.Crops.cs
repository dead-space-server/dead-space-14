// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Chemistry.Components;
using Content.Shared.Nutrition.Components;

namespace Content.Server.Kitchen.EntitySystems;

public sealed partial class MicrowaveSystem
{
    [Dependency] private Content.Shared.Atmos.Rotting.SharedRottingSystem _cropRot = default!;

    private string? FoodIngredient(EntityUid item)
    {
        var id = MetaData(item).EntityPrototype?.ID;
        return id == "VenusFruit" ? "FoodTomato" : id;
    }

    internal void TransferCropPulp(EntityUid meal, Solution pulp)
    {
        if (pulp.Volume <= 0 || !TryComp<EdibleComponent>(meal, out var edible) ||
            !_solutionContainer.TryGetSolution(meal, edible.Solution, out var entity, out var food))
            return;

        var incoming = pulp.SplitSolution(Content.Shared.FixedPoint.FixedPoint2.Min(6, pulp.Volume));
        if (incoming.Contents.Any(part => part.Reagent.Prototype.StartsWith("VenusPulp", StringComparison.Ordinal)))
            EnsureComp<Content.Server.DeadSpace.Venus.VenusMealComponent>(meal);
        food.MaxVolume += incoming.Volume;
        _solutionContainer.TryAddSolution(entity.Value, incoming);
    }
}
