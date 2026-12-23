// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Barks;

public enum BarkTone : byte
{
    Plain,
    Ask,
    Exclaim,
}

/// <summary>
/// Sent to everyone close enough to hear: someone said something of this shape in this voice. The words themselves
/// are not sent.
/// </summary>
[Serializable, NetSerializable]
public sealed class BarkSpokeEvent : EntityEventArgs
{
    public NetEntity Speaker;
    public ProtoId<BarkVoicePrototype> Voice;
    public float Pitch;
    public float Speed;
    public byte Syllables;
    public BarkTone Tone;
    public bool Whisper;

    public BarkSpokeEvent(NetEntity speaker, ProtoId<BarkVoicePrototype> voice, float pitch, float speed,
        byte syllables, BarkTone tone, bool whisper)
    {
        Speaker = speaker;
        Voice = voice;
        Pitch = pitch;
        Speed = speed;
        Syllables = syllables;
        Tone = tone;
        Whisper = whisper;
    }
}
