// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Part;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Mobs.Systems;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private MobThresholdSystem _geneticThresholds = default!;

    private void OnTissueAtrophied(Entity<GenomeComponent> ent, ref GeneticTissueAtrophiedEvent args)
    {
        if (TryComp<GeneticPhenotypeComponent>(ent, out var phenotype))
            RefreshExtraEquipment(ent, ent.Comp, phenotype);
    }

    private void RefreshExtraEquipment(EntityUid patient, GenomeComponent genome, GeneticPhenotypeComponent phenotype)
    {
        if (TerminatingOrDeleted(patient))
            return;

        var hitParts = new List<GeneticHitPart>();
        var equipment = new List<GeneticEquipmentSlot>();
        ushort hands = 0;
        ushort feet = 0;
        var reserve = 0;

        foreach (var ((type, index), part) in genome.ExtraParts.OrderBy(entry => entry.Key))
        {
            if (!TryComp<BodyPartComponent>(part, out var limb) || limb.Body != patient ||
                type == BodyPartType.Head && phenotype.PrimaryHead == part)
                continue;

            var zone = ZoneOf(limb);
            if (zone == null)
                continue;

            hitParts.Add(new GeneticHitPart(GetNetEntity(part), zone.Value, index));
            if (type == BodyPartType.Head)
            {
                reserve += 25;
                foreach (var slot in GeneticEquipmentSlot.HeadSlots)
                    equipment.Add(new GeneticEquipmentSlot(slot, index));
                continue;
            }

            var atrophied = HasComp<GeneticAtrophyComponent>(part) || CompOrNull<LimbPartWoundComponent>(part)?.State.Atrophied == true;
            reserve += atrophied ? 5 : 15;
            foreach (var child in _body.GetBodyPartChildren(part, limb))
            {
                if (child.Component.Body != patient || ZoneOf(child.Component) is not { } childZone)
                    continue;

                hitParts.Add(new GeneticHitPart(GetNetEntity(child.Id), childZone, index));
                if (atrophied || CompOrNull<LimbPartWoundComponent>(child.Id)?.State.Atrophied == true)
                    continue;
                if (child.Component.PartType == BodyPartType.Hand)
                    hands |= (ushort) (1 << index);
                if (child.Component.PartType == BodyPartType.Foot)
                    feet |= (ushort) (1 << index);
            }
        }

        for (var pair = 0; pair < GenomeAnatomy.Limit / 2; pair++)
        {
            var pairMask = 3 << (pair * 2);
            if ((hands & pairMask) == pairMask)
                equipment.Add(new GeneticEquipmentSlot("gloves", pair));
            if ((feet & pairMask) == pairMask)
                equipment.Add(new GeneticEquipmentSlot("shoes", pair));
        }

        if (!phenotype.HitParts.SequenceEqual(hitParts))
        {
            phenotype.HitParts = hitParts;
            Dirty(patient, phenotype);
        }

        _cranialInventory.SetGeneticEquipment(patient, equipment);
        _geneticThresholds.SetGeneticReserve(patient, reserve);
    }

    private static LimbZone? ZoneOf(BodyPartComponent part)
    {
        var right = part.Symmetry == BodyPartSymmetry.Right;
        return part.PartType switch
        {
            BodyPartType.Head => LimbZone.Head,
            BodyPartType.Arm => right ? LimbZone.ArmRight : LimbZone.ArmLeft,
            BodyPartType.Leg => right ? LimbZone.LegRight : LimbZone.LegLeft,
            BodyPartType.Hand => right ? LimbZone.HandRight : LimbZone.HandLeft,
            BodyPartType.Foot => right ? LimbZone.FootRight : LimbZone.FootLeft,
            _ => null,
        };
    }
}
