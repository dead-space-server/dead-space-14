// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Server.DeadSpace.NewYear;

public static class NewYearSeason
{
    public static readonly DateTimeOffset Midnight = new(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(3));

    public static bool Includes(DateTimeOffset now)
    {
        return now >= Midnight.AddDays(-1) && now < Midnight.AddDays(8);
    }

    public static bool GlobeAvailable(DateTimeOffset login)
    {
        return login >= Midnight.AddDays(-1) && login < Midnight.AddDays(3);
    }

    public static bool Enabled(IConfigurationManager cfg)
    {
        return cfg.GetCVar(CCVars.HolidaysEnabled) && Includes(DateTimeOffset.UtcNow);
    }

    public static bool Available(string product, IConfigurationManager cfg)
    {
        return product is not ("FunNewYearTree" or "FunNewYearCrate" or "FunNewYearFireworks") || Enabled(cfg);
    }
}
