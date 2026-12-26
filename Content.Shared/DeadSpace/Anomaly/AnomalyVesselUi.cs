// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Anomaly;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Anomaly;

/// <summary>Что частица делает с аномалией. У каждой аномалии своё соответствие частиц и последствий.</summary>
[Serializable, NetSerializable]
public enum AnomalyParticleEffect : byte
{
    SeverityUp,
    SeverityDown,
    Growth,
    Decay,
    Stabilize,
    HealthUp,
    HealthDown,
    SizeUp,
    SizeDown,
    Invisible,
    Visible,
    RadiationUp,
    RadiationDown,
    PulseDelay,
    PulseHasten,
    PulseTrigger,
    Behavior,
    Teleport,
    Resonance,
    Shockwave,
}

public static class AnomalyParticles
{
    /// <summary>Все частицы, на которые аномалия реагирует по-своему.</summary>
    public static readonly AnomalousParticleType[] Types =
        Array.FindAll(Enum.GetValues<AnomalousParticleType>(), type => type != AnomalousParticleType.Default);

    public static readonly AnomalyParticleEffect[] Effects = Enum.GetValues<AnomalyParticleEffect>();

    public static string GetLocKey(AnomalousParticleType type)
    {
        return $"anomaly-particles-{type.ToString().ToLowerInvariant()}";
    }

    public static string GetLocKey(AnomalyParticleEffect effect)
    {
        return $"anomaly-effect-{effect.ToString().ToLowerInvariant()}";
    }
}

[Serializable, NetSerializable]
public enum AnomalyVesselUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class AnomalyVesselBuiState(bool hasAnomaly, Dictionary<AnomalousParticleType, AnomalyParticleEffect> matches)
    : BoundUserInterfaceState
{
    public readonly bool HasAnomaly = hasAnomaly;
    public readonly Dictionary<AnomalousParticleType, AnomalyParticleEffect> Matches = matches;
}

/// <summary>Сопоставить частицу с последствием. null убирает сопоставление.</summary>
[Serializable, NetSerializable]
public sealed class AnomalyVesselMatchMessage(AnomalousParticleType particle, AnomalyParticleEffect? effect) : BoundUserInterfaceMessage
{
    public readonly AnomalousParticleType Particle = particle;
    public readonly AnomalyParticleEffect? Effect = effect;
}

[Serializable, NetSerializable]
public sealed class AnomalyVesselExtractMessage : BoundUserInterfaceMessage;
