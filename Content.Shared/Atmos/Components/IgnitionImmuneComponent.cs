namespace Content.Shared.Atmos.Components;

/// <summary>
///     Prevents an entity from being set on fire while at least one source keeps it immune.
///     Existing fire is left untouched; only ignition and positive fire stack increases are blocked.
/// </summary>
[RegisterComponent]
public sealed partial class IgnitionImmuneComponent : Component
{
    /// <summary>
    ///     Entities currently granting ignition immunity to this entity.
    /// </summary>
    public readonly HashSet<EntityUid> Sources = new();
}
