// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Anomaly;

/// <summary>
/// Полезное свойство аномалии. Включается резонансной частицей, действует в радиусе и понемногу повышает опасность.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AnomalyResonanceSystem))]
public sealed partial class AnomalyResonanceComponent : Component
{
    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(3);

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(5);

    [DataField]
    public float Range = 5f;

    [DataField]
    public float SeverityPerTick = 0.005f;

    [DataField, AutoPausedField]
    public TimeSpan? EndTime;

    [DataField, AutoPausedField]
    public TimeSpan NextTick;

    /// <summary>Каждый такт рядом появляется один случайный предмет из списка.</summary>
    [DataField]
    public List<EntProtoId> Spawns = new();

    /// <summary>Меньше единицы: существа в радиусе тяжелеют и двигаются медленнее.</summary>
    [DataField]
    public float SpeedModifier = 1f;

    /// <summary>Отрицательный урон лечит живых существ.</summary>
    [DataField]
    public DamageSpecifier? Damage;

    /// <summary>Джоули, которые получает каждая батарея за такт.</summary>
    [DataField]
    public float Charge;

    [DataField]
    public int PlantGrowth;

    /// <summary>Ядра аномалий в радиусе не распадаются.</summary>
    [DataField]
    public bool PreserveCores;
}
