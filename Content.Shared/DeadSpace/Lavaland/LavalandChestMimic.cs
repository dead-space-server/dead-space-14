// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Lavaland;

[Serializable, NetSerializable]
public enum LavalandChestMimicVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum LavalandChestMimicLayers : byte
{
    Base,
}

[Serializable, NetSerializable]
public enum LavalandChestMimicState : byte
{
    /// <summary>A chest like any other.</summary>
    Sleep,

    /// <summary>Bares its teeth, about to run.</summary>
    Open,

    Run,

    /// <summary>Crouched, about to leap.</summary>
    Crouch,

    Dead,
}
