// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Humanoid;

[Serializable, NetSerializable]
public enum GradientStyle : byte
{
    Classic = 0,
    ClassicVertical = 1,
    Checker = 2,
    StripesHorizontal = 3,
    StripesVertical = 4,
}
