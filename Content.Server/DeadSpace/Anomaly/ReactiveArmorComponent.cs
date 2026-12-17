// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Anomaly;

/// <summary>Броня, которая отвечает на атаку свойством вставленного ядра аномалии.</summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(ReactiveArmorSystem))]
public sealed partial class ReactiveArmorComponent : Component
{
    [DataField]
    public string CoreSlotId = "core_slot";

    [DataField]
    public float Chance = 0.5f;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    [DataField, AutoPausedField]
    public TimeSpan NextReaction;

    /// <summary>Дальше этого расстояния ответ до нападающего не достаёт.</summary>
    [DataField]
    public float Range = 5f;

    [DataField(required: true)]
    public List<ReactiveArmorReaction> Reactions = new();

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("RadiationPulse");
}

[DataDefinition]
public sealed partial class ReactiveArmorReaction
{
    [DataField(required: true)]
    public HashSet<EntProtoId> Cores = new();

    [DataField(required: true)]
    public ReactiveArmorEffect Effect;

    /// <summary>Что появляется вокруг владельца при <see cref="ReactiveArmorEffect.Spawn"/>.</summary>
    [DataField]
    public EntProtoId? Spawn;

    /// <summary>Урон нападающему, а для <see cref="ReactiveArmorEffect.Heal"/> изменение урона владельца.</summary>
    [DataField]
    public DamageSpecifier? Damage;
}

public enum ReactiveArmorEffect : byte
{
    Ignite,
    Freeze,
    Shock,
    Repulse,
    Teleport,
    Heal,
    Emp,
    Slip,
    Spawn,
}
