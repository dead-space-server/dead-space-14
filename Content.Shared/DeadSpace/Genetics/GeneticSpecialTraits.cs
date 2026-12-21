// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticBreweryComponent : Component;

[RegisterComponent]
public sealed partial class GeneticStickyHandsComponent : Component
{
    public bool RefreshHands;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticPlantSenseComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticFaunaPheromonesComponent : Component;

[RegisterComponent]
public sealed partial class GeneticSpiritSenseComponent : Component
{
    public byte Signal;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticSharpEyeComponent : Component
{
    public bool Scoped;
}

public sealed partial class GeneticFireBreathActionEvent : WorldTargetActionEvent;

public sealed partial class GeneticStopwatchEvent : InstantActionEvent;
public sealed partial class GeneticPocketEvent : InstantActionEvent;
public sealed partial class GeneticSonarEvent : InstantActionEvent;

[RegisterComponent]
public sealed partial class GeneticCollectiveComponent : Component;

[RegisterComponent]
public sealed partial class GeneticPreservedLimbComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticDistanceVisionComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticDistributedNervesComponent : Component;
