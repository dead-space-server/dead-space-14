// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Content.Shared.Humanoid.Prototypes;

namespace Content.Shared.DeadSpace.Genetics;

[Prototype]
public sealed partial class GeneticTraitPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField(required: true)] public LocId Name;
    [DataField(required: true)] public LocId Description;
    [DataField] public int Load;
    [DataField] public float Walk = 1;
    [DataField] public float Sprint = 1;
    [DataField] public float Brute = 1;
    [DataField] public float Burn = 1;
    [DataField] public float Stamina = 1;
    [DataField] public float Regrowth;
    [DataField] public float BurnRegrowth;
    [DataField] public float OrganRegrowth;
    [DataField] public float Bleed = 1;
    [DataField] public float Clotting = 1;
    [DataField] public GeneticTrigger Trigger;
    [DataField] public LocId? Manifestation;
    [DataField] public GeneticLineage Lineage;
    [DataField] public EntProtoId? Action;
    [DataField] public int AbilityStrain;
    [DataField] public float Poison = 1;
    [DataField] public float Radiation = 1;
    [DataField] public float Asphyxiation = 1;
    [DataField] public ComponentRegistry ManifestComponents = new();
    [DataField] public string? SequenceKey;
    [DataField] public bool SequenceExtension;
    [DataField] public bool SequenceExpansion;
    [DataField] public bool ExposureOnly;
    [DataField] public bool Morphogenic;
    [DataField] public ProtoId<GeneticTraitPrototype>? TrophyAnalog;
    [DataField] public ProtoId<GeneticFormPrototype>[] AnimalForms = [];
    [DataField] public Color? ExpressionTint;
    [DataField] public float Hunger = 1f;
    [DataField] public float Thirst = 1f;
    [DataField] public EntProtoId? Aura;
    [DataField] public ProtoId<SpeciesPrototype>? NativeSpecies;
    [DataField] public bool SpeciesBound;
    [DataField] public bool NeedsBlood;
    [DataField] public bool NeedsBones;
    [DataField] public bool OverloadDebuff;
    [DataField] public float Heat = 1f;
    [DataField] public float Cold = 1f;
    [DataField] public float Cellular = 1f;
}

public enum GeneticTrigger : byte
{
    Immediate,
    Delayed,
    Injury,
    Hypoxia,
    Shock,
    Signal,
}



