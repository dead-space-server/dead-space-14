// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Surgery;
using Content.Server.DeadSpace.OrganPrinter;
using Content.Shared.Body.Organ;
using Content.Shared.Interaction;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Forensics.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Prototypes;
using Content.Shared.Body.Systems;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticCatalystComponent : Component;

[RegisterComponent]
public sealed partial class GeneticOrderComponent : Component
{
    internal TissueOrder? Order;
}

internal sealed record TissueOrder(EntProtoId Product, EntProtoId? Child, string Slot, BodyPartType ChildType,
    Guid Recipient, string Species, string Name, string Dna, Color Skin, GenomeRecord? Shell = null, EntityUid? Voice = null,
    PlantRecovery? Recovery = null);

public sealed partial class GeneticsSystem
{
    [Dependency] private OrganPrinterSystem _incubator = default!;
    private const string ScaffoldTrait = "GeneticsMorphogenicScaffold";

    [Dependency] private IComponentFactory _components = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SurgeryGraftSystem _grafts = default!;

    internal string? PayForGrowth(EntityUid lab, EntityUid? patient, GenomeAnatomy? target)
    {
        if (target is not { } goal)
            return null;

        var current = patient is { } body && CanRewriteAnatomy(body)
            ? MeasureAnatomy(body) : new GenomeAnatomy(2, 2);
        var count = Math.Max(0, goal.Arms - Math.Max(2, current.Arms)) +
                    Math.Max(0, goal.Legs - Math.Max(2, current.Legs));
        var cost = 13 * count + 18 * Math.Max(0, goal.Heads - Math.Max(1, current.Heads));
        return cost == 0 ? null : _incubator.Reserve(lab, cost, null);
    }

    private string GrowGraft(Entity<GeneticsWorkbenchComponent> ent, EntityUid operatorUid, EntityUid patient, HumanoidVisualLayers layer)
    {
        if (_timing.CurTime < ent.Comp.NextPrint)
            return "genetics-print-cooling";

        var (type, symmetry) = layer switch
        {
            HumanoidVisualLayers.LArm => (BodyPartType.Arm, BodyPartSymmetry.Left),
            HumanoidVisualLayers.RArm => (BodyPartType.Arm, BodyPartSymmetry.Right),
            HumanoidVisualLayers.LHand => (BodyPartType.Hand, BodyPartSymmetry.Left),
            HumanoidVisualLayers.RHand => (BodyPartType.Hand, BodyPartSymmetry.Right),
            HumanoidVisualLayers.LLeg => (BodyPartType.Leg, BodyPartSymmetry.Left),
            HumanoidVisualLayers.RLeg => (BodyPartType.Leg, BodyPartSymmetry.Right),
            HumanoidVisualLayers.LFoot => (BodyPartType.Foot, BodyPartSymmetry.Left),
            HumanoidVisualLayers.RFoot => (BodyPartType.Foot, BodyPartSymmetry.Right),
            _ => (BodyPartType.Other, BodyPartSymmetry.None),
        };

        if (type == BodyPartType.Other || !IsSubject(patient) ||
            !TryComp<HumanoidAppearanceComponent>(patient, out var appearance) ||
            !TryComp<BodyComponent>(patient, out var body) || body.Prototype is not { } bodyId ||
            !_prototypes.TryIndex(bodyId, out var bodyPlan) || SurgerySpeciesPrototype.IsMachine(_prototypes, appearance.Species.Id))
            return "genetics-culture-invalid";

        foreach (var slot in bodyPlan.Slots.Values)
        {
            if (slot.Part is not { } partId || !_prototypes.TryIndex(partId, out var prototype) ||
                !prototype.TryComp<BodyPartComponent>(out var part, _components) ||
                part.PartType != type || part.Symmetry != symmetry)
                continue;

            EntProtoId? child = null;
            var slotName = string.Empty;
            var distal = BodyPartType.Other;
            foreach (var childId in slot.Connections)
            {
                if (!bodyPlan.Slots.TryGetValue(childId, out var childSlot) || childSlot.Part is not { } childProto ||
                    !_prototypes.TryIndex(childProto, out var childType) ||
                    !childType.TryComp<BodyPartComponent>(out var childPart, _components) ||
                    childPart.PartType is not (BodyPartType.Hand or BodyPartType.Foot))
                    continue;

                child = childProto;
                slotName = childId;
                distal = childPart.PartType;
                break;
            }

            var order = new TissueOrder(partId, child, slotName, distal, GetGenome(patient).Recipient,
                appearance.Species.Id, Name(patient), CompOrNull<DnaComponent>(patient)?.DNA ?? string.Empty, appearance.SkinColor);
            var cost = (type is BodyPartType.Arm or BodyPartType.Leg ? 8 : 5) + (child == null ? 0 : 5) + 2;
            if (_incubator.Reserve(ent, cost, order) is { } reason)
                return reason;

            _logs.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(operatorUid)} ordered {partId} for {ToPrettyString(patient)} using {cost} biomass");
            return "genetics-culture-ready";
        }

        return "genetics-culture-invalid";
    }

    private EntityUid CulturePart(EntProtoId prototype, EntityCoordinates coordinates, EntityUid patient, HumanoidAppearanceComponent appearance)
    {
        var limb = SpawnAtPosition(prototype.Id, coordinates);
        _grafts.MarkCulture(limb, appearance.Species.Id, Name(patient), CompOrNull<DnaComponent>(patient)?.DNA ?? string.Empty,
            GetGenome(patient).Recipient, appearance.SkinColor);
        return limb;
    }

    internal void FinishTissue(EntityUid part, TissueOrder order)
    {
        if (order.Recovery is { } recovery && order.Shell is { } donor)
        {
            FinishRecovery(part, recovery, donor, order.Name);
            return;
        }

        if (order.Voice is { } voice)
        {
            FinishVoiceBrain(part, voice);
            return;
        }

        if (order.Shell is { } template)
        {
            FinishShell(part, template);
            return;
        }

        _grafts.MarkCulture(part, order.Species, order.Name, order.Dna, order.Recipient, order.Skin);
        if (order.Child is not { } childId)
            return;

        var child = SpawnAtPosition(childId, Transform(part).Coordinates);
        _grafts.MarkCulture(child, order.Species, order.Name, order.Dna, order.Recipient, order.Skin);
        _body.TryCreatePartSlotAndAttach(part, order.Slot, child, order.ChildType);
    }

    private bool TryAdaptTissue(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        var tail = CompOrNull<SurgeryAppendageComponent>(args.Used);
        if (args.Handled || !HasComp<OrganComponent>(args.Used) && !HasComp<BodyPartComponent>(args.Used) &&
            tail is not { Appendage: "Tail" } || !CanOperate(lab, GeneticsUiKey.Laboratory, args.User))
            return false;

        args.Handled = true;
        if (Subject(lab) is not { } patient || !IsSubject(patient) ||
            !TryComp<HumanoidAppearanceComponent>(patient, out var look) ||
            SurgerySpeciesPrototype.IsMachine(_prototypes, look.Species.Id) ||
            tail != null && !SurgeryAppendagePrototype.Allowed(_prototypes, EntityManager, patient, tail.Appendage) ||
            !_grafts.TryOrigin(args.Used, out var species, out _, out _) ||
            SurgerySpeciesPrototype.IsMachine(_prototypes, species) ||
            !_grafts.Accepts(patient, args.Used, false) || EntityManager.System<SurgeryOrganFreshSystem>().Spoil(args.Used) >= 1)
        {
            _popup.PopupEntity(Loc.GetString("genetics-incubator-invalid"), lab, args.User);
            return true;
        }

        var recipient = GetGenome(patient).Recipient;
        if (_grafts.Adapted(patient, args.Used))
        {
            _popup.PopupEntity(Loc.GetString("genetics-incubator-duplicate"), lab, args.User);
            return true;
        }

        if (_incubator.Reserve(lab, 2, null) is { } error)
        {
            _popup.PopupEntity(Loc.GetString(error), lab, args.User);
            return true;
        }

        EnsureComp<TissueAdaptationComponent>(args.Used).Recipient = recipient;
        _popup.PopupEntity(Loc.GetString("genetics-incubator-adapted", ("patient", Name(patient))), lab, args.User);
        _logs.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.User)} adapted {ToPrettyString(args.Used)} for {ToPrettyString(patient)}");
        return true;
    }
}
