// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>A weapon whose mark, struck, heals the one who struck it and puts reagents into their blood.</summary>
[RegisterComponent]
public sealed partial class LavalandMarkerRewardComponent : Component
{
    /// <summary>Damage healed, spread evenly over all the kinds of damage they have.</summary>
    [DataField]
    public FixedPoint2 Heal;

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();
}
