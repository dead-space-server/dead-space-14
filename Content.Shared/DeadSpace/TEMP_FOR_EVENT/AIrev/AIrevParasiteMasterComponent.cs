// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.AIrev;

/// <summary>
/// A drone that plants parasites with its <see cref="ParasiteAction"/>. Each new host may unlock an ability; when the
/// drone dies or loses this component, every host is freed of what the parasite gave them.
/// </summary>
[RegisterComponent]
public sealed partial class AIrevParasiteMasterComponent : Component
{
    [DataField]
    public EntProtoId ParasiteAction = "ActionAIrevParasite";

    [DataField]
    public int ParasiteCount;

    /// <summary>
    /// Abilities granted when the host count reaches the key.
    /// </summary>
    [DataField]
    public Dictionary<int, EntProtoId> AbilitiesToUnlock = new();

    /// <summary>
    /// Each host and the components the parasite gave them, which are all that is taken back on release: anything
    /// the host already had stays.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, HashSet<string>> Victims = new();
}
