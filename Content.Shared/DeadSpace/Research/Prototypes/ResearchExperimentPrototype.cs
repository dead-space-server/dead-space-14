// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Mobs;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Research.Prototypes;

/// <summary>
/// Полевой эксперимент: учёный сканирует подходящие объекты экспериментальным сканером.
/// Пока он не завершён, зависящие от него технологии закрыты.
/// </summary>
[Prototype]
public sealed partial class ResearchExperimentPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    /// <summary>Особое условие, без которого образцы не засчитываются. Показывается в консоли и сканером.</summary>
    [DataField]
    public LocId? Condition;

    /// <summary>Что засчитывается. Проверяется только сервером.</summary>
    [DataField(required: true, serverOnly: true)]
    public EntityWhitelist Whitelist = default!;

    /// <summary>Если задано, цель должна находиться в этом состоянии.</summary>
    [DataField]
    public MobState? State;

    /// <summary>Если задано, образец должен лежать в поле резонирующей аномалии, подходящей под фильтр.</summary>
    [DataField(serverOnly: true)]
    public EntityWhitelist? Resonance;

    /// <summary>Сколько разных объектов нужно просканировать.</summary>
    [DataField]
    public int Count = 1;

    /// <summary>Засчитывать не больше одного объекта каждого вида.</summary>
    [DataField]
    public bool UniqueKinds;

    /// <summary>Данные, которые сервер получает за завершение.</summary>
    [DataField]
    public Dictionary<ProtoId<ResearchFieldPrototype>, int> Reward = new();
}
