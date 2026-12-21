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
    public List<int>? RemovedLines; // DS14: indices of crate lines left out

    public CargoConsoleAddOrderMessage(string requester, string reason, string cargoProductId, int amount, List<int>? removedLines = null) // DS14
    {
        RemovedLines = removedLines; // DS14
        Requester = requester;
        Reason = reason;
        CargoProductId = cargoProductId;
        Amount = amount;
    }
}
