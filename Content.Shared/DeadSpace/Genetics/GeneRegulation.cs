// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, NetSerializable]
public readonly record struct GeneticSwitchInfo(string Gene, GeneDriver Driver, byte Decay, bool Hidden, bool Expressed);

public static class GeneticRegulation
{
    public static string? Source(GeneDriver driver) => driver switch
    {
        GeneDriver.Darkness => "GeneticsDarksight",
        GeneDriver.Vacuum => "GeneticsOxygenReserve",
        GeneDriver.Alcohol => "GeneticsLivingBrewery",
        GeneDriver.Coffee => "GeneticsHunger",
        GeneDriver.Water => "GeneticsAquaphobia",
        GeneDriver.Critical => "GeneticsPaleRepair",
        _ => null,
    };
}

public sealed partial class GeneticSwitchEvent : InstantActionEvent;
public sealed partial class GeneticEyelidEvent : InstantActionEvent;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GeneticSightComponent : Component
{
    [DataField, AutoNetworkedField] public bool Covered;
    [DataField, AutoNetworkedField] public byte Glare;
}
