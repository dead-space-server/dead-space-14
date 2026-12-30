using Robust.Shared.Serialization;

namespace Content.Shared.Research;

[Serializable, NetSerializable]
public enum DiskConsoleUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class DiskConsoleBoundUserInterfaceState : BoundUserInterfaceState
{
    public bool CanPrint;
    public int PointCost;
    public int ServerPoints;
    public bool UsesData; // DS14

    public DiskConsoleBoundUserInterfaceState(int serverPoints, int pointCost, bool canPrint)
    {
        CanPrint = canPrint;
        PointCost = pointCost;
        ServerPoints = serverPoints;
    }
}

[Serializable, NetSerializable]
public sealed class DiskConsolePrintDiskMessage : BoundUserInterfaceMessage
{

}

//DS14-start
[Serializable, NetSerializable]
public sealed class DiskConsolePrintResearchDiskMessage : BoundUserInterfaceMessage
{
    public int Amount;

    public DiskConsolePrintResearchDiskMessage(int amount)
    {
        Amount = amount;
    }
}
//DS14-end
