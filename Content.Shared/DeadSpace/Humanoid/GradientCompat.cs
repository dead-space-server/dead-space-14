// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Humanoid;

public static class GradientCompat
{
    public static string StripLegacyDye(string packed)
    {
        var cut = packed.IndexOf('~');
        if (cut < 0)
            cut = packed.IndexOf(':');

        return cut < 0 ? packed : packed[..cut];
    }
}
