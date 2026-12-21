// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Genetics;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GeneticCropComponent : Component
{
    [DataField, AutoNetworkedField] public int Line;
    [DataField, AutoNetworkedField] public int Secondary;
    [DataField, AutoNetworkedField] public int Generation = 1;
    [DataField, AutoNetworkedField] public bool Venus;

    public bool Has(int line) => Line == line || Secondary == line;
}

[ByRefEvent]
public struct CheckDormancyEvent
{
    public bool Dormant;
}

[RegisterComponent]
public sealed partial class CultivarFruitComponent : Component;

[ByRefEvent]
public struct VenusHybridEvent;
