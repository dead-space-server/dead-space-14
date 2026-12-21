// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;

namespace Content.Shared.DeadSpace.Genetics;

public static class CropCuisine
{
    private static readonly string[] Nutrients =
    [
        "", "Vitamin", "Nutriment", "Saline", "Water", "FrostOil", "CapsaicinOil", "Vitamin",
        "Sugar", "Charcoal", "Coffee", "Nutriment", "Vitamin", "JuiceBerry", "JuiceLemon",
        "MilkOat", "Protein", "Laughter", "CapsaicinOil", "CoconutWater",
        "Iron", "Sugar", "FrostOil", "Sugar", "BananaHonk",
    ];

    public static bool IsPulp(string reagent) => Identify(reagent, out _) ||
        reagent.StartsWith("VenusPulp", StringComparison.Ordinal);

    public static bool Identify(string reagent, out int line)
    {
        line = 0;
        return reagent.StartsWith("CropPulp", StringComparison.Ordinal) &&
            int.TryParse(reagent.AsSpan(8), out line) && line is > 0 and <= CropSurvey.Count;
    }

    public static void AddHarvest(Solution solution, GeneticCropComponent crop)
    {
        var volume = FixedPoint2.New(crop.Generation >= 3 ? 3 : 2);
        solution.MaxVolume += volume;
        if (crop.Secondary == 0)
            solution.AddReagent($"CropPulp{crop.Line}", volume);
        else
        {
            solution.AddReagent($"CropPulp{crop.Line}", volume / 2);
            solution.AddReagent($"CropPulp{crop.Secondary}", volume / 2);
        }
    }

    public static Solution Juice(Solution recipe, Solution pulp)
    {
        if (!pulp.Contents.Any(part => IsPulp(part.Reagent.Prototype)))
            return recipe;

        var result = new Solution(recipe);
        Collect(pulp, result);
        result.MaxVolume = FixedPoint2.Max(result.MaxVolume, result.Volume);
        return result;
    }

    public static void Collect(Solution source, Solution batch, int count = 1)
    {
        foreach (var portion in source.Contents)
        {
            if (IsPulp(portion.Reagent.Prototype))
                batch.AddReagent(portion.Reagent, portion.Quantity / Math.Max(1, count));
        }
    }

    public static int Digest(Solution bite, bool rotten)
    {
        if (!bite.Contents.Any(r => Identify(r.Reagent.Prototype, out _)))
            return 0;

        var lightSeconds = 0;
        foreach (var part in bite.Contents.ToArray())
        {
            if (!Identify(part.Reagent.Prototype, out var line))
                continue;
            var amount = bite.RemoveReagent(part);
            if (rotten)
                continue;
            if (line == 7)
                lightSeconds += (int) (amount.Float() * 360);
            bite.AddReagent(Nutrients[line], amount);
        }
        return lightSeconds;
    }
}
