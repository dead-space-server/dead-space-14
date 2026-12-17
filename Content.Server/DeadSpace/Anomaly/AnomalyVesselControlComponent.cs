// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Anomaly;
using Content.Shared.Anomaly;
using Content.Shared.DeadSpace.Anomaly;

namespace Content.Server.DeadSpace.Anomaly;

/// <summary>Сопоставления частиц, которые учёные отметили на сосуде, и награда за них.</summary>
[RegisterComponent, Access(typeof(AnomalySystem))]
public sealed partial class AnomalyVesselControlComponent : Component
{
    [ViewVariables]
    public Dictionary<AnomalousParticleType, AnomalyParticleEffect> Matches = new();

    /// <summary>Очки за полностью верные сопоставления на аномалии средней опасности.</summary>
    [DataField]
    public float Reward = 30000f;
}
