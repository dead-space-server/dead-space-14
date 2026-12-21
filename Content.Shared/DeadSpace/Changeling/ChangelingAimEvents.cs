// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Changeling;

[Serializable, NetSerializable]
public sealed class ChangelingAimSample(Vector2 direction) : EntityEventArgs
{
    public Vector2 Direction { get; } = direction;
}

[Serializable, NetSerializable]
public readonly record struct ChangelingAimRay(Vector2 Start, Vector2 End);

[Serializable, NetSerializable]
public sealed class ChangelingAimSnapshot(MapId map, ChangelingAimRay[] rays) : EntityEventArgs
{
    public MapId Map { get; } = map;
    public ChangelingAimRay[] Rays { get; } = rays;
}
