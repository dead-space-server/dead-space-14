// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.TheCircle.Mor;

/// <summary>Health shares run from 1 (unhurt) to 0 (critical), solitude from 1 (alone) to 0 (crowded).</summary>
public static class MorRules
{
    public static float HealthShare(float damage, float health)
    {
        return health <= 0f ? 0f : Math.Clamp(1f - damage / health, 0f, 1f);
    }

    public static float Solitude(int allies, int alliesToWeaken)
    {
        return Math.Clamp(1f - (float) allies / Math.Max(1, alliesToWeaken), 0f, 1f);
    }

    public static float Power(float solitude, float crowdedPower)
    {
        return MathHelper.Lerp(crowdedPower, 1f, solitude);
    }

    public static float AttackRate(float healthShare, float maxBonus, float power)
    {
        return (1f + (1f - healthShare) * maxBonus) * power;
    }

    public static float Regen(float healthShare, float min, float max, float solitude)
    {
        return MathHelper.Lerp(max, min, healthShare) * solitude;
    }

    public static float LeapShare(float healthShare, float minShare, float power)
    {
        return Math.Max(healthShare, minShare) * power;
    }
}
