// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class PlantDonorComponent : Component
{
    [DataField] public int Line;
}

[RegisterComponent]
public sealed partial class CropCrossedComponent : Component;

[Serializable, NetSerializable]
public readonly record struct CropSurvey(float[] Values, float[] Reference, int Donor, int Generation, int Secondary)
{
    public const int Count = 24;
    public const int FirstDonor = 15;

    public static int Native(string? id) => id switch
    {
        "LavalandPolyporePlant" => 15,
        "LavalandPorciniPlant" => 16,
        "LavalandInocybePlant" => 17,
        "LavalandEmberPlant" => 18,
        "LavalandCactusPlant" => 19,
        _ => 0,
    };

    public static int[] Criteria(int line) => line switch
    {
        1 => [4, 5, 0],
        2 => [0, 3, 7],
        3 => [1, 2, 8],
        4 => [6, 7, 3],
        5 => [9, 11, 2],
        6 => [10, 12, 6],
        7 => [1, 7, 3],
        8 => [3, 1, 2, 14],
        9 => [8, 11, 12, 2],
        10 => [1, 12, 4, 5],
        11 => [7, 8, 13],
        12 => [1, 2, 3, 5],
        13 => [0, 13, 14, 6],
        14 => [8, 13, 14],
        15 or 20 => [2, 3, 9, 10],
        16 or 21 => [0, 4, 5, 7],
        17 or 22 => [1, 8, 14, 13],
        18 or 23 => [1, 10, 12, 2],
        19 or 24 => [6, 7, 11, 3],
        _ => [],
    };

    public static int Needed(int line) => line switch
    {
        1 or 5 or 7 => 0,
        8 or 9 or 10 or 12 or 13 or >= 20 => 2,
        _ => 1,
    };

    public static bool Lower(int index) => index is 4 or 5 or 6 or 7 or 9 or 11;
    public bool Improved(int index) => Lower(index)
        ? Values[index] < Reference[index] - 0.001f
        : Values[index] > Reference[index] + 0.001f;

    public bool Qualifies(int line) => line is >= 1 and <= Count &&
        (line < FirstDonor || Donor == line) && Criteria(line).Count(Improved) >= Needed(line);

    public string Requirements(int line)
    {
        if (Needed(line) == 0)
            return Loc.GetString("crop-standard");

        var criteria = Criteria(line);
        var stats = new List<string>();
        foreach (var i in criteria)
            stats.Add($"{Loc.GetString($"crop-stat-{i}")} {Values[i]:0.##}{(Improved(i) ? " ✓" : Lower(i) ? "↓" : "↑")}");
        var gate = line < FirstDonor ? "" : Loc.GetString($"crop-source-{line}") + (Donor == line ? " ✓ · " : " · ");
        return gate + Loc.GetString("crop-need", ("count", Needed(line)), ("stats", string.Join("  ·  ", stats)));
    }

    public string Report()
    {
        var rows = new List<string>();
        for (var i = 0; i < Values.Length; i++)
            rows.Add($"{Loc.GetString($"crop-stat-{i}")} {Values[i]:0.##} / {Reference[i]:0.##}{(Improved(i) ? " +" : "")}");
        return string.Join("\n", rows.Chunk(3).Select(group => string.Join("    ", group)));
    }
}
