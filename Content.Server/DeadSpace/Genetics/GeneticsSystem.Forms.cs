// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Polymorph.Components;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticPrimateComponent : Component
{
    public FixedPoint2 Previous;
    public FixedPoint2 Dose;
}

public sealed partial class GeneticsSystem
{
    [Dependency] private GhostRoleSystem _formGhostRoles = default!;

    private readonly HashSet<EntityUid> _primates = new();

    private void OnPrimateDose(Entity<GeneticPrimateComponent> ent, ref SolutionContainerChangedEvent args)
    {
        if (!TryComp<BloodstreamComponent>(ent, out var blood) || args.SolutionId != blood.BloodSolutionName)
            return;

        var amount = args.Solution.GetTotalPrototypeQuantity("UnstableMutagen");
        if (amount > ent.Comp.Previous)
            ent.Comp.Dose += amount - ent.Comp.Previous;
        ent.Comp.Previous = amount;
        if (ent.Comp.Dose >= 100)
            _primates.Add(ent.Owner);
    }

    private void UpdatePrimates()
    {
        if (_primates.Count == 0)
            return;

        foreach (var patient in _primates.ToArray())
        {
            _primates.Remove(patient);
            if (TerminatingOrDeleted(patient) || !_mobs.IsAlive(patient) ||
                !HasComp<GeneticPrimateComponent>(patient) ||
                HasComp<Content.Shared.DeadSpace.Changeling.ChangelingEvolutionComponent>(patient) || AnimalForm(patient)?.Humanoid is not { } humanoid)
                continue;

            Entity<GeneticsWorkbenchComponent>? lab = null;
            if (_containers.TryGetContainingContainer(patient, out var slot))
            {
                if (!TryComp<GeneticsChamberComponent>(slot.Owner, out var chamber) ||
                    chamber.Console is not { } console || !TryComp<GeneticsWorkbenchComponent>(console, out var workbench) ||
                    Subject((console, workbench)) != patient)
                    continue;
                lab = (console, workbench);
            }

            var species = _prototypes.Index(humanoid);
            if (ChangeForm(patient, species.Prototype, species, lab) is not { } transformed)
                continue;

            if (_solutions.TryGetInjectableSolution(transformed, out var destination, out var mixture))
                _solutions.RemoveReagent(destination.Value, "UnstableMutagen", mixture.GetTotalPrototypeQuantity("UnstableMutagen"));
        }
    }

    private static readonly EntProtoId AnimalFormAnimation = "GeneticsAnimalFormEffect";
    private static readonly EntProtoId HumanoidFormAnimation = "GeneticsHumanoidFormEffect";
    private static readonly EntProtoId MouseGrowthAnimation = "GeneticsMouseGrowthEffect";
    private static readonly EntProtoId FormSyringe = "GeneticsFormSyringe";

    internal void PlayFormAnimation(EntityUid previous, EntityUid patient)
    {
        var targetAnimal = AnimalForm(patient);
        var sourceAnimal = AnimalForm(previous);
        if (targetAnimal?.ID == "MobGeneticsHulkMouse" && sourceAnimal is { ID: "MobMouse" or "MobMouse1" or "MobMouse2" })
        {
            var mouseState = sourceAnimal.ID == "MobMouse" ? "mouse-0" : $"mouse-{sourceAnimal.ID[^1]}";
            var growth = SpawnAttachedTo(MouseGrowthAnimation, new EntityCoordinates(patient, Vector2.Zero));
            StartGeneticsAnimation(growth, patient, mouseState, GeneticMouseGrowthComponent.Duration,
                GeneticMouseGrowthComponent.Handoff, GeneticMouseGrowthComponent.Duration);
            return;
        }

        var animal = targetAnimal != null;
        var form = targetAnimal ?? sourceAnimal;
        var counterpart = CompOrNull<HumanoidAppearanceComponent>(animal ? previous : patient)?.Species;
        var state = form?.Humanoid is { } humanoid && humanoid == counterpart
            ? $"{(animal ? "lower" : "upper")}-{form.ID.ToLowerInvariant()}"
            : "shift";
        var effect = SpawnAttachedTo(animal ? AnimalFormAnimation : HumanoidFormAnimation,
            new EntityCoordinates(patient, Vector2.Zero));
        StartGeneticsAnimation(effect, patient, state, 2.1f, state == "shift" ? 0.45f : 1.90f, state == "shift" ? 1.22f : 2.10f);
    }

    private void StartGeneticsAnimation(EntityUid effect, EntityUid patient, string state, float length, float revealAt, float fullOpacityAt)
    {
        var now = _timing.CurTime;
        StartGeneticsEffectAnimation(effect, state, length);

        Comp<GeneticFormEffectComponent>(effect).Patient = patient;
        var visual = EnsureComp<GeneticFormVisualComponent>(patient);
        visual.RevealAt = now + TimeSpan.FromSeconds(revealAt);
        visual.FullOpacityAt = now + TimeSpan.FromSeconds(fullOpacityAt);
        Dirty(patient, visual);
    }

    private void StartGeneticsEffectAnimation(EntityUid effect, string state, float length)
    {
        var animation = Comp<GeneticsAnimationComponent>(effect);
        animation.State = state;
        animation.StartedAt = _timing.CurTime;
        animation.Length = length;
        Dirty(effect, animation);
    }

    private void OnFormAnimationEnd(Entity<GeneticFormEffectComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Patient is { } patient && !TerminatingOrDeleted(patient))
            RemComp<GeneticFormVisualComponent>(patient);
    }

    private bool CanEditSequence(EntityUid patient)
    {
        return CanRewriteAnatomy(patient) || IsSubject(patient) && AnimalForm(patient) != null;
    }

    internal GeneticFormPrototype? AnimalForm(EntityUid patient)
    {
        if (HasComp<HumanoidAppearanceComponent>(patient) || MetaData(patient).EntityPrototype is not { } prototype ||
            prototype.ID == SyndicatBody)
            return null;

        foreach (var parent in _prototypes.EnumerateParents(prototype, includeSelf: true))
        {
            if (_prototypes.TryIndex<GeneticFormPrototype>(parent.ID, out var form))
                return form;
        }

        return _prototypes.EnumeratePrototypes<GeneticFormPrototype>()
            .FirstOrDefault(form => form.AlternateBodies.Contains(new EntProtoId(prototype.ID)));
    }

    private GeneticFormPrototype? HumanoidForm(ProtoId<SpeciesPrototype> species, int variant)
    {
        return _prototypes.EnumeratePrototypes<GeneticFormPrototype>()
            .FirstOrDefault(form => form.Humanoid == species && form.Variant == variant);
    }

    private bool RewriteFormSequence(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, bool animal, int variant)
    {
        var existingAnimal = AnimalForm(patient);
        var type = existingAnimal?.Humanoid ?? CompOrNull<HumanoidAppearanceComponent>(patient)?.Species;
        if (type is not { } humanoid)
            return animal && existingAnimal != null;

        if (existingAnimal != null && !animal)
        {
            var species = _prototypes.Index(humanoid);
            return ChangeForm(patient, species.Prototype, species, lab) != null;
        }

        var genome = GetGenome(patient);
        var form = HumanoidForm(humanoid, variant) ?? existingAnimal ?? HumanoidForm(humanoid, genome.FormVariant) ?? HumanoidForm(humanoid, 0);
        if (form == null)
            return false;

        if (!animal)
        {
            genome.FormVariant = form.Variant;
            return true;
        }

        return existingAnimal == form || ChangeForm(patient, form.Animal, null, lab) != null;
    }

    private EntityUid? ChangeForm(EntityUid patient, EntProtoId body, SpeciesPrototype? species,
        Entity<GeneticsWorkbenchComponent>? lab = null)
    {
        if (ReadGenome(patient, includeLineage: true) is not { } record ||
            RemodelBody(lab, patient, body) is not { } transformed)
            return null;

        var previous = Comp<GenomeComponent>(patient);
        var dormant = previous.DormantHumanoid;
        var identity = previous.AnimalIdentity;
        if (species != null && dormant == null && AnimalForm(patient) != null && MetaData(patient).EntityPrototype is { } animal)
            identity = (animal.ID, record.Label);
        GetGenome(transformed).AnimalIdentity = identity;
        var appearanceSpecies = dormant?.Species ?? record.Species;
        if (species != null && record.HasAppearance)
        {
            if (appearanceSpecies?.Id == species.ID)
            {
                ApplyLook(transformed, record);
                _scale.SetSpriteScale(transformed, record.Proportions);
            }
            else
                ApplyCrossSpeciesAppearance(transformed, species, record);
        }
        ApplyIdentity(transformed, species == null ? record : dormant ?? record, rename: species != null);
        ApplyStructural(transformed, record, onlyPublic: false, issueTransmitter: true,
            keepNative: species != null && species.ID != record.Species?.Id);
        if (species == null && identity is { } native && native.Prototype == body.Id)
        {
            RemComp<Content.Shared.NameIdentifier.NameIdentifierComponent>(transformed);
            _meta.SetEntityName(transformed, native.Name);
        }
        if (species == null && record.HasAppearance)
            GetGenome(transformed).DormantHumanoid = dormant ?? record;
        ExpressInheritedLineage(transformed, record.Lineage);
        TransferCondition(patient, transformed);
        TransferHeadOccupants(patient, transformed);
        SeedTransformedTissues(transformed);
        DropWornEquipment(patient, lab is { } machine ? Transform(machine).Coordinates : Transform(transformed).Coordinates);

        if (TryComp<GhostRoleComponent>(patient, out var role))
            _formGhostRoles.UnregisterGhostRole((patient, role));

        RemComp<PolymorphedEntityComponent>(transformed);
        PlayFormAnimation(patient, transformed);
        QueueDel(patient);
        return transformed;
    }

    private void DropWornEquipment(EntityUid patient, EntityCoordinates drop)
    {
        if (_cranialInventory.TryGetContainerSlotEnumerator(patient, out var slots))
        {
            while (slots.NextItem(out var item, out var slot))
            {
                if (_cranialInventory.TryUnequip(patient, slot.Name, silent: true, force: true))
                    _transform.SetCoordinates(item, drop);
            }
        }
    }

    private void SeedTransformedTissues(EntityUid patient)
    {
        if (!HasComp<HumanoidAppearanceComponent>(patient) || !TryComp<BodyComponent>(patient, out var body))
            return;

        foreach (var organ in _body.GetBodyOrgans(patient, body))
            _grafts.Mark(organ.Id, patient);

        _grafts.SeedNativeCells(patient);
    }
}
