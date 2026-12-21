// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.Salute;

/// <summary>
/// The player has just examined something worth saluting; the salute key will salute it until <see cref="Until"/>.
/// </summary>
[RegisterComponent, Access(typeof(SaluteObjectSystem))]
public sealed partial class SaluteReadyComponent : Component
{
    public EntityUid Target;
    public TimeSpan Until;
}
