// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Genetics;

public static class GeneticComparison
{
    public static string Details(GeneticSpecimen image)
    {
        var unknown = Loc.GetString("genetics-forensics-unknown");
        var age = image.AgeBand == 0 ? unknown : $"{image.AgeBand}-{image.AgeBand + (image.Refined ? 4 : 9)}";
        var size = image.Proportions == default || image.Quality < 65 ? unknown :
            $"{MathF.Round(image.Proportions.Y * 100)}% × {MathF.Round(image.Proportions.X * 100)}%";
        return Loc.GetString("genetics-evidence-detail", ("quality", image.Quality), ("age", age),
            ("hair", image.Hair?.ToHex() ?? unknown), ("size", size));
    }

    public static string Describe(GeneticSpecimen a, GeneticSpecimen b, bool? same)
    {
        var quality = Math.Min(a.Quality, b.Quality);
        string Match(bool? match) => Loc.GetString(match switch
        {
            true => "genetics-evidence-match",
            false => "genetics-evidence-different",
            _ => "genetics-forensics-unknown",
        });
        var result = Loc.GetString(same switch
        {
            true => "genetics-evidence-same",
            false => "genetics-evidence-distinct",
            _ => "genetics-evidence-inconclusive",
        });
        var humanoids = a.Species != null && b.Species != null;
        return Loc.GetString("genetics-evidence-comparison", ("result", result),
            ("a", a.Quality), ("b", b.Quality), ("species", Match(humanoids ? a.Species == b.Species : null)),
            ("sex", Match(humanoids && quality >= 45 ? a.Sex == b.Sex : null)),
            ("color", Match(humanoids && quality >= 65 ? a.Skin == b.Skin && a.Eyes == b.Eyes : null)),
            ("markers", Match(a.Acquired == b.Acquired && a.Edited == b.Edited && a.Foreign == b.Foreign)));
    }
}
