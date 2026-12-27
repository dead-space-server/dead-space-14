// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable]
public enum GeneDriver : byte
{
    Continuous,
    Trauma,
    Hypoxia,
    Electrical,
    Manual,
    Darkness,
    Vacuum,
    Alcohol,
    Coffee,
    Water,
    Critical,
}

[Serializable, NetSerializable]
public enum GeneRegulator : byte
{
    Neutral,
    Buffer,
    Amplifier,
    Insulator,
}

[Serializable, NetSerializable]
[DataDefinition]
public readonly partial record struct GeneCircuit(
    [property: DataField] GeneDriver Driver,
    [property: DataField] GeneticLineage Route,
    [property: DataField] GeneRegulator Regulator,
    [property: DataField] byte Dose,
    [property: DataField] byte Decay,
    [property: DataField] bool Hidden = false)
{
    public static readonly GeneCircuit Default = new(GeneDriver.Continuous, GeneticLineage.None, GeneRegulator.Neutral, 3, 0);

    public bool IsValid => (byte) Driver <= (byte) GeneDriver.Critical &&
                           (!Hidden || Conditional) &&
                           Route is GeneticLineage.None or GeneticLineage.Motor or GeneticLineage.Dermal or GeneticLineage.Visceral &&
                           (byte) Regulator <= (byte) GeneRegulator.Insulator &&
                           Dose is >= 1 and <= 5 && (Conditional ? Decay is >= 1 and <= 3 : Decay == 0);

    public bool Conditional => Driver is not (GeneDriver.Continuous or GeneDriver.Manual);

    public float Gain => (0.25f + 0.25f * Dose) * (Regulator switch
    {
        GeneRegulator.Buffer => 0.78f,
        GeneRegulator.Amplifier => 1.18f,
        _ => 1f,
    });

    public int ActivatedSeconds => Decay switch { 1 => 8, 2 => 20, _ => 45 };

    public GeneticLineage Tissue(GeneticTraitPrototype trait) => Route == GeneticLineage.None ? trait.Lineage : Route;

    public int Load(GeneticTraitPrototype trait, int baseline, bool expressed)
    {
        if (!expressed)
            return 1 + (Dose - 1) / 2;

        var offset = Regulator switch
        {
            GeneRegulator.Buffer => -3,
            GeneRegulator.Amplifier => 4,
            GeneRegulator.Insulator => 2,
            _ => 0,
        };

        if (Conditional)
            offset += Hidden ? 3 : 1;
        if (Route != GeneticLineage.None && Route != trait.Lineage)
            offset += 2;

        var load = (int) MathF.Round(baseline * Gain) + offset;
        return baseline >= 0 ? Math.Max(0, load) : Math.Min(0, load);
    }
}

[Flags, Serializable, NetSerializable]
public enum GenomeLineage : byte
{
    None = 0,
    Changeling = 1,
    Vampire = 2,
}

[ByRefEvent]
public record struct ReadGenomeLineageEvent(GenomeLineage Lineage);

[ByRefEvent]
public record struct ExpressGenomeLineageEvent(GenomeLineage Lineage);

[Serializable, NetSerializable]
public enum GenomeTransfer : byte
{
    Species,
    Appearance,
    Structural = 2,
    Full,
}

[Serializable, NetSerializable]
public readonly record struct GenomeRecordInfo(string Label, string Species, int Traits, GenomeLineage Lineage,
    GenomeAnatomy? Anatomy = null, string? Isolated = null);
