// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GizmoBoardComponent : Component
{
    [DataField]
    public string SpriteState = "board8";

    [DataField, AutoNetworkedField]
    public int Width = 14;

    [DataField, AutoNetworkedField]
    public int Height = 10;

    [DataField, AutoNetworkedField]
    public int Copper = 90;

    [DataField, AutoNetworkedField]
    public int MaxParts = 8;

    [DataField, AutoNetworkedField]
    public GizmoBoardStage Stage = GizmoBoardStage.Blank;

    [DataField, AutoNetworkedField]
    public GizmoBoardLayout Layout = new();

    [DataField, AutoNetworkedField]
    public Dictionary<string, float> Joints = new();

    [DataField, AutoNetworkedField]
    public float EtchQuality;

    [DataField, AutoNetworkedField]
    public string Source = "";

    [DataField, AutoNetworkedField]
    public string Blocks = "";

    [DataField, AutoNetworkedField]
    public bool Harmful;

    [DataField]
    public string PartsContainer = "gizmo_parts";

    [DataField]
    public List<string> Trace = new();

    [DataField]
    public Dictionary<int, Robust.Shared.Map.EntityCoordinates> Route = new();

    [DataField]
    public float? StoredCharge;

    [DataField]
    public Dictionary<string, string> Memory = new();
}
