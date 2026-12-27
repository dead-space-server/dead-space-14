// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Anomaly;
using Content.Shared.Anomaly;
using Content.Shared.DeadSpace.Anomaly;

namespace Content.Server.DeadSpace.Anomaly;

/// <summary>
/// Аномалия реагирует на весь спектр частиц, соответствие случайное.
/// Без этого компонента (бехонкеры) работают четыре старых типа частиц.
/// </summary>
[RegisterComponent, Access(typeof(AnomalySystem))]
public sealed partial class AnomalyParticleProfileComponent : Component
{
    [ViewVariables]
    public Dictionary<AnomalousParticleType, AnomalyParticleEffect> Effects = new();

    /// <summary>Последние реакции на частицы, их показывает сканер. Новые в конце.</summary>
    [ViewVariables]
    public List<(AnomalousParticleType Particle, AnomalyParticleEffect Effect, bool Spent)> Observed = new();

    /// <summary>Что частицы уже изменили после последнего импульса. До следующего импульса второй раз не выйдет.</summary>
    [ViewVariables]
    public HashSet<AnomalyParticleEffect> Spent = new();

    /// <summary>Во сколько раз больше данных даёт извлечение.</summary>
    [DataField]
    public float RewardMultiplier = 1f;

    /// <summary>Очки сверх награды, если верна хотя бы одна запись.</summary>
    [DataField]
    public float RewardBonus;

    /// <summary>Шанс появиться распадающейся, иначе аномалия сразу растёт.</summary>
    [DataField]
    public float DecayChance = 0.35f;

    /// <summary>До скольких рад в секунду частицы разгоняют излучение.</summary>
    [DataField]
    public float MaxRadiation = 4f;

    /// <summary>Видимость после частицы невидимости: 1 видно полностью, -1 не видно совсем.</summary>
    [DataField]
    public float HiddenVisibility;

    // Что частицы изменили в теле. Заражённому это возвращается после излечения.
    [ViewVariables]
    public Vector2? OriginalScale;

    [ViewVariables]
    public bool AddedStealth;

    [ViewVariables]
    public bool AddedRadiation;
}
