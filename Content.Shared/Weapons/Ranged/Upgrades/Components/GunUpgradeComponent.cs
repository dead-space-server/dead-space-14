using Content.Shared.Tag;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Weapons.Ranged.Upgrades.Components;

/// <summary>
/// Used to denote compatibility with <see cref="UpgradeableGunComponent"/>. Does not contain explicit behavior.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(GunUpgradeSystem))]
public sealed partial class GunUpgradeComponent : Component
{
    /// <summary>
    /// Tags naming the kind of the upgrade. DS14: they no longer stop duplicates, only the gun's capacity does.
    /// </summary>
    [DataField]
    public List<ProtoId<TagPrototype>> Tags = new();

    /// <summary>
    /// Markup added to the gun on examine to display the upgrades.
    /// </summary>
    [DataField]
    public LocId ExamineText;

    // DS14-start
    /// <summary>How much of the gun's capacity it takes up, percent.</summary>
    [DataField]
    public int Cost = 30;
    // DS14-end
}
