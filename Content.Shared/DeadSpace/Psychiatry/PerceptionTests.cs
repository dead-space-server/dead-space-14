// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Psychiatry;

public enum VisualResponse : byte
{
    Still,
    Drift,
    Fright,
}

[Serializable, NetSerializable]
public enum InkblotReaction : byte
{
    Motion,
    Apparition,
    Whisper,
    Ended,
}

public readonly record struct InkblotExposure(TimeSpan Start, bool Revealed)
{
    public float Fear(TimeSpan now)
    {
        var seconds = (float) (now - Start).TotalSeconds;
        if (!Revealed)
            return Math.Clamp(0.18f + seconds * 0.6f, 0.18f, 0.90f);

        return seconds <= 0.45f ? 1f : 0.95f + 0.05f * MathF.Cos((seconds - 0.45f) * 5f);
    }
}

[Serializable, NetSerializable]
public sealed class InkblotReactionMessage(InkblotReaction reaction) : BoundUserInterfaceMessage
{
    public readonly InkblotReaction Reaction = reaction;
}

[Serializable, NetSerializable]
public sealed class StartSignalMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class SignalReactionMessage(int slot) : BoundUserInterfaceMessage
{
    public readonly int Slot = slot;
}

[Serializable, NetSerializable]
public enum SignalPulse : byte
{
    Short,
    Long,
    Double,
    Gap,
    Triple,
}

[Serializable, NetSerializable]
public sealed class PositronicSignal(NetEntity target, TimeSpan start, SignalPulse[] pulses,
    int first, int second, SignalPulse firstChange, SignalPulse secondChange)
    : BoundUserInterfaceState
{
    public const int Count = 6;
    public const float Interval = 0.9f;
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(15);

    public readonly NetEntity Target = target;
    public readonly TimeSpan Start = start;
    public readonly SignalPulse[] Pulses = pulses;
    private readonly int _first = first;
    private readonly int _second = second;
    private readonly SignalPulse _firstChange = firstChange;
    private readonly SignalPulse _secondChange = secondChange;

    public float Position(TimeSpan now) => (float) (now - Start).TotalSeconds / Interval;

    public SignalPulse Read(int slot, VisualResponse response)
    {
        if (response == VisualResponse.Fright)
        {
            if (slot == _first)
                return _firstChange;
            if (slot == _second)
                return _secondChange;
        }

        if (response == VisualResponse.Drift && slot == _first)
            return Pulses[slot] == SignalPulse.Short ? SignalPulse.Long : SignalPulse.Short;

        return Pulses[slot];
    }
}
