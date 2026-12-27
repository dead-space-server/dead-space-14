// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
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

/// <summary>Частицы, из которых набирают комбинацию.</summary>
[Serializable, NetSerializable]
public enum AnomalyParticle : byte
{
    Alpha,
    Beta,
    Gamma,
    Phi,
    /// <summary>Только у модернизированного оружия, в обычные комбинации не входит.</summary>
    Omega,
}

public static class AnomalyParticles
{
    public const int ComboSize = 3;
    private const string Symbols = "αβγφω";

    /// <summary>Частицы, доступные всем излучателям.</summary>
    public static readonly AnomalyParticle[] Basic =
        { AnomalyParticle.Alpha, AnomalyParticle.Beta, AnomalyParticle.Gamma, AnomalyParticle.Phi };

    /// <summary>
    /// Все комбинации, на которые аномалия реагирует по-своему. Из четырёх частиц без учёта порядка
    /// получается ровно двадцать троек, и каждой достаётся свой тип снаряда.
    /// </summary>
    public static readonly AnomalousParticleType[] Types =
        Array.FindAll(Enum.GetValues<AnomalousParticleType>(), type => type != AnomalousParticleType.Default);

    public static readonly AnomalyParticleEffect[] Effects = Enum.GetValues<AnomalyParticleEffect>();

    private static readonly Dictionary<AnomalousParticleType, AnomalyParticle[]> Combos = MakeCombos();

    private static Dictionary<AnomalousParticleType, AnomalyParticle[]> MakeCombos()
    {
        var combos = new Dictionary<AnomalousParticleType, AnomalyParticle[]>
        {
            [AnomalousParticleType.Default] = Enumerable.Repeat(AnomalyParticle.Omega, ComboSize).ToArray(),
        };
        var next = 0;
        for (var a = 0; a < Basic.Length; a++)
        {
            for (var b = a; b < Basic.Length; b++)
            {
                for (var c = b; c < Basic.Length; c++)
                {
                    combos[Types[next++]] = new[] { Basic[a], Basic[b], Basic[c] };
                }
            }
        }

        return combos;
    }

    /// <summary>Кладёт частицу в свободный слот. Если слоты заполнены, набор сбрасывается.</summary>
    public static void Add(List<AnomalyParticle> slots, AnomalyParticle particle)
    {
        if (slots.Count >= ComboSize)
        {
            slots.Clear();
            return;
        }

        if (particle != AnomalyParticle.Omega)
        {
            slots.Add(particle);
            return;
        }

        slots.Clear();
        slots.AddRange(Combos[AnomalousParticleType.Default]);
    }

    /// <summary>Какому снаряду соответствует набор. Порядок частиц не важен.</summary>
    public static bool TryGetType(IEnumerable<AnomalyParticle> slots, out AnomalousParticleType type)
    {
        var sorted = slots.Order().ToArray();
        foreach (var (found, combo) in Combos)
        {
            if (!combo.SequenceEqual(sorted))
                continue;

            type = found;
            return true;
        }

        type = default;
        return false;
    }

    public static bool TryGetCombo(AnomalousParticleType type, out AnomalyParticle[] combo)
    {
        return Combos.TryGetValue(type, out combo!);
    }

    public static string GetName(AnomalyParticle particle)
    {
        return Symbols[(int) particle].ToString();
    }

    public static string GetName(IEnumerable<AnomalyParticle> combo)
    {
        return string.Concat(combo.Select(particle => GetName(particle)));
    }

    public static string GetName(AnomalousParticleType type)
    {
        return GetName(Combos[type]);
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
