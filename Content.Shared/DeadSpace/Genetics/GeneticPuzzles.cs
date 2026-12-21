// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable]
public readonly record struct FragmentAlignment(int Pattern, int Top, int Bottom, bool Failed = false)
{
    public const int Columns = 11;
    public const int ExhaustedQuality = 10;

    public static int Degrade(int quality) => quality switch
    {
        > 70 => 70,
        > 45 => 45,
        > 20 => 20,
        _ => ExhaustedQuality,
    };

    public FragmentAlignment Shift(int row, bool left)
    {
        int Move(int shift) => (shift + (left ? Columns - 1 : 1)) % Columns;
        return row switch
        {
            0 => this with { Top = Move(Top), Failed = false },
            1 => this with { Bottom = Move(Bottom), Failed = false },
            _ => this,
        };
    }
}

[Serializable, NetSerializable]
public readonly record struct PlantProbe(int Address, int Number, string Strand, string First, string Second,
    string Third, int Rejected = 0, int Mismatch = -1)
{
    public const int Length = 5;
    public const int Limit = 3;
    public const string Bases = "ATCG";

    public static char Partner(char value) => value switch
    {
        'A' => 'T',
        'T' => 'A',
        'C' => 'G',
        'G' => 'C',
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    public string Fragment(int choice) => choice switch
    {
        0 => First,
        1 => Second,
        2 => Third,
        _ => throw new ArgumentOutOfRangeException(nameof(choice)),
    };

    public int FirstMismatch(int choice)
    {
        var fragment = Fragment(choice);
        for (var i = 0; i < Length; i++)
        {
            if (Partner(Strand[i]) != fragment[i])
                return i;
        }
        return -1;
    }
}
