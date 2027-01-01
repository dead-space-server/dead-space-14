// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Dataset;
using Robust.Shared.GameStates;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Necromorphs.Unitology.Components;

/// <summary>
/// Used for marking regular unitologs as well as storing icon prototypes so you can see fellow unitologs.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedUnitologySystem))]
public sealed partial class UnitologyHeadComponent : Component
{
    [DataField]
    public EntProtoId ActionSelectTargetRecruitment = "ActionSelectTargetRecruitment";

    [DataField]
    public EntityUid? ActionSelectTargetRecruitmentEntity;

    [DataField]
    public EntProtoId ActionUnitologyHead = "ActionUnitologyHead";

    [DataField]
    public EntityUid? ActionUnitologyHeadEntity;

    [DataField]
    public EntProtoId ActionOrderToSlave = "ActionOrderToSlave";

    [DataField]
    public EntityUid? ActionOrderToSlaveEntity;

    [DataField]
    public EntProtoId ActionSummonObelisk = "ActionSummonUnitologyObelisk";

    [DataField]
    public EntityUid? ActionSummonObeliskEntity;

    /// <summary>The rite does not end sooner, however fast its words are typed.</summary>
    [DataField]
    public TimeSpan RiteMinDuration = TimeSpan.FromSeconds(5);

    /// <summary>The rite fails if its words are not typed in this time.</summary>
    [DataField]
    public TimeSpan RiteTimeout = TimeSpan.FromSeconds(120);

    [DataField]
    public int NumberOfCandles = 3;

    [DataField]
    public ProtoId<FactionIconPrototype> StatusIcon { get; set; } = "UnitologyHeadFaction";

    /// <summary>The words of the rite, one of them is picked each time.</summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype> RitePhrases = "UnitologyRitePhrases";

    public override bool SessionSpecific => true;
}
