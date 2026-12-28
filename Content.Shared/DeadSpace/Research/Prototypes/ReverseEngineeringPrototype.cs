// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Research.Prototypes;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Research.Prototypes;

/// <summary>Что даёт предмет на стенде обратной разработки. Подходит по списку прототипов или по фильтру.</summary>
[Prototype]
public sealed partial class ReverseEngineeringPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>Конкретные предметы. Проверяются раньше любых фильтров.</summary>
    [DataField]
    public HashSet<EntProtoId> Items = new();

    [DataField(serverOnly: true)]
    public EntityWhitelist? Whitelist;

    /// <summary>Скрытая технология, которая появится в древе после изучения.</summary>
    [DataField]
    public ProtoId<TechnologyPrototype>? Technology;

    /// <summary>Данные за изучение. Каждый вид предмета изучается один раз за раунд.</summary>
    [DataField]
    public Dictionary<ProtoId<ResearchFieldPrototype>, int> Data = new();

    /// <summary>Что останется, если предмет разобрать.</summary>
    [DataField]
    public Dictionary<EntProtoId, int> Parts = new();
}
