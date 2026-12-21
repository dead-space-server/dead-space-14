// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Necromorphs.InfectionDead;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.DeadSpace.Necromorphs.PlasmaCutter;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticsResonanceComponent : Component
{
    public GeneticsResonancePhase Phase;
    public TimeSpan NextCheck;
    public TimeSpan? ConversionAt;
}

[RegisterComponent]
public sealed partial class GeneticsNecromorphRoleComponent : Component;

public sealed partial class GeneticsSystem
{
    private const int ResonanceCapacity = 8;
    private const string ResonanceExtract = "ExtractInfectorDead";
    private static readonly EntProtoId ResonanceMindRole = "MindRoleGeneticsNecromorph";

    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private NecromorfSystem _necromorphs = default!;
    [Dependency] private SharedRoleSystem _resonanceRoles = default!;
    [Dependency] private SharedCombatModeSystem _resonanceCombat = default!;
    [Dependency] private SharedMeleeWeaponSystem _resonanceMelee = default!;

    private bool CanResonate(EntityUid patient)
    {
        return CanRewriteAnatomy(patient) && BrainDamage(patient) != null && !HasComp<NecromorfComponent>(patient);
    }

    private void TryLoadResonance(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || !CanOperate(lab, GeneticsUiKey.Laboratory, args.User) ||
            !_solutions.TryGetDrainableSolution(args.Used, out var solution, out var contents))
            return;

        var available = contents.GetTotalPrototypeQuantity(ResonanceExtract).Int();
        if (available < 1)
            return;

        args.Handled = true;
        var dose = Math.Min(ResonanceCapacity - lab.Comp.ResonanceCharges, available);
        if (dose > 0)
        {
            lab.Comp.ResonanceCharges += _solutions.RemoveReagent(solution.Value, ResonanceExtract, dose).Int();
            lab.Comp.Public.Status = "genetics-resonance-loaded";
            Refresh(lab);
        }

        _popup.PopupEntity(Loc.GetString(dose > 0 ? "genetics-resonance-loaded" : "genetics-resonance-full"), lab.Owner, args.User);
    }

    private void ApplyResonancePulse(EntityUid patient, EntityUid operatorUid, int strength, GeneticsBeamMode focus, bool offCenter)
    {
        var resonance = EnsureComp<GeneticsResonanceComponent>(patient);
        var brain = BrainDamage(patient) ?? 0f;
        var neuralRisk = 0.04f * strength + MathF.Min(brain / 100f, 0.2f);
        if (offCenter || _random.Prob(neuralRisk))
            _wounds.ApplyOrganEdit(patient, LimbOrgan.Brain,
                new LimbOrganEdit { Damage = (4f + strength * 2f) * GeneticsPulseRules.ResonanceScale(focus) });

        var damage = new DamageSpecifier();
        damage.DamageDict["Cellular"] = GeneticsPulseRules.Cellular(strength, focus);
        _damage.TryChangeDamage(patient, damage, ignoreResistances: true);
        EvaluateResonance(patient, resonance, _timing.CurTime);
        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(operatorUid)} exposed {ToPrettyString(patient)} to a genetic resonance pulse");
    }

    private void UpdateResonance(TimeSpan now)
    {
        var patients = EntityQueryEnumerator<GeneticsResonanceComponent>();
        while (patients.MoveNext(out var uid, out var resonance))
        {
            if (resonance.NextCheck > now)
                continue;

            resonance.NextCheck = now + TimeSpan.FromSeconds(2);
            EvaluateResonance(uid, resonance, now);
            if (resonance.Phase is GeneticsResonancePhase.Aggression or GeneticsResonancePhase.Conversion)
                ResonanceOutburst(uid);
        }
    }

    private void EvaluateResonance(EntityUid patient, GeneticsResonanceComponent resonance, TimeSpan now)
    {
        if (!IsSubject(patient) || HasComp<NecromorfComponent>(patient) || HasComp<NecromorphMissingHeadComponent>(patient))
        {
            resonance.Phase = GeneticsResonancePhase.None;
            RemCompDeferred<GeneticsResonanceComponent>(patient);
            return;
        }

        var cellular = CompOrNull<DamageableComponent>(patient)?.Damage.DamageDict.GetValueOrDefault("Cellular").Float() ?? 0f;
        var brain = BrainDamage(patient) ?? 0f;
        var phase = cellular >= 55f && (brain >= LimbOrganRules.ConcussionBrain || cellular >= 75f)
            ? GeneticsResonancePhase.Conversion
            : cellular >= 28f || brain >= LimbOrganRules.ConcussionBrain
                ? GeneticsResonancePhase.Aggression
                : cellular > 0f ? GeneticsResonancePhase.Exposure : GeneticsResonancePhase.None;

        if (phase != resonance.Phase)
        {
            resonance.Phase = phase;
            resonance.ConversionAt = phase == GeneticsResonancePhase.Conversion ? now + TimeSpan.FromSeconds(16) : null;
            if (phase is GeneticsResonancePhase.Aggression or GeneticsResonancePhase.Conversion)
            {
                var warning = phase == GeneticsResonancePhase.Conversion ? "genetics-resonance-conversion-warning" : "genetics-resonance-aggression-warning";
                _popup.PopupEntity(Loc.GetString(warning), patient, patient, PopupType.LargeCaution);
            }
        }

        if (phase == GeneticsResonancePhase.None)
            RemCompDeferred<GeneticsResonanceComponent>(patient);
        else if (resonance.ConversionAt is { } deadline && deadline <= now)
            CompleteResonance(patient, resonance);
    }

    private void ResonanceOutburst(EntityUid patient)
    {
        if (!_mobs.IsAlive(patient) || _containers.IsEntityInContainer(patient) ||
            !TryComp<MeleeWeaponComponent>(patient, out var weapon) || weapon.NextAttack > _timing.CurTime)
            return;

        _resonanceCombat.SetInCombatMode(patient, true);
        var coordinates = _transform.GetMapCoordinates(patient);
        foreach (var target in _geneAuraLookup.GetEntitiesInRange<MobStateComponent>(coordinates, weapon.Range))
        {
            if (target.Owner == patient || _mobs.IsDead(target, target.Comp) ||
                !_geneAuraInteraction.InRangeAndAccessible(patient, target.Owner, weapon.Range))
                continue;

            _resonanceMelee.AttemptLightAttack(patient, patient, weapon, target);
            break;
        }
    }

    private void CompleteResonance(EntityUid patient, GeneticsResonanceComponent resonance)
    {
        resonance.Phase = GeneticsResonancePhase.None;
        var prototype = HasComp<HumanoidAppearanceComponent>(patient) ? "NecroSlasher" : _necromorphs.GetRandomNecromorfPrototypeId(isAnimal: true);
        _necromorphs.Necrofication(patient, prototype, new InfectionDeadStrainData());
        RemCompDeferred<GeneticsResonanceComponent>(patient);
        if (!HasComp<NecromorfComponent>(patient))
            return;

        GiveGeneticsNecromorphRole(patient);
        RefreshChamber(patient);
    }

    private void GiveGeneticsNecromorphRole(EntityUid patient)
    {
        if (_cranialMind.TryGetMind(patient, out var mindId, out var mind) &&
            !_resonanceRoles.MindHasRole<GeneticsNecromorphRoleComponent>(mindId))
            _resonanceRoles.MindAddRole(mindId, ResonanceMindRole, mind, silent: true);

        _logs.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(patient)} became a necromorph after genetic instability");
    }

    private void TransferResonance(EntityUid previous, EntityUid body)
    {
        if (!TryComp<GeneticsResonanceComponent>(previous, out var old))
            return;

        var resonance = EnsureComp<GeneticsResonanceComponent>(body);
        resonance.Phase = old.Phase;
        resonance.ConversionAt = old.ConversionAt;
        if (BrainDamage(previous) is > 0f and var brain)
            _wounds.ApplyOrganEdit(body, LimbOrgan.Brain, new LimbOrganEdit { Damage = brain });
        RemComp<GeneticsResonanceComponent>(previous);
    }
}
