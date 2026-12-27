// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Anomaly;

/// <summary>
/// Излучатель, заряд которого собирают из трёх частиц. Пока набор неполный, выстрела не будет.
/// Сами снаряды берутся из режимов стрельбы оружия или типов излучателя.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(ParticleComboSystem))]
public sealed partial class ParticleComboComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<AnomalyParticle> Slots = new();

    [ViewVariables]
    public bool Complete => Slots.Count == AnomalyParticles.ComboSize;
}

[Serializable, NetSerializable]
public enum ParticleComboUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ParticleComboAddMessage(AnomalyParticle particle) : BoundUserInterfaceMessage
{
    public readonly AnomalyParticle Particle = particle;
}

[Serializable, NetSerializable]
public sealed class ParticleComboResetMessage : BoundUserInterfaceMessage;

/// <summary>Включить или выключить стационарный излучатель.</summary>
[Serializable, NetSerializable]
public sealed class ParticleComboToggleMessage : BoundUserInterfaceMessage;
