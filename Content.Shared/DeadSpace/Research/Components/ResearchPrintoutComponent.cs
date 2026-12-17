// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Research.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ResearchPrintoutComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<TechnologyPrototype>? Tech;

    /// <summary>Поле, напечатанное в отчёте.</summary>
    [DataField, AutoNetworkedField]
    public MosaicBoard? Board;

    /// <summary>Области, расставленные учёными. Начальных узлов здесь нет.</summary>
    [DataField, AutoNetworkedField]
    public Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>> Placement = new();

    /// <summary>Матрица решена, технология изучена.</summary>
    [DataField, AutoNetworkedField]
    public bool Fixed;
}
