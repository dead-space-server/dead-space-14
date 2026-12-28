// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Body.Limbs;

/// <summary>Raised on a body to ask whether something keeps <see cref="Zone"/> from being torn off.</summary>
[ByRefEvent]
public record struct LimbSeverProofEvent(LimbZone Zone, bool Proof = false);
