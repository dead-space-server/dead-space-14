// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoScopeComponent : Component;

[Serializable, NetSerializable]
public enum GizmoScopeKey : byte
{
    Monitor,
}

[Serializable, NetSerializable]
public sealed class GizmoScopeCommand(bool step) : BoundUserInterfaceMessage
{
    public readonly bool Step = step;
}

[Serializable, NetSerializable]
public sealed class GizmoScopeFrame(string source, int[] lines, string[] functions, string lastEvent,
    string[] variables, string[] pins, string error, bool paused, int remaining) : BoundUserInterfaceMessage
{
    public readonly string Source = source;
    public readonly int[] Lines = lines;
    public readonly string[] Functions = functions;
    public readonly string LastEvent = lastEvent;
    public readonly string[] Variables = variables;
    public readonly string[] Pins = pins;
    public readonly string Error = error;
    public readonly bool Paused = paused;
    public readonly int Remaining = remaining;
    public string[] Photograph = [];
    public string[] MapRows = [];
    public Dictionary<int, int> Costs = new();
    public string[] Profile = [];
    public Dictionary<int, int> Heat = new();
    public int Capacity;
    public int Dropped;
    public int Memory;
}
