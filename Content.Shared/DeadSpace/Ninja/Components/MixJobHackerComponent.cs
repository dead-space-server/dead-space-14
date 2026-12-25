using Content.Shared.Access;
using Content.Shared.DoAfter;
using Content.Shared.Roles;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Ninja.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class MixJobHackerComponent : Component
{
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan Delay = TimeSpan.FromSeconds(20);

    [DataField]
    public LocId Announcement = "ninja-station-records-hack-announcement";

    [DataField]
    public EntProtoId ComputerStationRecordsPrototype = "ComputerStationRecords";

    [DataField]
    public EntProtoId SparksEffectPrototype = "EffectSparks";

    [DataField]
    public LocId? HalfwayPopup;

    [DataField]
    public List<ProtoId<JobPrototype>> WhitelistJobs = new();

    [DataField]
    public List<ProtoId<AccessLevelPrototype>> WhitelistAccesses = new();

    [DataField]
    public float ChangeAccessProb = 0.5f;

    [DataField]
    public EntProtoId MixJobHackerObjective = "MixJibsObjective";

    public DoAfterId? ActiveDoAfter;

    public byte TriggeredStages;
}
