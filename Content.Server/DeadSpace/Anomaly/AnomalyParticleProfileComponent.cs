// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Anomaly;
using Content.Shared.Anomaly;
using Content.Shared.DeadSpace.Anomaly;

namespace Content.Server.DeadSpace.Anomaly;

/// <summary>
/// Аномалия реагирует на весь спектр частиц, соответствие случайное.
/// Без этого компонента (заражённые, бехонкеры) работают четыре старых типа частиц.
/// </summary>
[RegisterComponent, Access(typeof(AnomalySystem))]
public sealed partial class AnomalyParticleProfileComponent : Component
{
    [ViewVariables]
    public Dictionary<AnomalousParticleType, AnomalyParticleEffect> Effects = new();

    /// <summary>Шанс появиться распадающейся, иначе аномалия сразу растёт.</summary>
    [DataField]
    public float DecayChance = 0.35f;
}
