// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Research.Components;

/// <summary>
/// Сервер НИО, который копит данные по областям вместо очков. Данные лежат на вставленных дисках.
/// Серверы без этого компонента (Тайпан) работают на очках.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ResearchDataStorageComponent : Component
{
    /// <summary>Что сервер считает сам, без учёных: столько за каждый <see cref="PassiveInterval"/>.</summary>
    [DataField]
    public Dictionary<ProtoId<ResearchFieldPrototype>, int> PassiveData = new();

    [DataField]
    public TimeSpan PassiveInterval = TimeSpan.FromSeconds(30);

    [DataField, AutoPausedField]
    public TimeSpan NextPassive;

    /// <summary>Матрица технологии одна на весь раунд: перепечатка отчёта не даёт новую.</summary>
    [DataField]
    public Dictionary<ProtoId<TechnologyPrototype>, MosaicBoard> Boards = new();

    /// <summary>Что уже просканировано в каждом эксперименте.</summary>
    [DataField]
    public Dictionary<ProtoId<ResearchExperimentPrototype>, HashSet<string>> Experiments = new();

    /// <summary>Скрытые технологии, открытые обратной разработкой.</summary>
    [DataField]
    public HashSet<ProtoId<TechnologyPrototype>> Revealed = new();

    /// <summary>Виды предметов, уже изученные на стенде обратной разработки.</summary>
    [DataField]
    public HashSet<EntProtoId> Studied = new();
}
