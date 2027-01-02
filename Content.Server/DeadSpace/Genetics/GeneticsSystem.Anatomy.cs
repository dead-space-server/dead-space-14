// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Prototypes;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Serialization.Manager;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private ISerializationManager _geneticSerialization = default!;
    [Dependency] private SatiationSystem _geneticSatiation = default!;

    private bool CanRewriteAnatomy(EntityUid patient)
    {
        return IsSubject(patient) && HasComp<HumanoidAppearanceComponent>(patient) &&
            TryComp<BodyComponent>(patient, out var body) && body.Prototype != null &&
            _body.GetRootPartOrNull(patient, body) is { BodyPart.PartType: BodyPartType.Torso } &&
            !SurgerySpeciesPrototype.IsMachine(_prototypes, Comp<HumanoidAppearanceComponent>(patient).Species.Id);
    }

    private GenomeAnatomy MeasureAnatomy(EntityUid patient)
    {
        return new(CountParts(patient, BodyPartType.Arm), CountParts(patient, BodyPartType.Leg), CountParts(patient, BodyPartType.Head),
            CompOrNull<GenomeComponent>(patient)?.AnatomyProgram?.Eyes ?? 2);
    }

    private int CountParts(EntityUid patient, BodyPartType type)
    {
        return _body.GetBodyChildrenOfType(patient, type).Count(entry => entry.Component.Body == patient);
    }

    internal void ApplyAnatomy(EntityUid patient, GenomeComponent genome, GenomeAnatomy? program)
    {
        genome.AnatomyProgram = program;
        genome.RewritingAnatomy = true;
        try
        {
            if (program is { } layout)
            {
                SetPartCount(patient, genome, BodyPartType.Arm, layout.Arms);
                SetPartCount(patient, genome, BodyPartType.Leg, layout.Legs);
                SetPartCount(patient, genome, BodyPartType.Head, layout.Heads);
            }
            else
            {
                foreach (var key in genome.ExtraParts.Keys.ToArray())
                    RetractAppendage(patient, genome, key);

                foreach (var (uid, site) in genome.SuspendedParts.ToArray())
                    RestoreAppendage(patient, genome, uid, site.Parent, site.Slot);
            }
        }
        finally
        {
            genome.RewritingAnatomy = false;
            var phenotype = EnsureComp<GeneticPhenotypeComponent>(patient);
            RefreshCranialAnatomy(patient, genome, phenotype);
            RefreshAnatomy(patient, genome, phenotype);
        }
    }

    private void SetPartCount(EntityUid patient, GenomeComponent genome, BodyPartType type, int desired)
    {
        foreach (var (key, uid) in genome.ExtraParts.ToArray())
        {
            if (!TryComp<BodyPartComponent>(uid, out var part) || part.Body != patient)
                genome.ExtraParts.Remove(key);
        }

        var count = CountParts(patient, type);
        if (TryComp<BodyComponent>(patient, out var body) && body.Prototype is { } plan &&
            _prototypes.TryIndex(plan, out var template))
        {
            var native = template.Slots.Values.Count(slot => slot.Part is { } id &&
                _prototypes.TryIndex(id, out var prototype) &&
                prototype.TryComp<BodyPartComponent>(out var part, _components) && part.PartType == type);
            var present = count - genome.ExtraParts.Keys.Count(key => key.Type == type) +
                genome.SuspendedParts.Count(pair => pair.Value.Type == type && !TerminatingOrDeleted(pair.Key));
            desired = Math.Max(0, desired - Math.Max(0, native - present));
        }

        foreach (var key in genome.ExtraParts.Keys.Where(key => key.Type == type).OrderByDescending(key => key.Index).ToArray())
        {
            if (count <= desired)
                break;

            if (RetractAppendage(patient, genome, key))
                count--;
        }

        if (count > desired)
        {
            var bank = _containers.EnsureContainer<Container>(patient, "genetic-anatomy-bank");
            var candidates = _body.GetBodyChildrenOfType(patient, type)
                .Where(entry => entry.Component.Body == patient && !genome.ExtraParts.ContainsValue(entry.Id))
                .OrderBy(entry => entry.Component.Symmetry)
                .ToArray();
            foreach (var (uid, _) in candidates)
            {
                if (count <= desired)
                    break;

                if (_body.GetParentPartAndSlotOrNull(uid) is not { } site || !_containers.Insert(uid, bank))
                    continue;

                genome.SuspendedParts[uid] = (site.Parent, site.Slot, type);
                if (ZoneOf(Comp<BodyPartComponent>(uid)) is { } zone &&
                    TryComp<HumanoidAppearanceComponent>(patient, out var look))
                {
                    var layers = new List<HumanoidVisualLayers>();
                    LimbLookRules.Collect(zone, layers);
                    layers.RemoveAll(look.PermanentlyHidden.Contains);
                    genome.SuspendedLayers[uid] = layers;
                    foreach (var layer in layers)
                        _humanoid.SetLayerVisibility((patient, look), layer, false);
                }
                count--;
            }
            return;
        }

        foreach (var (uid, site) in genome.SuspendedParts.Where(entry => entry.Value.Type == type).Reverse().ToArray())
        {
            if (count >= desired)
                break;

            if (RestoreAppendage(patient, genome, uid, site.Parent, site.Slot))
                count++;
        }

        for (var index = 0; index < GenomeAnatomy.Limit && count < desired; index++)
        {
            if (genome.ExtraParts.ContainsKey((type, index)))
                continue;

            var side = type == BodyPartType.Head ? BodyPartSymmetry.None :
                index % 2 == 0 ? BodyPartSymmetry.Right : BodyPartSymmetry.Left;
            var slot = $"genetic-{type.ToString().ToLowerInvariant()}-{index}";
            var atrophied = type is BodyPartType.Arm or BodyPartType.Leg && count >= 4;
            if (GrowAppendage(patient, slot, type, side, atrophied) is not { } grown)
                break;

            genome.ExtraParts[(type, index)] = grown;
            count++;
        }
    }

    private bool RetractAppendage(EntityUid patient, GenomeComponent genome, (BodyPartType Type, int Index) key)
    {
        if (!genome.ExtraParts.TryGetValue(key, out var uid))
            return false;
        if (key.Type == BodyPartType.Head && CompOrNull<GeneticPhenotypeComponent>(patient)?.PrimaryHead == uid)
            return false;
        if (!TryComp<BodyPartComponent>(uid, out var part) || part.Body != patient)
        {
            genome.ExtraParts.Remove(key);
            return false;
        }

        if (!_containers.TryRemoveFromContainer(uid, force: true))
            return false;

        genome.ExtraParts.Remove(key);
        QueueDel(uid);
        return true;
    }

    private bool RestoreAppendage(EntityUid patient, GenomeComponent genome, EntityUid uid, EntityUid parent, string slot)
    {
        if (TerminatingOrDeleted(uid))
        {
            genome.SuspendedParts.Remove(uid);
            genome.SuspendedLayers.Remove(uid);
            return false;
        }

        if (!TryComp<BodyPartComponent>(parent, out var parentPart) || parentPart.Body != patient ||
            !_body.AttachPart(parent, slot, uid, parentPart))
            return false;

        genome.SuspendedParts.Remove(uid);
        if (genome.SuspendedLayers.Remove(uid, out var layers) && TryComp<HumanoidAppearanceComponent>(patient, out var look))
        {
            foreach (var layer in layers)
                _humanoid.SetLayerVisibility((patient, look), layer, true);
        }
        return true;
    }

    private EntityUid? GrowAppendage(EntityUid patient, string slotId, BodyPartType type, BodyPartSymmetry side, bool atrophied)
    {
        var body = Comp<BodyComponent>(patient);
        var appearance = Comp<HumanoidAppearanceComponent>(patient);
        if (_body.GetRootPartOrNull(patient, body) is not { } root ||
            body.Prototype is not { } plan || !_prototypes.TryIndex<BodyPrototype>(plan.Id, out var bodyPlan))
            return null;

        foreach (var slot in bodyPlan.Slots.Values)
        {
            if (slot.Part is not { } partId || !_prototypes.TryIndex(partId, out var proto) ||
                !proto.TryComp<BodyPartComponent>(out var part, _components) || part.PartType != type || part.Symmetry != side)
                continue;

            var coordinates = Transform(patient).Coordinates;
            var limb = CulturePart(partId, coordinates, patient, appearance);
            if (atrophied)
                AddComp<GeneticAtrophyComponent>(limb);
            if (type == BodyPartType.Head)
                GrowHeadOrgans(limb, slot, coordinates);
            foreach (var childId in slot.Connections)
            {
                if (!bodyPlan.Slots.TryGetValue(childId, out var childSlot) || childSlot.Part is not { } childProto ||
                    !_prototypes.TryIndex(childProto, out var childEntity) ||
                    !childEntity.TryComp<BodyPartComponent>(out var childPart, _components) ||
                    childPart.PartType is not (BodyPartType.Hand or BodyPartType.Foot))
                    continue;

                var extremity = CulturePart(childProto, coordinates, patient, appearance);
                if (atrophied)
                    AddComp<GeneticAtrophyComponent>(extremity);
                if (!_body.TryCreatePartSlotAndAttach(limb, $"{slotId}-{childId}", extremity, childPart.PartType))
                {
                    QueueDel(extremity);
                    QueueDel(limb);
                    return null;
                }
            }

            if (TryComp<MovementBodyPartComponent>(limb, out var movement))
            {
                movement.WalkSpeed *= atrophied ? 0f : 0.08f;
                movement.SprintSpeed *= atrophied ? 0f : 0.06f;
                movement.Acceleration *= atrophied ? 0f : 0.10f;
            }

            _body.TryCreatePartSlot(root.Entity, slotId, type, out _, root.BodyPart);
            if (_body.AttachPart(root.Entity, slotId, limb, root.BodyPart))
                return limb;

            QueueDel(limb);
            return null;
        }

        return null;
    }

    private void OnAppendageAdded(Entity<GenomeComponent> ent, ref BodyPartAddedEvent args)
    {
        OnAnatomicalChange(ent, args.Part.Comp.PartType);
    }

    private void OnAppendageRemoved(Entity<GenomeComponent> ent, ref BodyPartRemovedEvent args)
    {
        if (args.Part.Comp.PartType == BodyPartType.Head)
            HeadDetached(ent, args.Part.Owner);
        else if (!ent.Comp.RewritingAnatomy && ent.Comp.Phenotypes.Contains("GeneticsLimbStasis") &&
                 args.Part.Comp.PartType is BodyPartType.Arm or BodyPartType.Leg or BodyPartType.Hand or BodyPartType.Foot &&
                 !TerminatingOrDeleted(args.Part.Owner))
            EnsureComp<GeneticPreservedLimbComponent>(args.Part.Owner);
        OnAnatomicalChange(ent, args.Part.Comp.PartType);
    }

    private void OnAnatomicalChange(Entity<GenomeComponent> ent, BodyPartType type)
    {
        if (!ent.Comp.RewritingAnatomy && type is BodyPartType.Arm or BodyPartType.Leg or BodyPartType.Hand or BodyPartType.Foot or BodyPartType.Head &&
            TryComp<GeneticPhenotypeComponent>(ent, out var phenotype))
        {
            if (type == BodyPartType.Head)
                RefreshCranialAnatomy(ent, ent.Comp, phenotype);
            RefreshAnatomy(ent, ent.Comp, phenotype);
            RefreshChamber(ent);
        }
    }

    private void RefreshAnatomy(EntityUid patient, GenomeComponent genome, GeneticPhenotypeComponent phenotype)
    {
        RefreshExtraEquipment(patient, genome, phenotype);
        ushort arms = 0;
        ushort legs = 0;
        ushort hands = 0;
        ushort feet = 0;
        ushort heads = 0;
        ushort atrophiedArms = 0;
        ushort atrophiedLegs = 0;
        foreach (var ((type, index), uid) in genome.ExtraParts)
        {
            if (!TryComp<BodyPartComponent>(uid, out var part) || part.Body != patient)
                continue;

            var bit = (ushort) (1 << index);
            var hasExtremity = _body.GetBodyPartChildren(uid, part)
                .Any(entry => entry.Component.Body == patient && entry.Component.PartType is BodyPartType.Hand or BodyPartType.Foot);
            if (type == BodyPartType.Arm)
            {
                arms |= bit;
                if (HasComp<GeneticAtrophyComponent>(uid))
                    atrophiedArms |= bit;
                if (hasExtremity)
                    hands |= bit;
            }
            else if (type == BodyPartType.Leg)
            {
                legs |= bit;
                if (HasComp<GeneticAtrophyComponent>(uid))
                    atrophiedLegs |= bit;
                if (hasExtremity)
                    feet |= bit;
            }
            else if (type == BodyPartType.Head && uid != phenotype.PrimaryHead)
                heads |= bit;
        }

        var result = new GenomeAppendages(arms, legs, hands, feet, heads, atrophiedArms, atrophiedLegs);
        var eyeCount = (byte) (genome.AnatomyProgram?.Eyes ?? 2);
        var extraLimbs = Math.Max(0, CountParts(patient, BodyPartType.Arm) - 2) +
            Math.Max(0, CountParts(patient, BodyPartType.Leg) - 2);
        var atrophy = System.Numerics.BitOperations.PopCount((uint) atrophiedArms) + System.Numerics.BitOperations.PopCount((uint) atrophiedLegs);
        var extraHeads = System.Numerics.BitOperations.PopCount((uint) heads);
        var hungerRate = (1f + 0.12f * extraLimbs + 0.16f * atrophy + 0.25f * extraHeads) * genome.MetabolicDemand.X;
        var thirstRate = (1f + 0.08f * atrophy + 0.10f * extraHeads) * genome.MetabolicDemand.Y;
        var needsChanged = hungerRate != phenotype.HungerRate || thirstRate != phenotype.ThirstRate;
        if (result == phenotype.Appendages && eyeCount == phenotype.EyeCount && !needsChanged)
            return;

        phenotype.Appendages = result;
        phenotype.EyeCount = eyeCount;
        phenotype.HungerRate = hungerRate;
        phenotype.ThirstRate = thirstRate;
        Dirty(patient, phenotype);
        if (needsChanged && TryComp<SatiationComponent>(patient, out var satiation))
        {
            _geneticSatiation.ModifyValue((patient, satiation), SatiationSystem.Hunger, 0f);
            _geneticSatiation.ModifyValue((patient, satiation), SatiationSystem.Thirst, 0f);
        }
    }

    private void SyncManifestedComponents(EntityUid patient, GenomeComponent genome)
    {
        var vacuum = HasComp<GeneticVacuumAdaptationComponent>(patient);
        var desired = new Dictionary<string, IComponent>();
        foreach (var id in genome.Phenotypes.OrderBy(id => id.Id))
        {
            if (!_prototypes.TryIndex(id, out var trait))
                continue;

            if (id.Id == "GeneticsBasaltSkin" && !genome.OnStone)
                continue;
            if (id.Id is "GeneticsChameleon" or "GeneticsBasaltSkin" && (genome.Light != null ||
                genome.Expression != null && genome.Phenotypes.Contains("GeneticsEmotion")))
                continue;

            foreach (var (name, entry) in trait.ManifestComponents)
                desired.TryAdd(name, entry.Component);
        }

        foreach (var name in genome.ManifestComponents.Keys.ToArray())
        {
            var owned = genome.ManifestComponents[name];
            var present = TryComp(patient, owned.GetType(), out var current) && ReferenceEquals(current, owned);
            if (desired.ContainsKey(name) && present)
                continue;

            genome.ManifestComponents.Remove(name);
            if (present)
                RemComp(patient, owned);
        }

        foreach (var (name, prototype) in desired)
        {
            if (HasComp(patient, prototype.GetType()))
                continue;

            var component = _geneticSerialization.CreateCopy(prototype, notNullableOverride: true);
            AddComp(patient, component);
            genome.ManifestComponents[name] = component;
        }

        if (vacuum != HasComp<GeneticVacuumAdaptationComponent>(patient) &&
            TryComp<Content.Server.Atmos.Components.BarotraumaComponent>(patient, out var pressure))
            EntityManager.System<Content.Server.Atmos.EntitySystems.BarotraumaSystem>().RefreshPressureImmunity(patient, pressure);
    }
}
