// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable]
public enum GeneticLineage : byte
{
    None,
    Motor,
    Dermal,
    Visceral,
    Fauna,
    Necrotic,
}

[Prototype]
public sealed partial class GeneticInteractionPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField(required: true)] public ProtoId<GeneticTraitPrototype> First;
    [DataField(required: true)] public ProtoId<GeneticTraitPrototype> Second;
    [DataField(required: true)] public LocId Name;
    [DataField] public int Load;
}

public static class GeneticDesign
{
    public static int TraitLoad(GeneticTraitPrototype trait, GeneticLineage affinity, GeneticLineage sensitivity)
    {
        if (trait.Lineage == GeneticLineage.None || trait.Load <= 0)
            return trait.Load;

        if (trait.Lineage == affinity)
            return Math.Max(1, trait.Load - 4);

        return trait.Load + (trait.Lineage == sensitivity ? 4 : 0);
    }

    public static GeneticInteractionPrototype[] Interactions(
        IEnumerable<ProtoId<GeneticTraitPrototype>> traits,
        IPrototypeManager prototypes)
    {
        var ids = traits.ToHashSet();
        return prototypes.EnumeratePrototypes<GeneticInteractionPrototype>()
            .Where(pair => ids.Contains(pair.First) && ids.Contains(pair.Second))
            .OrderBy(pair => pair.ID)
            .ToArray();
    }
}
