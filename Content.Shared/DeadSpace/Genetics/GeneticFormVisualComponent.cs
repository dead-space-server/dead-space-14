// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Genetics;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticMouseGrowthComponent : Component
{
    public const float Duration = 2.1f;
    public const float Handoff = 1.94f;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GeneticFormVisualComponent : Component
{
    [AutoNetworkedField] public TimeSpan RevealAt;
    [AutoNetworkedField] public TimeSpan FullOpacityAt;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GeneticsAnimationComponent : Component
{
    [AutoNetworkedField] public string State = string.Empty;
    [AutoNetworkedField] public TimeSpan StartedAt;
    [AutoNetworkedField] public float Length;
}
