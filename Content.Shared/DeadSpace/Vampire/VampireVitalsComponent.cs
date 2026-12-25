// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Vampire;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireVitalsComponent : Component
{
    public static readonly ProtoId<AlertPrototype> ReserveAlert = "VampireReserve";
    public static readonly ProtoId<AlertPrototype> StudyAlert = "VampireStudy";

    [AutoNetworkedField] public float Blood;
    [AutoNetworkedField] public int Insight;
}
