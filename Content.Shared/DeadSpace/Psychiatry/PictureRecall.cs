// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Psychiatry;

[RegisterComponent, NetworkedComponent]
public sealed partial class MemoryCardComponent : Component
{
    [DataField(required: true)] public byte Picture;
}

[Serializable, NetSerializable]
public enum MemoryCardUiKey : byte
{
    Key,
}

public readonly record struct PictureRecall(int Seed, int Severity)
{
    public static readonly EntProtoId[] Pictures =
    [
        "FoodApple", "FoodBanana", "FoodCarrot", "FoodWatermelon", "FoodBreadPlain", "FoodCheeseSlice",
        "Wrench", "Crowbar", "BikeHorn", "ClothingHeadHatHardhatYellow", "ClothingHeadHatTophat",
        "ClothingMaskGas", "Handcuffs", "Beaker", "ToolboxMechanical", "FlashlightLantern",
    ];

    public byte Show(byte picture)
    {
        if (Severity == 0)
            return picture;

        var order = new byte[Pictures.Length];
        for (byte i = 0; i < order.Length; i++)
            order[i] = i;
        new System.Random(Seed).Shuffle(order);
        var slot = Array.IndexOf(order, picture);
        return slot >= 0 && slot < Severity * 4 ? order[slot ^ 1] : picture;
    }
}
