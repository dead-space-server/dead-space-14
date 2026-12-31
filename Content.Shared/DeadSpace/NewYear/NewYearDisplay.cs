// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Configuration;

namespace Content.Shared.DeadSpace.NewYear;

[CVarDefs]
public sealed class NewYearDisplay
{
    public static readonly CVarDef<bool> Active =
        CVarDef.Create("deadspace.new_year_active", false, CVar.SERVER | CVar.REPLICATED);

    public static bool IsFestiveArt(string id) =>
        id.Contains("newyear", StringComparison.OrdinalIgnoreCase) || id == "HappyHolydays";
}
