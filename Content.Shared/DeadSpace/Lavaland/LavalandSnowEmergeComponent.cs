// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Lavaland;

/// <summary>Climbing out from under the snow: drawn sunk in it, coming up from the head to the feet.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LavalandSnowEmergeComponent : Component
{
    [DataField, AutoNetworkedField]
    public TimeSpan Start;

    /// <summary>Seconds.</summary>
    [DataField, AutoNetworkedField]
    public float Duration = 2f;
}
