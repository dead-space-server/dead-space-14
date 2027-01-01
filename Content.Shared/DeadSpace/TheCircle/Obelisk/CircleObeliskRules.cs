// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.TheCircle.Obelisk;

/// <summary>What the server decides by and the interface shows.</summary>
public static class CircleObeliskRules
{
    public static bool IsOpen(
        ProtoId<CircleObeliskRecipePrototype>? requires,
        IReadOnlySet<ProtoId<CircleObeliskRecipePrototype>> made)
    {
        return requires is not { } required || made.Contains(required);
    }

    /// <summary>How many more times the recipe can be ordered. Null if it has no limit.</summary>
    public static int? Left(
        CircleObeliskRecipePrototype recipe,
        IReadOnlyDictionary<ProtoId<CircleObeliskRecipePrototype>, int> ordered)
    {
        return recipe.Limit is { } limit ? Math.Max(0, limit - ordered.GetValueOrDefault(recipe.ID)) : null;
    }

    /// <summary>Takes the whole price or nothing.</summary>
    public static bool TryPay(
        Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> stored,
        Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> cost)
    {
        if (Gathered(stored, cost) < 1f)
            return false;

        foreach (var (resource, amount) in cost)
        {
            if (amount > 0)
                stored[resource] -= amount;
        }

        return true;
    }

    /// <summary>Which part of the price is there, from 0 to exactly 1 when all of it is.</summary>
    public static float Gathered(
        Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> stored,
        Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> cost)
    {
        var have = 0;
        var need = 0;
        var share = 0f;
        foreach (var (resource, amount) in cost)
        {
            if (amount <= 0)
                continue;

            need++;
            var got = stored.GetValueOrDefault(resource);
            if (got >= amount)
                have++;

            share += Math.Clamp((float) got / amount, 0f, 1f);
        }

        // Compared as whole numbers: the sum of shares may come out a little off.
        return have == need ? 1f : Math.Min(share / need, 0.99f);
    }
}
