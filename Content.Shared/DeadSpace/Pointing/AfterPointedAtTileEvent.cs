// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Map;

namespace Content.Shared.DeadSpace.Pointing;

[ByRefEvent]
public readonly record struct AfterPointedAtTileEvent(EntityCoordinates Position);
