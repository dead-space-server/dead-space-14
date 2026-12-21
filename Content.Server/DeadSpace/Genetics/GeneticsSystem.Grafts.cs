// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Surgery;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class TissueAgeComponent : Component
{
    public int Years;
    public float Lifetime = 1f;
}

[RegisterComponent]
public sealed partial class GeneticGraftComponent : Component
{
    public ProtoId<GeneticTraitPrototype> Gene;
    public Guid Donor;
}

public sealed partial class GeneticsSystem
{
    private static LimbOrgan? OrganFor(string gene) => gene switch
    {
        "GeneticsDarksight" or "GeneticsFlashShield" or "GeneticsSharpEye" => LimbOrgan.Eyes,
        "GeneticsVenomSieve" => LimbOrgan.Liver,
        "GeneticsOxygenReserve" => LimbOrgan.Lungs,
        _ => null,
    };

    private bool HasWorkingOrgan(EntityUid patient, string gene)
    {
        if (OrganFor(gene) is not { } organ || !TryComp<LimbBodyComponent>(patient, out var limbs))
            return true;

        var index = (int) organ;
        if ((limbs.Present & (LimbOrganMask) (1 << index)) == 0 || limbs.Organs.Count <= index ||
            organ == LimbOrgan.Eyes && limbs.EyesGone >= 2)
            return false;
        var state = limbs.Organs[index];
        return !state.Missing && !state.Ruptured;
    }

    internal void TrackGraft(EntityUid patient)
    {
        if (!GeneticsExcluded(patient))
            GetGenome(patient).HasGraft = true;
    }

    internal void CaptureOrganTrait(EntityUid organ, EntityUid patient)
    {
        if (GeneticsExcluded(patient) || HasComp<GeneticGraftComponent>(organ) ||
            !TryComp<GenomeComponent>(patient, out var genome))
            return;

        foreach (var id in genome.Phenotypes.OrderBy(id => id.Id))
        {
            if (OrganFor(id.Id) is not { } kind || !genome.Active.Contains(id) ||
                genome.Temporary.ContainsKey(id) || !HasWorkingOrgan(patient, id.Id) ||
                !SurgeryOrganKindComponent.Matches(EntityManager, organ, kind.ToString(), false))
                continue;

            var graft = AddComp<GeneticGraftComponent>(organ);
            graft.Gene = id;
            graft.Donor = genome.Recipient;
            return;
        }
    }

    internal void RefreshGraftTraits(EntityUid patient, GenomeComponent genome)
    {
        if (!TryComp<BodyComponent>(patient, out var body))
            return;

        var changed = false;
        if (genome.HasGraft)
        {
            var installed = _body.GetBodyOrganEntityComps<GeneticGraftComponent>((patient, body));
            genome.HasGraft = installed.Any(item => item.Comp1.Donor != genome.Recipient);
            var active = new HashSet<ProtoId<GeneticTraitPrototype>>();
            var rejection = CompOrNull<SurgeryRejectionComponent>(patient);
            foreach (var item in installed)
            {
                var gene = item.Comp1.Gene;
                if (item.Comp1.Donor == genome.Recipient || !HasWorkingOrgan(patient, gene.Id) ||
                    rejection?.Entries.Any(entry => entry.Organ == OrganFor(gene.Id).ToString()) == true)
                    continue;
                active.Add(gene);
            }

            changed = !genome.GraftTraits.SetEquals(active);
            if (changed)
            {
                genome.GraftTraits.Clear();
                genome.GraftTraits.UnionWith(active);
            }
        }

        foreach (var id in genome.Active)
        {
            if (OrganFor(id.Id) != null && !genome.Conflict.Contains(id) &&
                genome.Circuits.GetValueOrDefault(id, GeneCircuit.Default).Driver == GeneDriver.Continuous &&
                SupportsGene(patient, _prototypes.Index(id)) &&
                HasWorkingOrgan(patient, id.Id) != genome.Phenotypes.Contains(id))
            {
                changed = true;
                break;
            }
        }

        if (!changed)
            return;
        Recompute(patient, genome);
        RefreshChamber(patient);
    }
}
