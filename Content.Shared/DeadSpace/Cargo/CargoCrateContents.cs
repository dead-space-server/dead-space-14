// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Cargo;

/// <summary>
/// A fixed part of a supply crate's contents that can be left out of an order, and how much it takes off the cost.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct CargoCrateLine(EntProtoId Id, int Amount, int Discount);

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
public sealed class CargoConsoleCrateContentsMessage(string productId, List<CargoCrateLine> lines) : BoundUserInterfaceMessage
{
    public readonly string ProductId = productId;
    public readonly List<CargoCrateLine> Lines = lines;
}
