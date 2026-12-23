// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Vampire;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireHuntComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField] public NetEntity Map;
    [AutoNetworkedField] public Dictionary<NetEntity, Vector2> Hearts = new();

    [AutoNetworkedField] public List<Vector2> Trails = new();
    public bool TrailOnly;
    public readonly Dictionary<EntityUid, Vector2> LastTrail = new();
    public TimeSpan Expires;
    public TimeSpan RefreshAt;
    public float Range;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class VampireDousedLightComponent : Component
{
    public TimeSpan Expires;
}
