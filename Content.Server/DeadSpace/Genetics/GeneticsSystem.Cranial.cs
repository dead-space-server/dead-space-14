// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Surgery;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Events;
using Content.Server.Mind;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Prototypes;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Clothing.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Changeling.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.DoAfter;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs;
using Content.Shared.Movement.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private MindSystem _cranialMind = default!;
    [Dependency] private SharedEyeSystem _cranialEye = default!;
    [Dependency] private SharedViewSubscriberSystem _cranialViews = default!;
    [Dependency] private BlindableSystem _cranialVision = default!;
    [Dependency] private InventorySystem _cranialInventory = default!;
    [Dependency] private SurgerySystem _cranialSurgery = default!;

    private void InitializeCranialAnatomy()
    {
        SubscribeLocalEvent<GenomeComponent, BrainMindTransferAttemptEvent>(OnCranialBrainMove);
        SubscribeLocalEvent<GenomeComponent, GeneticPrimaryHeadFailureEvent>(OnCranialFailure);
        SubscribeLocalEvent<GenomeComponent, MobStateChangedEvent>(OnCranialMobState);
        SubscribeLocalEvent<GenomeComponent, TransformSpeakerNameEvent>(OnCranialSpeech);
        SubscribeLocalEvent<GenomeComponent, GetVerbsEvent<AlternativeVerb>>(OnCranialVerbs);
        SubscribeLocalEvent<GenomeComponent, CranialProcedureEvent>(OnCranialProcedure);
        SubscribeLocalEvent<GenomeComponent, CranialEyewearEvent>(OnCranialEyewear);
        SubscribeLocalEvent<GenomeComponent, DidEquipEvent>(OnPromotedHeadEquip);
        SubscribeLocalEvent<GenomeComponent, GetEyeProtectionEvent>(OnPromotedHeadEyeProtection);
        SubscribeLocalEvent<GeneticSecondaryHeadComponent, GhostRoleAvailabilityEvent>(OnHeadRoleAvailability);
        SubscribeLocalEvent<GeneticSecondaryHeadComponent, PlayerDetachedEvent>(OnHeadPlayerDetached);
    }

    private EntityUid[] AttachedHeads(EntityUid body)
    {
        return _body.GetBodyChildrenOfType(body, BodyPartType.Head)
            .Where(part => part.Component.Body == body).Select(part => part.Id).ToArray();
    }

    private void GrowHeadOrgans(EntityUid head, BodyPrototypeSlot slot, EntityCoordinates coordinates)
    {
        foreach (var (organSlot, prototype) in slot.Organs)
        {
            _body.TryCreateOrganSlot(head, organSlot, out _);
            var organ = SpawnAtPosition(prototype, coordinates);
            if (!_body.InsertOrgan(head, organ, organSlot))
                QueueDel(organ);
        }
    }

    private void RefreshCranialAnatomy(EntityUid body, GenomeComponent genome, GeneticPhenotypeComponent phenotype)
    {
        var attached = AttachedHeads(body);
        var primary = phenotype.PrimaryHead;
        if (primary == null || !attached.Contains(primary.Value) || genome.InactiveHeads.Contains(primary.Value))
        {
            primary = attached.Where(head => !genome.InactiveHeads.Contains(head))
                .OrderBy(head => genome.ExtraParts.ContainsValue(head)).Select(head => (EntityUid?) head).FirstOrDefault();
        }

        foreach (var head in attached)
        {
            foreach (var organ in _body.GetPartOrgans(head))
            {
                if (HasComp<BrainComponent>(organ.Id))
                    genome.HeadBrains[organ.Id] = head;
            }
        }

        var secondary = attached.Where(head => head != primary && !genome.InactiveHeads.Contains(head)).ToList();
        if (!_mobs.IsDead(body))
        {
            foreach (var head in secondary)
                ConnectSecondaryHead(body, head);
        }

        if (primary == phenotype.PrimaryHead && secondary.SequenceEqual(phenotype.SecondaryHeads))
            return;

        phenotype.PrimaryHead = primary;
        phenotype.SecondaryHeads = secondary;
        Dirty(body, phenotype);
    }

    private void ConnectSecondaryHead(EntityUid body, EntityUid head)
    {
        if (TryComp<GeneticSecondaryHeadComponent>(head, out var existing) && existing.Body == body)
            return;

        var link = EnsureComp<GeneticSecondaryHeadComponent>(head);
        link.Body = body;
        Dirty(head, link);
        EnsureComp<BlockMovementComponent>(head);
        EnsureComp<ContentEyeComponent>(head);
        EnsureComp<BlindableComponent>(head);
        var eye = EnsureComp<EyeComponent>(head);
        _cranialEye.SetTarget(head, body, eye);
        _cranialEye.SetDrawFov(head, true, eye);
        var inventory = EnsureComp<InventoryComponent>(head);
        _cranialInventory.SetTemplateId((head, inventory), "GeneticsSecondaryHead");
        EnsureComp<GhostTakeoverAvailableComponent>(head);
        var role = EnsureComp<GhostRoleComponent>(head);
        role.RoleName = "genetics-head-role-name";
        role.RoleDescription = "genetics-head-role-description";
        role.RoleRules = "genetics-head-role-rules";
    }

    private void OnHeadRoleAvailability(Entity<GeneticSecondaryHeadComponent> ent, ref GhostRoleAvailabilityEvent args)
    {
        if (ent.Comp.Body is not { } body || _mobs.IsDead(body) ||
            !TryComp<BodyPartComponent>(ent, out var part) || part.Body != body)
            args.Cancel();
    }

    private void OnHeadPlayerDetached(Entity<GeneticSecondaryHeadComponent> ent, ref PlayerDetachedEvent args)
    {
        if (ent.Comp.Body is { } body)
            _cranialViews.RemoveViewSubscriber(body, args.Player);
    }

    private void ReleaseSecondaryHead(EntityUid head, bool killOccupant)
    {
        RemComp<GhostRoleComponent>(head);
        RemComp<GhostTakeoverAvailableComponent>(head);
        RemComp<GeneticSecondaryHeadComponent>(head);
        RemComp<BlockMovementComponent>(head);
        if (TryComp<EyeComponent>(head, out var eye))
            _cranialEye.SetTarget(head, null, eye);
        if (killOccupant && _cranialMind.TryGetMind(head, out var mindId, out var mind))
            _cranialMind.TransferTo(mindId, null, ghostCheckOverride: true, mind: mind);
    }

    private void HeadDetached(Entity<GenomeComponent> body, EntityUid head)
    {
        if (TerminatingOrDeleted(body) || !TryComp<GeneticPhenotypeComponent>(body, out var phenotype))
            return;

        if (head != phenotype.PrimaryHead)
        {
            if (HasComp<GeneticSecondaryHeadComponent>(head))
                ReleaseSecondaryHead(head, killOccupant: true);
            return;
        }

        if (!PromoteHead(body, head, phenotype) && !HasComp<Content.Shared.DeadSpace.Changeling.ChangelingEvolutionComponent>(body) &&
            TryComp<LimbBodyComponent>(body, out var limbs) && limbs.HeadVital)
            _wounds.KillByLimbs(body, limbs);
    }

    private bool PromoteHead(Entity<GenomeComponent> body, EntityUid departed, GeneticPhenotypeComponent phenotype)
    {
        if (_mobs.IsDead(body))
            return false;

        var remaining = AttachedHeads(body).Where(head => head != departed && !body.Comp.InactiveHeads.Contains(head))
            .OrderByDescending(head => _cranialMind.TryGetMind(head, out _, out _)).Select(head => (EntityUid?) head).FirstOrDefault();
        if (remaining is not { } successor)
            return false;

        if (_cranialMind.TryGetMind(successor, out var guest, out var guestMind))
        {
            if (_cranialMind.TryGetMind(body, out var original, out var originalMind))
                _cranialMind.TransferTo(original, null, ghostCheckOverride: true, mind: originalMind);
            _cranialMind.TransferTo(guest, body.Owner, ghostCheckOverride: true, mind: guestMind);
        }

        var eyeDamage = CompOrNull<BlindableComponent>(successor)?.EyeDamage ?? 0;
        ReleaseSecondaryHead(successor, killOccupant: false);

        phenotype.PrimaryHead = successor;
        body.Comp.InactiveHeads.Add(departed);
        _wounds.InheritCranialSurgerySite(body, eyeDamage);
        PromoteHeadEquipment(body, phenotype, successor);
        RefreshCranialAnatomy(body, body.Comp, phenotype);
        Dirty(body, phenotype);
        return true;
    }

    private void OnPromotedHeadEquip(Entity<GenomeComponent> body, ref DidEquipEvent args)
    {
        if (args.Slot == "eyes" && CompOrNull<GeneticPhenotypeComponent>(body)?.PrimaryHead is { } primary)
            _cranialInventory.TryUnequip(primary, "eyes", silent: true, force: true);
    }

    private void OnPromotedHeadEyeProtection(Entity<GenomeComponent> body, ref GetEyeProtectionEvent args)
    {
        if (CompOrNull<GeneticPhenotypeComponent>(body)?.PrimaryHead is { } primary)
            RaiseLocalEvent(primary, args);
    }

    private void OnCranialBrainMove(Entity<GenomeComponent> body, ref BrainMindTransferAttemptEvent args)
    {
        if (!TryComp<GeneticPhenotypeComponent>(body, out var phenotype) ||
            !body.Comp.HeadBrains.TryGetValue(args.Brain, out var head))
            return;

        if (head == phenotype.PrimaryHead)
        {
            if (PromoteHead(body, head, phenotype))
                args.Cancelled = true;
            return;
        }

        if (phenotype.PrimaryHead == null && AttachedHeads(body).Length == 0)
            return;

        args.Cancelled = true;
        if (HasComp<GeneticSecondaryHeadComponent>(head))
        {
            body.Comp.InactiveHeads.Add(head);
            ReleaseSecondaryHead(head, killOccupant: true);
            RefreshCranialAnatomy(body, body.Comp, phenotype);
        }
    }

    private void TransferHeadOccupants(EntityUid previousBody, EntityUid newBody)
    {
        if (!TryComp<GeneticPhenotypeComponent>(previousBody, out var previous))
            return;

        var current = CompOrNull<GeneticPhenotypeComponent>(newBody)?.SecondaryHeads ?? [];
        for (var index = 0; index < previous.SecondaryHeads.Count; index++)
        {
            var oldHead = previous.SecondaryHeads[index];
            var newHead = index < current.Count ? current[index] : (EntityUid?) null;
            if (_cranialInventory.TryUnequip(oldHead, "eyes", out var glasses, silent: true, force: true) &&
                (newHead == null || !_cranialInventory.TryEquip(newHead.Value, glasses.Value, "eyes", silent: true, force: true)))
                _transform.SetCoordinates(glasses.Value, Transform(newBody).Coordinates);

            if (_cranialMind.TryGetMind(oldHead, out var occupant, out var mind))
            {
                var destination = newHead ?? SpawnAtPosition("MobObserver", Transform(newBody).Coordinates);
                _cranialMind.TransferTo(occupant, destination, ghostCheckOverride: true, mind: mind);
            }
            ReleaseSecondaryHead(oldHead, killOccupant: false);
        }
    }

    private void OnCranialFailure(Entity<GenomeComponent> body, ref GeneticPrimaryHeadFailureEvent args)
    {
        if (TryComp<GeneticPhenotypeComponent>(body, out var phenotype) && phenotype.PrimaryHead is { } primary)
            args.Handled = PromoteHead(body, primary, phenotype);
    }

    private void OnCranialMobState(Entity<GenomeComponent> body, ref MobStateChangedEvent args)
    {
        if (!TryComp<GeneticPhenotypeComponent>(body, out var phenotype) || TerminatingOrDeleted(body))
            return;

        if (args.NewMobState == MobState.Dead)
        {
            foreach (var head in phenotype.SecondaryHeads)
                ReleaseSecondaryHead(head, killOccupant: true);
        }
        else if (args.OldMobState == MobState.Dead)
            RefreshCranialAnatomy(body, body.Comp, phenotype);
    }

    private void OnCranialSpeech(Entity<GenomeComponent> body, ref TransformSpeakerNameEvent args)
    {
        if (TryComp<GeneticPhenotypeComponent>(body, out var phenotype) &&
            phenotype.SecondaryHeads.Any(head => _cranialMind.TryGetMind(head, out _, out _)))
            args.SpeechVerb = "GeneticsUnison";
    }

    private void OnCranialVerbs(Entity<GenomeComponent> body, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null ||
            !TryComp<GeneticPhenotypeComponent>(body, out var phenotype))
            return;

        var user = args.User;
        if (phenotype.PrimaryHead is { } primary && _cranialInventory.TryGetSlotEntity(primary, "eyes", out _))
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("genetics-head-remove-eyes-wear", ("number", 1)),
                Act = () => StartCranialEyewear(user, body.Owner, primary, null),
            });
        }

        for (var index = 0; index < phenotype.SecondaryHeads.Count; index++)
        {
            var head = phenotype.SecondaryHeads[index];
            var number = index + 2;
            var (owner, slot) = HeadEyewearSlot(body, phenotype, head);
            if (args.Using is { } held && TryComp<ClothingComponent>(held, out var clothing) &&
                (clothing.Slots & SlotFlags.EYES) != 0 && !_cranialInventory.TryGetSlotEntity(owner, slot, out _))
            {
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("genetics-head-equip-eyes", ("number", number)),
                    Act = () => StartCranialEyewear(user, body.Owner, head, held),
                });
            }

            if (_cranialInventory.TryGetSlotEntity(owner, slot, out _))
            {
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("genetics-head-remove-eyes-wear", ("number", number)),
                    Act = () => StartCranialEyewear(user, body.Owner, head, null),
                });
            }

            if (args.Using is not { } tool || !TryComp<SurgeryToolComponent>(tool, out var surgery) ||
                !_cranialSurgery.CanOperateOnGeneticHead(args.User, body.Owner))
                continue;

            if (surgery.Verbs.Contains(SurgeryVerbKind.Amputate))
                AddCranialOperation(args, body, head, number, tool, false);
            if (surgery.Verbs.Contains(SurgeryVerbKind.Extract) && CompOrNull<BlindableComponent>(head)?.IsBlind == false)
                AddCranialOperation(args, body, head, number, tool, true);
        }
    }

    private void StartCranialEyewear(EntityUid user, EntityUid body, EntityUid head, EntityUid? glasses)
    {
        var job = new CranialEyewearEvent(GetNetEntity(head), glasses != null);
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(3), job, body, target: body,
            used: glasses)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnCranialEyewear(Entity<GenomeComponent> body, ref CranialEyewearEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetEntity(args.Head, out var head) ||
            !TryComp<BodyPartComponent>(head, out var part) || part.Body != body.Owner ||
            CompOrNull<GeneticPhenotypeComponent>(body)?.PrimaryHead == head && args.Equip)
            return;

        args.Handled = true;
        var (owner, slot) = HeadEyewearSlot(body, Comp<GeneticPhenotypeComponent>(body), head.Value);
        if (args.Equip)
        {
            if (args.Used is { } item && _hands.TryGetActiveItem(args.User, out var held) && held == item &&
                TryComp<ClothingComponent>(item, out var clothing) && (clothing.Slots & SlotFlags.EYES) != 0)
                _cranialInventory.TryEquip(owner, item, slot, force: true);
        }
        else if (_cranialInventory.TryUnequip(owner, slot, out var item, force: true))
        {
            _hands.PickupOrDrop(args.User, item.Value);
        }
    }

    private (EntityUid Owner, string Slot) HeadEyewearSlot(EntityUid body, GeneticPhenotypeComponent phenotype, EntityUid head)
    {
        var netHead = GetNetEntity(head);
        foreach (var part in phenotype.HitParts)
        {
            if (part.Zone != LimbZone.Head || part.Entity != netHead)
                continue;

            var slot = new GeneticEquipmentSlot("eyes", part.Index).Name;
            if (_cranialInventory.TryGetSlot(body, slot, out _) &&
                !_cranialInventory.TryGetSlotEntity(head, "eyes", out _))
                return (body, slot);
        }

        return (head, "eyes");
    }

    private void PromoteHeadEquipment(EntityUid body, GeneticPhenotypeComponent phenotype, EntityUid head)
    {
        var netHead = GetNetEntity(head);
        var index = phenotype.HitParts.FindIndex(part => part.Zone == LimbZone.Head && part.Entity == netHead);
        foreach (var slot in GeneticEquipmentSlot.HeadSlots)
        {
            _cranialInventory.TryUnequip(body, slot, silent: true, force: true);
            if (index >= 0 && _cranialInventory.TryUnequip(body,
                    new GeneticEquipmentSlot(slot, phenotype.HitParts[index].Index).Name, out var item, silent: true, force: true))
                _cranialInventory.TryEquip(body, item.Value, slot, silent: true, force: true);
        }
    }

    private void AddCranialOperation(GetVerbsEvent<AlternativeVerb> args, EntityUid body, EntityUid head,
        int number, EntityUid tool, bool eyes)
    {
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(eyes ? "genetics-head-extract-eyes" : "genetics-head-amputate", ("number", number)),
            Act = () =>
            {
                var job = new CranialProcedureEvent(GetNetEntity(head), eyes);
                _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, TimeSpan.FromSeconds(eyes ? 6 : 12),
                    job, body, target: body, used: tool)
                {
                    BreakOnMove = true,
                    BreakOnHandChange = true,
                    NeedHand = true,
                });
            },
        });
    }

    private void OnCranialProcedure(Entity<GenomeComponent> body, ref CranialProcedureEvent args)
    {
        if (args.Cancelled || args.Handled || !_cranialSurgery.CanOperateOnGeneticHead(args.User, body.Owner) ||
            !TryGetEntity(args.Head, out var head) ||
            !TryComp<GeneticSecondaryHeadComponent>(head, out var link) || link.Body != body.Owner)
            return;

        args.Handled = true;
        if (args.Eyes)
        {
            if (_containers.TryGetContainer(head.Value, SharedBodySystem.GetOrganContainerId("eyes"), out var container) &&
                container is ContainerSlot { ContainedEntity: { } organ } && _body.RemoveOrgan(organ))
                _hands.PickupOrDrop(args.User, organ);
            if (TryComp<BlindableComponent>(head, out var eye))
                _cranialVision.AdjustEyeDamage((head.Value, eye), eye.MaxDamage);
            return;
        }

        _wounds.SeverPart(body.Owner, LimbZone.Head, head);
    }
}
