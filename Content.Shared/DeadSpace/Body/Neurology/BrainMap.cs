// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Shared.DeadSpace.Body.Neurology;

[Serializable, NetSerializable]
public enum BrainFunction : byte
{
    Hearing, Voice, Vision, Arousal, Fear, Movement, Memory,
}

[Serializable, NetSerializable]
public enum BrainShape : byte
{
    Cortex, Reptile, Processor, Diona, Moth, Vox, Felinid, Vulpkanin, Shark, Arachnid, Xenomorph,
}

[Prototype]
public sealed partial class BrainLayoutPrototype : IPrototype, IInheritingPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<BrainLayoutPrototype>))]
    public string[]? Parents { get; private set; }

    [AbstractDataField, NeverPushInheritance]
    public bool Abstract { get; private set; }

    [DataField(required: true)] public BrainFunction[] Order = [];
    [DataField] public BrainShape Shape;
    [DataField] public string Palette = "";
    [DataField] public bool Crossed = true;
}

[Serializable, NetSerializable]
public readonly record struct BrainPoint(byte X, byte Y);

public static class BrainMap
{
    public const int Count = 14;
    public const byte Destroyed = 3;
    public const byte Overheated = 60;
    public const int Half = Count / 2;

    private static readonly BrainPoint[] Centers =
    [
        new(79, 33), new(99, 83), new(44, 87), new(83, 136),
        new(40, 154), new(97, 193), new(75, 208),
    ];

    private static readonly int[] Width =
    [
        0, 0, 6, 9, 12, 14, 16, 17, 19, 20, 20, 21, 22, 22, 23, 24,
        24, 24, 25, 25, 26, 26, 26, 26, 26, 26, 26, 25, 25, 26, 26, 26,
        26, 26, 26, 26, 25, 25, 25, 25, 24, 24, 24, 23, 23, 22, 22, 22,
        21, 21, 20, 19, 18, 17, 17, 16, 15, 14, 12, 11, 9, 6, 0, 0,
    ];

    // Scanlines use the same 56 x 64 grid as the anatomical plates and EEG masks.
    // Cuts divide the organ into four rows of sectors. Splits separate the inner and outer sectors.
    private sealed record Anatomy(
        byte[] HalfWidths,
        BrainPoint[] Centers,
        (int Front, int Middle, int Rear) Cuts,
        (int Front, int Middle, int Rear) Splits,
        bool Sloped = true)
    {
        public int Sector(int row, int col)
        {
            if (col < 28 - HalfWidths[row])
                return -1;

            var y = Sloped ? row + (27 - col) / 7 : row;
            if (y < Cuts.Front)
                return 0;
            if (y < Cuts.Middle)
                return col < Splits.Front ? 2 : 1;
            if (y < Cuts.Rear)
                return col < Splits.Middle ? 4 : 3;
            return col < Splits.Rear ? 6 : 5;
        }
    }

    private static readonly Anatomy Felinid = new(
        [
            0, 0, 4, 8, 11, 13, 15, 17, 18, 19, 20, 20, 21, 21, 22, 23,
            24, 24, 25, 25, 26, 26, 26, 26, 26, 26, 25, 25, 26, 26, 26, 26,
            26, 26, 26, 25, 25, 25, 24, 24, 23, 22, 22, 21, 20, 19, 18, 17,
            15, 14, 14, 14, 14, 14, 13, 12, 11, 9, 7, 5, 4, 3, 0, 0,
        ],
        [
            new(89, 38), new(98, 86), new(43, 86), new(98, 146),
            new(43, 142), new(112, 210), new(70, 186),
        ],
        (16, 30, 46), (16, 15, 20));

    private static readonly Anatomy Vulpkanin = new(
        [
            0, 0, 3, 6, 8, 9, 10, 10, 11, 13, 14, 15, 16, 17, 18, 19,
            19, 20, 21, 21, 22, 22, 23, 23, 23, 24, 24, 24, 23, 23, 24, 24,
            24, 25, 25, 25, 25, 25, 25, 24, 24, 24, 23, 23, 22, 21, 20, 19,
            17, 16, 14, 13, 12, 12, 12, 11, 10, 9, 8, 7, 5, 3, 0, 0,
        ],
        [
            new(98, 42), new(102, 94), new(52, 90), new(102, 154),
            new(48, 146), new(112, 214), new(70, 190),
        ],
        (17, 31, 47), (17, 16, 20));

    private static readonly Anatomy Reptile = new(
        [
            0, 0, 3, 7, 9, 10, 10, 10, 9, 8, 9, 11, 13, 15, 17, 18,
            19, 20, 21, 22, 22, 23, 23, 23, 23, 23, 22, 22, 21, 20, 19, 17,
            16, 17, 19, 20, 21, 21, 21, 21, 20, 20, 19, 18, 16, 15, 13, 12,
            11, 12, 12, 12, 12, 11, 11, 10, 9, 8, 7, 6, 5, 3, 0, 0,
        ],
        [
            new(102, 34), new(102, 94), new(52, 86), new(107, 154),
            new(57, 154), new(112, 210), new(84, 202),
        ],
        (15, 33, 46), (17, 18, 21));

    private static readonly Anatomy Vox = new(
        [
            0, 0, 4, 7, 11, 14, 16, 17, 19, 20, 21, 21, 22, 23, 23, 24,
            24, 25, 25, 25, 25, 25, 25, 25, 24, 24, 23, 22, 21, 20, 20, 21,
            22, 23, 24, 24, 24, 24, 24, 23, 23, 22, 21, 19, 17, 15, 13, 11,
            11, 12, 12, 12, 12, 11, 11, 10, 9, 8, 7, 6, 5, 3, 0, 0,
        ],
        [
            new(84, 38), new(98, 90), new(43, 86), new(107, 150),
            new(52, 146), new(112, 210), new(84, 198),
        ],
        (15, 32, 46), (15, 17, 21));

    private static readonly Anatomy Shark = new(
        [
            0, 0, 4, 7, 10, 13, 16, 18, 20, 22, 23, 24, 24, 25, 25, 25,
            24, 24, 23, 21, 18, 17, 18, 19, 20, 21, 21, 21, 21, 20, 20, 19,
            17, 16, 16, 17, 18, 18, 19, 19, 19, 18, 18, 17, 16, 14, 12, 11,
            10, 11, 12, 12, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 0, 0,
        ],
        [
            new(89, 34), new(98, 74), new(48, 62), new(102, 138),
            new(61, 150), new(112, 210), new(84, 202),
        ],
        (13, 26, 46), (15, 18, 21));

    private static readonly Anatomy Arachnid = new(
        [
            0, 0, 5, 8, 10, 12, 13, 14, 16, 17, 18, 18, 19, 19, 18, 17,
            18, 20, 21, 22, 22, 22, 22, 21, 20, 21, 23, 25, 26, 26, 26, 26,
            25, 24, 23, 24, 25, 26, 26, 26, 26, 25, 24, 22, 21, 20, 20, 21,
            21, 21, 20, 19, 18, 16, 14, 12, 10, 9, 8, 7, 6, 4, 0, 0,
        ],
        [
            new(93, 38), new(102, 78), new(52, 78), new(98, 142),
            new(43, 138), new(112, 206), new(61, 194),
        ],
        (16, 27, 45), (17, 15, 20));

    private static readonly Anatomy Xenomorph = new(
        [
            0, 0, 4, 7, 9, 11, 12, 13, 14, 15, 16, 17, 17, 18, 18, 18,
            19, 19, 19, 19, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20,
            19, 19, 19, 19, 19, 19, 18, 18, 18, 18, 17, 17, 17, 16, 16, 16,
            16, 15, 15, 15, 14, 14, 13, 12, 11, 10, 9, 8, 6, 3, 0, 0,
        ],
        [
            new(98, 42), new(102, 94), new(57, 90), new(107, 150),
            new(61, 146), new(107, 214), new(75, 198),
        ],
        (17, 31, 46), (17, 18, 20));

    private static readonly Anatomy Diona = new(
        [
            0, 0, 3, 6, 9, 10, 12, 15, 16, 16, 15, 16, 18, 21, 23, 24,
            24, 25, 25, 24, 24, 23, 21, 21, 23, 24, 25, 26, 26, 25, 25, 24,
            23, 22, 22, 23, 24, 24, 24, 23, 22, 21, 19, 19, 21, 21, 20, 19,
            18, 17, 17, 16, 15, 14, 12, 11, 10, 9, 8, 7, 5, 3, 0, 0,
        ],
        [
            new(93, 42), new(98, 82), new(48, 74), new(98, 138),
            new(48, 138), new(112, 202), new(70, 186),
        ],
        (14, 28, 42), (16, 16, 20), Sloped: false);

    private static readonly Anatomy Moth = new(
        [
            0, 0, 4, 8, 10, 12, 14, 15, 16, 16, 17, 17, 18, 19, 22, 23,
            24, 25, 26, 26, 26, 27, 27, 27, 27, 27, 26, 26, 25, 24, 23, 21,
            18, 17, 17, 18, 18, 17, 16, 14, 13, 12, 13, 15, 16, 16, 16, 15,
            14, 12, 10, 8, 7, 8, 8, 8, 7, 6, 5, 4, 3, 2, 0, 0,
        ],
        [
            new(89, 38), new(98, 82), new(38, 94), new(107, 134),
            new(66, 138), new(112, 198), new(75, 182),
        ],
        (14, 28, 42), (14, 18, 20), Sloped: false);

    private static Anatomy? Profile(BrainShape shape) => shape switch
    {
        BrainShape.Felinid => Felinid,
        BrainShape.Vulpkanin => Vulpkanin,
        BrainShape.Reptile => Reptile,
        BrainShape.Vox => Vox,
        BrainShape.Shark => Shark,
        BrainShape.Arachnid => Arachnid,
        BrainShape.Xenomorph => Xenomorph,
        BrainShape.Diona => Diona,
        BrainShape.Moth => Moth,
        _ => null,
    };

    public static BrainPoint Center(int index, BrainShape shape)
    {
        var centers = Profile(shape)?.Centers ?? Centers;
        var p = centers[index % Half];
        if (shape == BrainShape.Processor)
        {
            p = (index % Half) switch
            {
                0 => new(89, 34), 1 => new(89, 82), 2 => new(39, 58),
                3 => new(98, 130), 4 => new(39, 106), 5 => new(98, 198), _ => new(39, 174),
            };
        }

        return index < Half ? p : p with { X = (byte) (255 - p.X) };
    }

    public static int Locate(BrainPoint point, BrainShape shape)
    {
        var row = point.Y / 4;
        var col = Math.Min(point.X, 255 - point.X) * 56 / 256;
        var side = point.X < 128 ? 0 : Half;
        if (shape == BrainShape.Processor)
        {
            var slope = (col - 1) / 2;
            if (col is < 2 or >= 27 || row < 14 - slope || row > 48 + slope)
                return -1;
            if (row < 15 + slope)
                return side + (col < 14 ? 2 : row < 14 ? 0 : 1);
            return side + (row < 32 + slope ? 3 : 5) + (col < 14 ? 1 : 0);
        }

        if (Profile(shape) is { } anatomy)
        {
            var sector = anatomy.Sector(row, col);
            return sector < 0 ? -1 : side + sector;
        }

        if (col < 28 - Width[row] || col >= 26 && (row < 4 || row > 59))
            return -1;
        var zone = row <= 12 + col / 6 ? 0
            : row <= 26 + col / 6 ? (col >= 15 + MathF.Floor((row - 18) / 5f) ? 1 : 2)
            : row <= 41 + col / 6 ? (col >= 13 + MathF.Floor((row - 32) / 4f) ? 3 : 4)
            : col >= 19 + MathF.Floor((row - 52) / 6f) ? 5 : 6;
        return side + zone;
    }

    public static int Bit(int index) => 1 << index;
}

[ByRefEvent]
public record struct BrainStimulusEvent(BrainFunction Function, bool Left);

[ByRefEvent]
public record struct BrainTreatmentEvent(int Index, BrainFunction Function, bool Treated = false);

[ByRefEvent]
public record struct BrainActivityQuery(int Foci = 0, float Response = 0f);

[ByRefEvent]
public record struct BrainImpactEvent(float Damage, bool Penetrating);

[ByRefEvent]
public readonly record struct ProcessorFaultChangedEvent;

[Serializable, NetSerializable]
public sealed class BrainView
{
    public BrainShape Shape;
    public string Palette = "";
    public BrainPoint[] Contacts = [];
    public byte[] Damage = [];
    public byte[] Blood = [];
    public byte[] Swelling = [];
    public int Shorts;
    public int EmptySockets;
    public int Hot;
    public int Bleeding;
    public int Pressure;
}
