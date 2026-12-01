// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Barks;

/// <summary>
/// A voice a character babbles in when they talk: one short sound per syllable of what they say.
/// </summary>
[Prototype("barkVoice")]
public sealed partial class BarkVoicePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// The syllable. A collection gives a different take each time.
    /// </summary>
    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    /// <summary>
    /// Takes the last syllable of a question, if the voice has one; otherwise the last syllable is pitched up.
    /// </summary>
    [DataField]
    public SoundSpecifier? AskSound;

    /// <summary>
    /// Takes the last syllable of a shout, if the voice has one.
    /// </summary>
    [DataField]
    public SoundSpecifier? ExclaimSound;

    /// <summary>
    /// Seconds between syllables at normal speed; long sounds want long gaps.
    /// </summary>
    [DataField]
    public float Gap = 0.12f;

    [DataField]
    public float Pitch = 1f;

    /// <summary>
    /// Loudness correction in decibels, to even the voices out.
    /// </summary>
    [DataField]
    public float Volume;

    /// <summary>
    /// Whether players may pick it for their characters.
    /// </summary>
    [DataField]
    public bool RoundStart = true;
}
