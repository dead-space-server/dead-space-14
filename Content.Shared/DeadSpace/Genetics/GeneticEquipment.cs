// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Limbs;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable]
public readonly record struct GeneticHitPart(NetEntity Entity, LimbZone Zone, int Index);

[ByRefEvent]
public readonly record struct GeneticTissueAtrophiedEvent;

[Serializable, NetSerializable]
public readonly record struct GeneticEquipmentSlot(string BaseSlot, int Index)
{
    public const string Group = "GeneticEquipment";
    public const string Prefix = "genetic-worn-";
    public static readonly string[] HeadSlots = ["head", "mask", "eyes", "ears"];

    public string Name => $"{Prefix}{BaseSlot}-{Index}";

    public static bool Covers(string slot, GeneticHitPart hit)
    {
        return hit.Zone switch
        {
            LimbZone.Head => Array.Exists(HeadSlots, name => slot == new GeneticEquipmentSlot(name, hit.Index).Name),
            LimbZone.ArmLeft or LimbZone.ArmRight or LimbZone.HandLeft or LimbZone.HandRight =>
                slot == new GeneticEquipmentSlot("gloves", hit.Index / 2).Name,
            LimbZone.LegLeft or LimbZone.LegRight or LimbZone.FootLeft or LimbZone.FootRight =>
                slot == new GeneticEquipmentSlot("shoes", hit.Index / 2).Name,
            _ => false,
        };
    }
}
