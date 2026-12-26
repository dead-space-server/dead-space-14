// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Research;

[Serializable, NetSerializable]
public enum ResearchPrinterUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class PrintResearchMessage(ProtoId<TechnologyPrototype> tech) : BoundUserInterfaceMessage
{
    public ProtoId<TechnologyPrototype> Tech = tech;
}

[Serializable, NetSerializable]
public sealed class ResearchPrinterState(
    List<ProtoId<TechnologyPrototype>> available,
    List<ProtoId<TechnologyPrototype>> unlocked,
    List<ProtoId<TechnologyPrototype>> revealed,
    List<ProtoId<TechDisciplinePrototype>> supportedDisciplines,
    Dictionary<ProtoId<ResearchExperimentPrototype>, int> experiments) : BoundUserInterfaceState
{
    public List<ProtoId<TechnologyPrototype>> Available = available;

    public List<ProtoId<TechnologyPrototype>> Unlocked = unlocked;

    /// <summary>Скрытые технологии, которые уже можно показывать.</summary>
    public List<ProtoId<TechnologyPrototype>> Revealed = revealed;

    public List<ProtoId<TechDisciplinePrototype>> SupportedDisciplines = supportedDisciplines;

    /// <summary>Сколько образцов уже просканировано в начатых экспериментах.</summary>
    public Dictionary<ProtoId<ResearchExperimentPrototype>, int> Experiments = experiments;
}
