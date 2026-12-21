// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Genetics;

[Prototype]
public sealed partial class GeneticInjectionMorphPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField(required: true)] public ProtoId<GeneticFormPrototype>[] Forms = [];
    [DataField(required: true)] public ProtoId<GeneticTraitPrototype>[] Genes = [];
    [DataField(required: true)] public ProtoId<GeneticFormPrototype> Result;
}
