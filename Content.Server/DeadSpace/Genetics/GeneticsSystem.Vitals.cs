// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private TimeSpan _nextVitals;

    private GeneticsVitals? ReadVitals(EntityUid? patient)
    {
        if (patient is not { } uid || TerminatingOrDeleted(uid))
            return null;

        var state = CompOrNull<MobStateComponent>(uid)?.CurrentState ?? MobState.Invalid;
        var damage = CompOrNull<DamageableComponent>(uid);
        float? health = null;
        float? maxHealth = null;
        if (damage != null && (_geneticThresholds.TryGetDeadThreshold(uid, out var threshold) ||
                _geneticThresholds.TryGetIncapThreshold(uid, out threshold)) && threshold.Value > 0)
        {
            maxHealth = threshold.Value.Float();
            health = state == MobState.Dead ? 0f : Math.Clamp((threshold.Value - damage.TotalDamage).Float(), 0f, maxHealth.Value);
        }

        var bloodstream = CompOrNull<BloodstreamComponent>(uid);
        var blood = bloodstream != null && bloodstream.BloodReferenceSolution.Volume > 0 &&
            !(TryComp<LimbBodyComponent>(uid, out var limbs) && limbs.Soft)
            ? MathF.Round(_blood.GetBloodLevel((uid, bloodstream)) * 100f, 1)
            : (float?) null;
        var resonance = CompOrNull<GeneticsResonanceComponent>(uid);
        var seconds = resonance?.ConversionAt is { } deadline
            ? Math.Max(0, (int) Math.Ceiling((deadline - _timing.CurTime).TotalSeconds))
            : 0;
        var phase = HasComp<NecromorfComponent>(uid) ? GeneticsResonancePhase.Necromorph : resonance?.Phase ?? GeneticsResonancePhase.None;
        return new GeneticsVitals(state, health, maxHealth, damage?.Damage.DamageDict.GetValueOrDefault("Radiation").Float(),
            damage?.Damage.DamageDict.GetValueOrDefault("Cellular").Float(), blood, bloodstream?.BleedAmount > 0,
            BrainDamage(uid), phase, seconds);
    }

    private float? BrainDamage(EntityUid uid)
    {
        if (!TryComp<LimbBodyComponent>(uid, out var body) || (body.Present & LimbOrganMask.Brain) == 0 ||
            body.Organs.Count <= (int) LimbOrgan.Brain || body.Organs[(int) LimbOrgan.Brain].Missing)
            return null;

        return MathF.Round(body.Organs[(int) LimbOrgan.Brain].Damage, 2);
    }
}
