// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.VendingMachines;

/// <summary>
/// A restock box ordered without some of its goods: restocking leaves their stock as it was.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VendingRestockFilterComponent : Component
{
    /// <summary>
    /// Goods left out, with how many of each the full box would bring.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<string, uint> Removed = new();
}
