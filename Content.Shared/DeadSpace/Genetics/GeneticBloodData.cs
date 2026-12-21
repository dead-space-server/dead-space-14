// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Humanoid;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Serialization;
using Robust.Shared.GameStates;
using System.Numerics;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable, DataDefinition]
public readonly partial record struct GeneticSpecimen(
    [property: DataField] string? Species,
    [property: DataField] Sex Sex,
    [property: DataField] Color Skin,
    [property: DataField] Color Eyes,
    [property: DataField] int Acquired,
    [property: DataField] bool Edited,
    [property: DataField] bool Foreign,
    [property: DataField] int AgeBand = 0,
    [property: DataField] Color? Hair = null,
    [property: DataField] Vector2 Proportions = default,
    [property: DataField] string? Features = null,
    [property: DataField] int Quality = 100,
    [property: DataField] bool Refined = false);

[Serializable, NetSerializable]
public readonly record struct GeneticForensicsInfo(GeneticSpecimen? First, GeneticSpecimen? Second,
    bool? SameSource, bool Connected, bool Online, int Projection,
    FragmentAlignment? FirstAlignment = null, FragmentAlignment? SecondAlignment = null);

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GeneticReconstructorComponent : Component
{
    [AutoNetworkedField] public GeneticSpecimen? Image;
    public EntityUid? Console;
    public TimeSpan Expires;
    public int Selection;
}

[Serializable, NetSerializable]
public sealed partial class GeneticBloodData : ReagentData
{
    [DataField] public GeneticSpecimen? Specimen;
    [DataField] public NetEntity Donor;
    [DataField] public Guid Source;
    [DataField] public TimeSpan Collected;
    [DataField] public bool Spill;
    [DataField] public NetEntity? ChangelingCarrier;
    [DataField] public string Barcode = string.Empty;
    [DataField] public GeneticLineage Lineage;
    [DataField] public string ReagentPrototype = string.Empty;

    public override ReagentData Clone() => new GeneticBloodData
    {
        Specimen = Specimen,
        Donor = Donor,
        Source = Source,
        Collected = Collected,
        Spill = Spill,
        ChangelingCarrier = ChangelingCarrier,
        Barcode = Barcode,
        Lineage = Lineage,
        ReagentPrototype = ReagentPrototype,
    };

    public override bool Equals(ReagentData? other) => other is GeneticBloodData sample &&
        Source == sample.Source && Collected == sample.Collected && Spill == sample.Spill &&
        Specimen == sample.Specimen && Donor == sample.Donor && ChangelingCarrier == sample.ChangelingCarrier && Barcode == sample.Barcode && Lineage == sample.Lineage &&
        ReagentPrototype == sample.ReagentPrototype;

    public override int GetHashCode() => HashCode.Combine(Specimen, Donor, ChangelingCarrier, Barcode, Lineage, ReagentPrototype, Source, HashCode.Combine(Collected, Spill));
}

[ByRefEvent]
public readonly record struct GeneticBloodSampleDrawnEvent(Solution Blood, bool Spill = false);
