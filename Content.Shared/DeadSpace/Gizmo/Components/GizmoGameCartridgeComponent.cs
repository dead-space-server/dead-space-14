// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;
using Content.Shared.DeadSpace.Gizmo;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent]
public sealed partial class GizmoGameCartridgeComponent : Component
{
    [DataField] public int BestScore;
    [DataField] public string BestSource = "";
    public Arcade.GizmoArcadeGame.Checkpoint? Checkpoint;
    public HashSet<string> Portraits = new();
    public const int MaxSource = 32000;

    [DataField]
    public string Source = GizmoGameDocument.Example;
}

[Serializable, NetSerializable]
public sealed class GizmoGameUiState : BoundUserInterfaceState
{
    public string Source = "";

    public GizmoGameUiState(string source)
    {
        Source = source;
    }
}
