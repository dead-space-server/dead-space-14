using Robust.Shared.Serialization;

namespace Content.Shared.Cargo.Events;

/// <summary>
///     Add order to database.
/// </summary>
[Serializable, NetSerializable]
public sealed class CargoConsoleAddOrderMessage : BoundUserInterfaceMessage
{
    public string Requester;
    public string Reason;
    public string CargoProductId;
    public int Amount;
    public List<int>? CrateAmounts; // DS14: ordered amount of every crate line, null for the default

    public CargoConsoleAddOrderMessage(string requester, string reason, string cargoProductId, int amount, List<int>? crateAmounts = null) // DS14
    {
        CrateAmounts = crateAmounts; // DS14
        Requester = requester;
        Reason = reason;
        CargoProductId = cargoProductId;
        Amount = amount;
    }
}
