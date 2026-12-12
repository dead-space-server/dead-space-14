using Content.Shared.Whitelist;

namespace Content.Server.DeadSpace.Tracker;

[RegisterComponent]
public sealed partial class TrackerComponent : Component
{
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
    public TimeSpan UpdateRate = TimeSpan.FromSeconds(5);
}