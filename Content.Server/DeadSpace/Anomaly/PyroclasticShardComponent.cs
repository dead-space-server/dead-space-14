// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Audio;

namespace Content.Server.DeadSpace.Anomaly;

/// <summary>Сгусток энергии: топливо для любого переносного генератора. В незащищённых руках может взорваться.</summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(PyroclasticShardSystem))]
public sealed partial class PyroclasticShardComponent : Component
{
    /// <summary>Сколько твёрдого топлива даёт один сгусток.</summary>
    [DataField]
    public int SolidFuel = 500;

    /// <summary>Сколько жидкого топлива даёт один сгусток.</summary>
    [DataField]
    public int LiquidFuel = 50;

    [DataField]
    public float ExplosionChance = 0.1f;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>Пусто, пока сгусток никто не держит голыми руками.</summary>
    [DataField, AutoPausedField]
    public TimeSpan? NextCheck;

    [DataField]
    public SoundSpecifier WarningSound = new SoundPathSpecifier("/Audio/Effects/sizzle.ogg");

    [DataField]
    public SoundSpecifier FuelSound = new SoundPathSpecifier("/Audio/Effects/sizzle.ogg");
}
