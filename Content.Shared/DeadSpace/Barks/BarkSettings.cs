// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Humanoid;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Barks;

/// <summary>
/// Limits of the bark settings and how a phrase turns into syllables.
/// </summary>
public static class BarkSettings
{
    public const float MinPitch = 0.75f;
    public const float MaxPitch = 1.35f;
    public const float MinSpeed = 0.6f;
    public const float MaxSpeed = 1.6f;

    /// <summary>
    /// The most syllables one phrase babbles, however long it is.
    /// </summary>
    public const int MaxSyllables = 24;

    public static readonly ProtoId<BarkVoicePrototype> FallbackVoice = "BarkSpeak1";

    /// <summary>
    /// The profile's voice when the player wants their character to make only the usual speech sound.
    /// </summary>
    public const string Off = "Off";

    public static ProtoId<BarkVoicePrototype> DefaultVoice(Sex sex) => sex switch
    {
        Sex.Male => "BarkMaleStandard",
        Sex.Female => "BarkFemaleStandard",
        _ => FallbackVoice,
    };

    public static float ClampPitch(float pitch) => float.IsFinite(pitch) ? Math.Clamp(pitch, MinPitch, MaxPitch) : 1f;

    public static float ClampSpeed(float speed) => float.IsFinite(speed) ? Math.Clamp(speed, MinSpeed, MaxSpeed) : 1f;

    /// <summary>
    /// How many syllables a phrase has, counted as runs of vowels (a word with none still counts once), and whether it
    /// reads as a question or a shout.
    /// </summary>
    public static (int Syllables, BarkTone Tone) Shape(string message)
    {
        var syllables = 0;
        var inVowels = false;
        var wordHasVowel = false;
        var inWord = false;
        var letters = 0;
        var upper = 0;

        foreach (var c in message)
        {
            if (!char.IsLetter(c))
            {
                if (inWord && !wordHasVowel)
                    syllables++;

                inWord = wordHasVowel = inVowels = false;
                continue;
            }

            letters++;
            if (char.IsUpper(c))
                upper++;

            inWord = true;
            var vowel = IsVowel(c);
            if (vowel && !inVowels)
            {
                syllables++;
                wordHasVowel = true;
            }

            inVowels = vowel;
        }

        if (inWord && !wordHasVowel)
            syllables++;

        var end = message.TrimEnd();
        var tone = end.EndsWith('?') ? BarkTone.Ask
            : end.EndsWith('!') || letters > 3 && upper * 2 > letters ? BarkTone.Exclaim
            : BarkTone.Plain;

        return (Math.Clamp(syllables, 1, MaxSyllables), tone);
    }

    private static bool IsVowel(char c) => char.ToLowerInvariant(c) switch
    {
        'a' or 'e' or 'i' or 'o' or 'u' or 'y' => true,
        'а' or 'е' or 'ё' or 'и' or 'о' or 'у' or 'ы' or 'э' or 'ю' or 'я' => true,
        _ => false,
    };
}
