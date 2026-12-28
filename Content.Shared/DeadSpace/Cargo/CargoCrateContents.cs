// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Cargo;

/// <summary>
/// A fixed part of a supply crate's contents whose amount can be changed in an order.
/// </summary>
/// <param name="Amount">How many come by default.</param>
/// <param name="Max">The most that can be ordered.</param>
/// <param name="Discount">Taken off the cost for each one less than the default.</param>
/// <param name="ExtraPrice">Added to the cost for each one over the default.</param>
[Serializable, NetSerializable]
public readonly record struct CargoCrateLine(EntProtoId Id, int Amount, int Max, double Discount, int ExtraPrice)
{
    /// <summary>
    /// How the cost of the crate changes with this many instead of the default.
    /// </summary>
    public int CostChange(int amount)
    {
        return amount > Amount
            ? (amount - Amount) * ExtraPrice
            : -(int) Math.Floor((Amount - amount) * Discount);
    }
}

/// <summary>
/// How many more (or less, if negative) of an entity an ordered crate has than by default.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct CargoCrateChange(EntProtoId Id, int Delta);

/// <summary>
/// Asks the server for the lines of a product's crate.
/// </summary>
[Serializable, NetSerializable]
public sealed class CargoConsoleCrateContentsRequestMessage(string productId) : BoundUserInterfaceMessage
{
    public readonly string ProductId = productId;
}

/// <summary>
/// The lines of a product's crate. Empty when the crate can't be changed.
/// </summary>
[Serializable, NetSerializable]
public sealed class CargoConsoleCrateContentsMessage(string productId, List<CargoCrateLine> lines, int maxItems) : BoundUserInterfaceMessage
{
    public readonly string ProductId = productId;
    public readonly List<CargoCrateLine> Lines = lines;

    /// <summary>
    /// The most items all lines can have together.
    /// </summary>
    public readonly int MaxItems = maxItems;
}
