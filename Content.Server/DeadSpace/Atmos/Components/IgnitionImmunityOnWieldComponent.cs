// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.Atmos.Components;

/// <summary>
///     Grants ignition immunity to the user while this item is wielded in two hands.
/// </summary>
[RegisterComponent]
public sealed partial class IgnitionImmunityOnWieldComponent : Component
{
    /// <summary>
    ///     The entity currently wielding this item, if any.
    /// </summary>
    public EntityUid? User;
}
