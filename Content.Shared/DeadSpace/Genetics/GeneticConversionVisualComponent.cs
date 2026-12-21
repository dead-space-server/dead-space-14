// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Genetics;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GeneticConversionVisualComponent : Component
{
    public const string DefaultProfile = "human";

    [AutoNetworkedField] public TimeSpan StartsAt;
    [AutoNetworkedField] public TimeSpan EndsAt;
    [AutoNetworkedField] public bool Infector;
    [AutoNetworkedField] public string GrowthProfile = DefaultProfile;
    [AutoNetworkedField] public string GrowthFallback = DefaultProfile;
}
