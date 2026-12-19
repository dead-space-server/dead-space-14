using Content.Shared.Whitelist;
using Content.Shared.Inventory;

namespace Content.Server.DeadSpace.Tracker;

[RegisterComponent]
public sealed partial class TrackerComponent : Component
{

    [DataField]
    public string TargetSlotId = "jumpsuit";

    [DataField]
    public bool NameSet = false;

    public const string TrackerSlotId = "Tracker";

    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;
    public string? ConnectedServer;

    [DataField]
    public string Name = "";
    public TimeSpan NextUpdate = TimeSpan.Zero;

    [DataField]
    public TimeSpan UpdateRate = TimeSpan.FromSeconds(3);
}