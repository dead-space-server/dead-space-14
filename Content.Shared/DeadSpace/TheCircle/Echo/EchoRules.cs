// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.TheCircle.Echo;

/// <summary>How an echo looks from a distance and through walls.</summary>
public static class EchoRules
{
    /// <summary>A sloping ray enters the next tile of the same wall within a tile's diagonal.</summary>
    private const float SameWall = 1.45f;

    /// <summary>Counts walls and not their tiles.</summary>
    /// <param name="hits">Distances at which the ray enters wall tiles. Gets sorted.</param>
    public static int CountWalls(List<float> hits)
    {
        hits.Sort();
        var walls = 0;
        var last = float.NegativeInfinity;
        foreach (var hit in hits)
        {
            if (hit - last > SameWall)
                walls++;

            last = hit;
        }

        return walls;
    }

    /// <returns>Seconds from pulse to pulse, seconds the silhouette is seen in each, and the drawn part of it.</returns>
    public static (float Period, float Shown, float Detail) Pulse(EchoHeadphonesComponent comp, float distance, int walls)
    {
        var far = Math.Clamp((distance - comp.ClearRange) / Math.Max(comp.Range - comp.ClearRange, 0.01f), 0f, 1f);
        var choppy = walls >= comp.ChoppyWalls;
        var period = choppy ? MathHelper.Lerp(comp.ChopInterval, comp.PulseInterval, far) : comp.PulseInterval;
        var shown = MathHelper.Lerp(choppy ? comp.ChopTime : comp.PulseInterval, comp.FlashTime, far);
        return (period, shown, MathHelper.Lerp(1f, 0.3f, far));
    }
}
