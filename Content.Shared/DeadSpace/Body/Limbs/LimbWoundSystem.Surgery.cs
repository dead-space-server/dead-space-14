// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Runtime.InteropServices;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Prototypes;
using Content.Shared.Body.Systems;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Interaction.Components;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Kitchen.Components;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Stacks;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Body.Limbs;

public sealed partial class LimbWoundSystem
{
    private Vector2? _dropAt;

    public bool ApplyEdit(EntityUid body, LimbZone zone, in LimbEdit edit)
    {
        if (!LimbWoundRules.IsBody(zone) || !TryComp<LimbBodyComponent>(body, out var limbs))
            return false;

        EnsureZones(limbs);
        var index = LimbWoundRules.Index(zone);
        var zones = CollectionsMarshal.AsSpan(limbs.Zones);
        if ((uint) index >= (uint) zones.Length)
            return false;

        ref var state = ref zones[index];
        if (state.Severed && !edit.ClearSevered)
            return false;

        state.Flesh = edit.SetFlesh ? MathF.Max(0f, edit.Flesh) : MathF.Max(0f, state.Flesh + edit.Flesh);
        state.Bone = edit.SetBone ? MathF.Max(0f, edit.Bone) : MathF.Max(0f, state.Bone + edit.Bone);
        state.Skin = edit.ClearBurn ? 0f : MathF.Max(0f, state.Skin + edit.Skin);
        if (edit.ClearBurn)
        {
            state.Heat = 0f;
            state.Caustic = 0f;
            state.Fire = 0f;
        }
        state.Bleed = edit.SetBleed ? MathF.Max(0f, edit.Bleed) : MathF.Max(0f, state.Bleed + edit.Bleed);
        if (limbs.Soft)
        {
            state.Bone = 0f;
            state.Bleed = 0f;
        }
        if (!limbs.Bleeds)
            state.Bleed = 0f;
        state.Scar = Math.Max(0, state.Scar + edit.Scar);
        var cap = LimbWoundRules.HealthFor(zone, limbs);
        state.Health = edit.SetHealth
            ? Math.Clamp(edit.Health, 0f, cap)
            : Math.Clamp(state.Health + edit.Health, 0f, cap);

        if (edit.SetAtrophy)
            state.Atrophied = true;
        else if (state.Health > 0f)
            state.Atrophied = false;
        if (edit.SetEmbedded)
            state.Embedded = edit.Embedded;
        if (edit.ClearEmbedded)
            state.Embedded = false;
        if (edit.ClearSkinBare)
            state.SkinBare = false;
        if (edit.ClearSevered)
            state.Severed = false;

        if (!edit.KeepLedger && !state.Severed && !state.Atrophied && state.Health >= cap - 0.05f)
            ClearStrikeLedger(body, limbs, ref state);

        if (zone == LimbZone.Torso)
        {
            var whistle = LimbWoundRules.RibBreath(state.Bone, state.Flesh) > 0f;
            limbs.LungWhistle = whistle;
            if (whistle)
                EnsureComp<LimbWhistleComponent>(body);
            else
                RemComp<LimbWhistleComponent>(body);
        }

        Dirty(body, limbs);
        ApplyLife(body, limbs);
        _movement.RefreshMovementSpeedModifiers(body);
        RefreshActive(body, limbs);
        return true;
    }

    public bool SplintZone(EntityUid body, LimbZone zone)
    {
        if (!LimbWoundRules.IsBody(zone) || !TryComp<LimbBodyComponent>(body, out var limbs))
            return false;

        EnsureZones(limbs);
        var index = LimbWoundRules.Index(zone);
        var zones = CollectionsMarshal.AsSpan(limbs.Zones);
        if ((uint) index >= (uint) zones.Length || zones[index].Severed)
            return false;

        LimbWoundRules.Splint(ref zones[index]);
        if (!zones[index].Splinted)
            return false;

        Dirty(body, limbs);
        _movement.RefreshMovementSpeedModifiers(body);
        RefreshActive(body, limbs);
        return true;
    }

    private void ClearStrikeLedger(EntityUid body, LimbBodyComponent limbs, ref LimbZoneState state)
    {
        if (_net.IsClient)
            return;

        var heal = new DamageSpecifier();
        Take(heal, "Blunt", ref state.HitBlunt);
        Take(heal, "Slash", ref state.HitSlash);
        Take(heal, "Piercing", ref state.HitPierce);
        Take(heal, "Heat", ref state.HitHeat);
        Take(heal, "Caustic", ref state.HitCaustic);
        Take(heal, "Bloodloss", ref state.HitBlood);
        if (heal.DamageDict.Count == 0)
            return;

        limbs.LedgerSilence++;
        _damage.TryChangeDamage(body, heal, ignoreResistances: true, interruptsDoAfters: false, ignoreGlobalModifiers: true);
        limbs.LedgerSilence--;
    }

    private static void Take(DamageSpecifier heal, string type, ref float have)
    {
        if (have <= 0.01f)
            return;

        heal.DamageDict[type] = FixedPoint2.New(-have);
        have = 0f;
    }

    public bool ApplyOrganEdit(EntityUid body, LimbOrgan organ, in LimbOrganEdit edit)
    {
        if (!TryComp<LimbBodyComponent>(body, out var limbs))
            return false;

        var bit = (LimbOrganMask) (1 << (int) organ);
        if ((limbs.Present & bit) == 0)
            return false;

        EnsureOrgans(limbs);
        var index = (int) organ;
        if ((uint) index >= (uint) limbs.Organs.Count)
            return false;

        var state = limbs.Organs[index];
        var torn = state.Ruptured;
        state.Damage = edit.SetDamage
            ? MathF.Max(0f, edit.Damage)
            : MathF.Max(0f, state.Damage + edit.Damage);
        if (edit.SetRuptured)
        {
            state.Ruptured = edit.Ruptured;
            if (edit.Ruptured)
                state.BleedStopped = false;
        }
        if (edit.SetBleedStopped)
            state.BleedStopped = edit.BleedStopped;
        if (edit.SetMissing)
            state.Missing = edit.Missing;
        limbs.Organs[index] = state;
        if (!torn && state.Ruptured && !state.Missing && limbs.Soft && organ == LimbOrgan.Core)
        {
            var rupture = new LimbBrainRuptureEvent();
            RaiseLocalEvent(body, ref rupture);
        }

        if (organ == LimbOrgan.Eyes && edit.EyesGone != 0)
        {
            limbs.EyesGone = (byte) Math.Clamp(limbs.EyesGone + edit.EyesGone, 0, 2);
            if (TryComp<BlindableComponent>(body, out var blind))
            {
                var target = LimbWoundRules.Vision(limbs.EyesGone, limbs.EyeBurn);
                var delta = target - blind.EyeDamage;
                if (delta != 0)
                    _blind.AdjustEyeDamage((body, blind), delta);
            }
        }

        Dirty(body, limbs);
        ApplyLife(body, limbs);
        RefreshActive(body, limbs);
        return true;
    }

    public bool Amputate(EntityUid body, LimbZone zone, Vector2? at = null)
    {
        if (_net.IsClient || !LimbWoundRules.CanSever(zone) || !TryComp<LimbBodyComponent>(body, out var limbs))
            return false;

        EnsureZones(limbs);
        var index = LimbWoundRules.Index(zone);
        if ((uint) index >= (uint) limbs.Zones.Count || limbs.Zones[index].Severed)
            return false;

        _dropAt = at;
        DropZone(body, limbs, zone);
        _dropAt = null;
        return true;
    }

    public void ClearInsides(EntityUid body, LimbBodyComponent? limbs = null)
    {
        if (!Resolve(body, ref limbs, false))
            return;

        EnsureZones(limbs);
        EnsureOrgans(limbs);
        var zones = CollectionsMarshal.AsSpan(limbs.Zones);
        var count = Math.Min(zones.Length, LimbWoundRules.BodyZoneCount);
        for (var i = 0; i < count; i++)
        {
            if (zones[i].Severed)
                continue;

            zones[i] = new LimbZoneState { Health = LimbWoundRules.HealthFor((LimbZone) i, limbs) };
        }

        for (var i = 0; i < limbs.Organs.Count && i < LimbOrganRules.Count; i++)
        {
            var state = limbs.Organs[i];
            state.Damage = 0f;
            state.Ruptured = false;
            state.Missing = false;
            state.BleedStopped = false;
            limbs.Organs[i] = state;
        }

        limbs.Present = LimbOrganMask.Standard;
        if (TryComp<HumanoidAppearanceComponent>(body, out var look)
            && _proto.TryIndex<LimbSpeciesPrototype>(look.Species, out var profile))
            limbs.Present = LimbSpeciesRules.Mask(profile.Organs);

        limbs.EarsGone = false;
        limbs.Ears = 0f;
        limbs.EyesGone = 0;
        limbs.Mouth = 0f;
        limbs.EyeBurn = 0f;
        limbs.LungWhistle = false;
        limbs.BoneMend = 0f;
        RemComp<LimbWhistleComponent>(body);
        if (TryComp<BlindableComponent>(body, out var blind) && blind.EyeDamage != 0)
            _blind.AdjustEyeDamage((body, blind), -blind.EyeDamage);
        Dirty(body, limbs);
        ApplyLife(body, limbs);
        _movement.RefreshMovementSpeedModifiers(body);
        RefreshActive(body, limbs);
    }

    public bool HasPart(EntityUid body, LimbZone zone)
    {
        var type = PartType(zone);
        if (type == null || !TryComp<BodyComponent>(body, out var bodyComp))
            return false;

        var symmetry = Symmetry(zone);
        foreach (var part in _body.GetBodyChildrenOfType(body, type.Value, bodyComp))
        {
            if (symmetry == BodyPartSymmetry.None || part.Component.Symmetry == symmetry)
                return true;
        }

        return false;
    }

    public bool TryRegrowZone(EntityUid body, LimbZone zone, float healthFraction = 0.08f)
    {
        if (_net.IsClient || !LimbWoundRules.CanSever(zone) || !TryComp<LimbBodyComponent>(body, out var limbs))
            return false;

        EnsureZones(limbs);
        var index = LimbWoundRules.Index(zone);
        var zones = CollectionsMarshal.AsSpan(limbs.Zones);
        if ((uint) index >= (uint) zones.Length || !zones[index].Severed)
            return false;

        if (!TryComp<BodyComponent>(body, out var bodyComp)
            || bodyComp.Prototype is not { } protoId
            || !_proto.TryIndex(protoId, out BodyPrototype? prototype))
            return false;

        var expectedType = PartType(zone);
        var expectedSymmetry = Symmetry(zone);
        if (expectedType == null)
            return false;

        if (!TryMatchSlot(prototype, expectedType.Value, expectedSymmetry, out var slotId, out var parentSlot))
            return false;

        if (!TryLivingPart(body, bodyComp, prototype, parentSlot, out var parent))
            return false;

        if (!prototype.Slots.TryGetValue(slotId, out var slot) || slot.Part is not { } partProto)
            return false;

        var part = Spawn(partProto, new EntityCoordinates(parent, Vector2.Zero));
        if (!TryComp<BodyPartComponent>(part, out var partComp))
        {
            QueueDel(part);
            return false;
        }

        var containerId = SharedBodySystem.GetPartSlotContainerId(slotId);
        var attached = _containers.TryGetContainer(parent, containerId, out _)
            ? _body.AttachPart(parent, slotId, part)
            : _body.TryCreatePartSlotAndAttach(parent, slotId, part, partComp.PartType);
        if (!attached)
        {
            QueueDel(part);
            return false;
        }

        ref var state = ref zones[index];
        state.Severed = false;
        state.Bandaged = false;
        state.Atrophied = false;
        state.Embedded = false;
        state.SkinBare = false;
        state.Flesh = 0f;
        state.Bone = 0f;
        state.Bleed = 0f;
        state.Scar = 0;
        state.Health = LimbWoundRules.HealthFor(zone, limbs) * Math.Clamp(healthFraction, 0.05f, 0.1f);

        ShowZone(body, zone);
        if (LimbWoundRules.TryCarried(zone, out var child))
            TryRegrowZone(body, child, healthFraction);

        Dirty(body, limbs);
        ApplyLife(body, limbs);
        RefreshPosture(body, limbs);
        RefreshActive(body, limbs);
        return true;
    }

    public bool PartFits(LimbZone zone, EntityUid part)
    {
        if (!HasComp<BodyPartComponent>(part))
            return zone is LimbZone.HandLeft or LimbZone.HandRight && Blade(part);

        var type = PartType(zone);
        var symmetry = Symmetry(zone);
        return type != null
               && TryComp<BodyPartComponent>(part, out var partComp)
               && partComp.PartType == type
               && (symmetry == BodyPartSymmetry.None || partComp.Symmetry == symmetry);
    }

    public bool TryReattach(EntityUid body, LimbZone zone, EntityUid part, bool crude)
    {
        if (_net.IsClient || !LimbWoundRules.CanSever(zone))
            return false;

        if (!HasComp<BodyPartComponent>(part))
            return PartFits(zone, part) && WeldBlade(body, zone, part);

        if (!TryComp<BodyComponent>(body, out var bodyComp)
            || bodyComp.Prototype is not { } protoId
            || !_proto.TryIndex(protoId, out BodyPrototype? prototype)
            || !TryComp<BodyPartComponent>(part, out var partComp)
            || !TryComp(part, out MetaDataComponent? meta)
            || meta.EntityPrototype == null)
            return false;

        var expectedType = PartType(zone);
        var expectedSymmetry = Symmetry(zone);
        if (expectedType == null || partComp.PartType != expectedType)
            return false;

        if (expectedSymmetry != BodyPartSymmetry.None && partComp.Symmetry != expectedSymmetry)
            return false;

        if (!TryMatchSlot(prototype, meta.EntityPrototype.ID, out var slotId, out var parentSlot)
            && !TryMatchSlot(prototype, expectedType.Value, expectedSymmetry, out slotId, out parentSlot))
            return false;

        if (!TryLivingPart(body, bodyComp, prototype, parentSlot, out var parent))
            return false;

        var attempt = new LimbGraftAttemptEvent(zone, part);
        RaiseLocalEvent(body, ref attempt);
        if (attempt.Cancelled)
            return false;

        var containerId = SharedBodySystem.GetPartSlotContainerId(slotId);
        var attached = _containers.TryGetContainer(parent, containerId, out _)
            ? _body.AttachPart(parent, slotId, part)
            : _body.TryCreatePartSlotAndAttach(parent, slotId, part, partComp.PartType);
        if (!attached)
            return false;

        RemComp<SurgerySlimeDissolveComponent>(part);
        _implants.Restore(body, part);
        if (!TryComp<LimbBodyComponent>(body, out var limbs))
            return true;

        EnsureZones(limbs);
        var index = LimbWoundRules.Index(zone);
        var zones = CollectionsMarshal.AsSpan(limbs.Zones);
        if ((uint) index >= (uint) zones.Length)
            return true;

        ref var state = ref zones[index];
        var machinePart = MachinePart(part, body);
        if (machinePart)
            RemComp<LimbFreshComponent>(part);
        var fresh = CompOrNull<LimbFreshComponent>(part);
        var rotten = fresh is { Spent: true } || fresh != null && fresh.Left <= 0f;
        var fraction = machinePart ? 1f : fresh == null || fresh.Total <= 0f ? 0.7f : Math.Clamp(fresh.Left / fresh.Total, 0.15f, 1f);
        state.Severed = false;
        state.Bandaged = false;
        if (rotten)
        {
            state.Atrophied = true;
            state.Health = 0f;
            state.Flesh = LimbWoundRules.BreakFlesh;
            state.Bone = LimbWoundRules.BreakBone;
            state.Bleed = LimbWoundRules.StumpBleed;
        }
        else if (crude)
        {
            state.Atrophied = false;
            state.Health = LimbWoundRules.HealthFor(zone, limbs) * MathF.Max(0.35f, fraction);
            state.Flesh = LimbWoundRules.StrainFlesh;
            state.Bone = LimbWoundRules.BreakBone;
            state.Bleed = LimbWoundRules.StumpBleed * 0.5f;
        }
        else
        {
            state.Atrophied = false;
            state.Health = LimbWoundRules.HealthFor(zone, limbs) * fraction;
            state.Flesh = LimbWoundRules.StrainFlesh;
            state.Bone = 0f;
            state.Bleed = 0f;
        }

        if (limbs.Soft)
        {
            state.Bone = 0f;
            state.Bleed = 0f;
        }
        if (!limbs.Bleeds)
            state.Bleed = 0f;

        if (LimbWoundRules.TryCarried(zone, out var child))
        {
            var childIndex = LimbWoundRules.Index(child);
            if ((uint) childIndex < (uint) zones.Length && zones[childIndex].Severed && HasPart(body, child))
            {
                zones[childIndex].Severed = false;
                zones[childIndex].Health = MathF.Min(state.Health, LimbWoundRules.HealthFor(child, limbs));
                zones[childIndex].Bone = state.Bone;
                zones[childIndex].Bleed = state.Bleed;
                zones[childIndex].Atrophied = state.Atrophied;
                ShowZone(body, child);
            }
        }

        ShowZone(body, zone);
        ApplyGraftLook(body, zone, part);
        Dirty(body, limbs);
        var grafted = new LimbGraftedEvent(zone, part);
        RaiseLocalEvent(body, ref grafted);
        ApplyLife(body, limbs);
        RefreshPosture(body, limbs);
        RefreshActive(body, limbs);
        return true;
    }

    private bool TryMatchSlot(BodyPrototype prototype, string partProto, out string slotId, out string parentSlot)
    {
        slotId = string.Empty;
        parentSlot = string.Empty;
        foreach (var (id, slot) in prototype.Slots)
        {
            if (slot.Part is not { } part || part.Id != partProto)
                continue;

            slotId = id;
            foreach (var (parentId, parent) in prototype.Slots)
            {
                if (!parent.Connections.Contains(id))
                    continue;

                parentSlot = parentId;
                return true;
            }
        }

        return false;
    }

    private bool TryMatchSlot(BodyPrototype prototype, BodyPartType type, BodyPartSymmetry symmetry, out string slotId, out string parentSlot)
    {
        slotId = string.Empty;
        parentSlot = string.Empty;
        foreach (var (id, slot) in prototype.Slots)
        {
            if (slot.Part is not { } partId
                || !_proto.TryIndex<EntityPrototype>(partId, out var partProto)
                || !partProto.TryGetComponent<BodyPartComponent>(out var bodyPart, EntityManager.ComponentFactory)
                || bodyPart.PartType != type
                || symmetry != BodyPartSymmetry.None && bodyPart.Symmetry != symmetry)
                continue;

            foreach (var (parentId, parent) in prototype.Slots)
            {
                if (!parent.Connections.Contains(id))
                    continue;

                slotId = id;
                parentSlot = parentId;
                return true;
            }
        }

        return false;
    }

    private void ApplyGraftLook(EntityUid body, LimbZone zone, EntityUid part)
    {
        if (!TryComp<HumanoidAppearanceComponent>(body, out var look))
            return;

        if (TryComp<LimbFleshComponent>(part, out var marked) && marked.Species.Length > 0)
            ApplyGraftMarks(body, look, zone, marked);

        if (!TryComp<LimbFleshComponent>(part, out var flesh)
            || flesh.Species.Length == 0
            || flesh.Species == look.Species.Id && flesh.Skin == look.SkinColor
            || !_proto.TryIndex<SpeciesPrototype>(flesh.Species, out var species)
            || !_proto.TryIndex<HumanoidSpeciesBaseSpritesPrototype>(species.SpriteSet, out var sprites))
        {
            ClearGraftLook(body, look, zone);
            return;
        }

        foreach (var layer in GraftLayers(zone))
        {
            if (sprites.Sprites.TryGetValue(layer, out var spriteId))
                _humanoid.SetBaseLayerId(body, layer, spriteId, false, look);
            _humanoid.SetBaseLayerColor(body, layer, flesh.Skin, false, look);
        }

        Dirty(body, look);
    }

    private void ApplyGraftMarks(EntityUid body, HumanoidAppearanceComponent look, LimbZone zone, LimbFleshComponent flesh)
    {
        var carried = LimbWoundRules.TryCarried(zone, out var child);
        var gone = new List<(MarkingCategories Category, string Id)>();
        foreach (var (category, list) in look.MarkingSet.Markings)
        {
            foreach (var marking in list)
            {
                if (!_proto.TryIndex<MarkingPrototype>(marking.MarkingId, out var proto))
                    continue;

                if (LimbLookRules.Fits(zone, proto.BodyPart, true) || carried && LimbLookRules.Fits(child, proto.BodyPart, true))
                    gone.Add((category, marking.MarkingId));
            }
        }

        foreach (var (category, id) in gone)
            look.MarkingSet.Remove(category, id);

        foreach (var mark in flesh.Marks)
        {
            if (_proto.TryIndex<MarkingPrototype>(mark.MarkingId, out var proto))
                look.MarkingSet.AddBack(proto.MarkingCategory, new Marking(mark) { Forced = true });
        }

        Dirty(body, look);
    }

    private void ClearGraftLook(EntityUid body, HumanoidAppearanceComponent look, LimbZone zone)
    {
        var changed = false;
        foreach (var layer in GraftLayers(zone))
            changed |= look.CustomBaseLayers.Remove(layer);

        if (changed)
            Dirty(body, look);
    }

    private static List<HumanoidVisualLayers> GraftLayers(LimbZone zone)
    {
        var layers = new List<HumanoidVisualLayers>();
        LimbLookRules.Collect(zone, layers);
        if (LimbWoundRules.TryCarried(zone, out var child))
            LimbLookRules.Collect(child, layers);
        return layers;
    }

    private bool TryLivingPart(
        EntityUid body,
        BodyComponent bodyComp,
        BodyPrototype prototype,
        string slotId,
        out EntityUid part)
    {
        part = default;
        if (bodyComp.RootContainer.ContainedEntity is not { } root)
            return false;

        var have = new Dictionary<string, EntityUid> { [prototype.Root] = root };
        var frontier = new Queue<string>();
        var seen = new HashSet<string> { prototype.Root };
        frontier.Enqueue(prototype.Root);
        while (frontier.TryDequeue(out var id))
        {
            if (!prototype.Slots.TryGetValue(id, out var slot))
                continue;

            foreach (var next in slot.Connections)
            {
                if (!seen.Add(next) || !have.TryGetValue(id, out var parent))
                    continue;

                frontier.Enqueue(next);
                var containerId = SharedBodySystem.GetPartSlotContainerId(next);
                if (_containers.TryGetContainer(parent, containerId, out var container) && container.ContainedEntities.Count > 0)
                    have[next] = container.ContainedEntities[0];
            }
        }

        return have.TryGetValue(slotId, out part);
    }

    private void ShowZone(EntityUid body, LimbZone zone)
    {
        if (!TryComp<HumanoidAppearanceComponent>(body, out var look))
            return;

        var layers = new List<HumanoidVisualLayers>();
        LimbLookRules.Collect(zone, layers);
        foreach (var layer in layers)
            _humanoid.SetLayerVisibility((body, look), layer, true);
    }

    private bool MachinePart(EntityUid part, EntityUid body)
    {
        return TryComp<LimbFleshComponent>(part, out var flesh) && flesh.Species.Length > 0
            ? SurgerySpeciesPrototype.IsMachine(_proto, flesh.Species)
            : Machine(body);
    }

    public bool Machine(EntityUid body)
    {
        return TryComp<HumanoidAppearanceComponent>(body, out var look)
               && SurgerySpeciesPrototype.IsMachine(_proto, look.Species.Id);
    }

    public bool Blade(EntityUid item)
    {
        return !HasComp<StackComponent>(item)
               && HasComp<MeleeWeaponComponent>(item)
               && (HasComp<SharpComponent>(item) || HasComp<ItemToggleMeleeWeaponComponent>(item));
    }

    private bool WeldBlade(EntityUid body, LimbZone zone, EntityUid blade)
    {
        if (zone is not (LimbZone.HandLeft or LimbZone.HandRight)
            || !TryComp<LimbBodyComponent>(body, out var limbs)
            || !TryComp<HandsComponent>(body, out var hands))
            return false;

        EnsureZones(limbs);
        var index = LimbWoundRules.Index(zone);
        var zones = CollectionsMarshal.AsSpan(limbs.Zones);
        if ((uint) index >= (uint) zones.Length || !zones[index].Severed)
            return false;

        if (!TryZoneSlot(body, zone, out var handId))
            return false;

        var created = !_hands.TryGetHand((body, hands), handId, out _);
        var location = zone == LimbZone.HandLeft ? HandLocation.Left : HandLocation.Right;
        _hands.AddHand((body, hands), handId, location);
        if (!_hands.TryPickup(body, blade, handId, checkActionBlocker: false, animate: false, handsComp: hands))
        {
            if (created)
                _hands.RemoveHand((body, hands), handId);
            return false;
        }

        var stuck = EnsureComp<UnremoveableComponent>(blade);
        stuck.DeleteOnDrop = false;
        Dirty(blade, stuck);

        var mounts = EnsureComp<LimbBladeHandsComponent>(body);
        mounts.Blades.Add(new LimbBladeHand(zone, handId, blade));

        ref var state = ref zones[index];
        state.Severed = false;
        state.Bandaged = false;
        state.Atrophied = false;
        state.Health = LimbWoundRules.HealthFor(zone, limbs);
        state.Flesh = 0f;
        state.Bone = 0f;
        state.Bleed = 0f;
        Dirty(body, limbs);
        ApplyLife(body, limbs);
        _movement.RefreshMovementSpeedModifiers(body);
        RefreshActive(body, limbs);
        _blocker.UpdateCanMove(body);
        return true;
    }

    private void ReleaseBlade(EntityUid body, LimbZone zone)
    {
        if (!TryComp<LimbBladeHandsComponent>(body, out var mounts))
            return;

        for (var i = mounts.Blades.Count - 1; i >= 0; i--)
        {
            var mount = mounts.Blades[i];
            if (mount.Zone != zone)
                continue;

            mounts.Blades.RemoveAt(i);
            if (!TerminatingOrDeleted(mount.Blade))
                RemComp<UnremoveableComponent>(mount.Blade);

            if (TryComp<HandsComponent>(body, out var hands))
            {
                _hands.TryDrop((body, hands), mount.Hand, checkActionBlocker: false);
                _hands.RemoveHand((body, hands), mount.Hand);
            }
        }

        if (mounts.Blades.Count == 0)
            RemComp(body, mounts);
    }

    private bool TryZoneSlot(EntityUid body, LimbZone zone, out string slotId)
    {
        slotId = "";
        var type = PartType(zone);
        if (type == null
            || !TryComp<BodyComponent>(body, out var bodyComp)
            || bodyComp.Prototype is not { } protoId
            || !_proto.TryIndex(protoId, out BodyPrototype? prototype)
            || !TryMatchSlot(prototype, type.Value, Symmetry(zone), out slotId, out var parentSlot))
            return false;

        return TryLivingPart(body, bodyComp, prototype, parentSlot, out _);
    }
}
