// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.FixedPoint;

namespace Content.Shared.DeadSpace.Mobs;

/// <summary>
/// Raised on a mob when its damage is scaled to another body (a polymorph and back): the dead threshold to scale by.
/// Something that raised the threshold without giving real health (the memento mori) puts the true one back here.
/// </summary>
[ByRefEvent]
public record struct ScaledDamageThresholdEvent(FixedPoint2 Threshold);
