// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Genetics;

[Prototype]
public sealed partial class GeneticFormPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField(required: true)] public EntProtoId Animal;
    [DataField] public ProtoId<SpeciesPrototype>? Humanoid;
    [DataField] public byte Variant;
    [DataField] public EntProtoId[] AlternateBodies = [];
}
