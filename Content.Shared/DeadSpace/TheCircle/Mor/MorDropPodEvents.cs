// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.TheCircle.Mor;

[Serializable, NetSerializable]
public enum MorDropPodVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum MorDropPodState : byte
{
    /// <summary>Waiting for the Mor.</summary>
    Open,

    /// <summary>The Mor is inside, choosing where to land.</summary>
    Closed,

    /// <summary>Gone from the base, not yet seen over the station.</summary>
    Flying,

    Falling,

    /// <summary>Stands where it fell, still shut.</summary>
    Landed,

    /// <summary>Used up.</summary>
    Empty,
}

public sealed partial class MorDropPodLandActionEvent : InstantActionEvent;

public sealed partial class MorDropPodLeaveActionEvent : InstantActionEvent;
