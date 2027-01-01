// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.Necromorphs.Unitology.Components;

/// <summary>
/// A head of the unitologists in the middle of the rite: types its words letter by letter, and everyone around sees them.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class UnitologyRiteComponent : Component
{
    [DataField, AutoNetworkedField]
    public string Phrase = string.Empty;

    /// <summary>The voice name over the bubble, as in ordinary speech.</summary>
    [DataField, AutoNetworkedField]
    public string Speaker = string.Empty;

    /// <summary>How many letters of <see cref="Phrase"/> are already typed.</summary>
    [DataField, AutoNetworkedField]
    public int Typed;

    [ViewVariables]
    public EntityUid Target;

    /// <summary>Guards the rite: ends it on a move, a hit or a timeout.</summary>
    [ViewVariables]
    public DoAfterId? DoAfter;

    [ViewVariables]
    public TimeSpan MinEnd;
}

/// <summary>One letter from the performer of the rite. The server compares it with the phrase itself.</summary>
[Serializable, NetSerializable]
public sealed class UnitologyRiteLetterEvent(char letter) : EntityEventArgs
{
    public readonly char Letter = letter;
}

public static class UnitologyRite
{
    public const string Font = "Underdog";

    /// <summary>Case does not matter, and neither do the signs that are awkward to type.</summary>
    public static bool Matches(char expected, char typed)
    {
        return Fold(expected) == Fold(typed);
    }

    private static char Fold(char symbol)
    {
        return char.ToLowerInvariant(symbol) switch
        {
            'ё' => 'е',
            '—' or '–' => '-',
            var other => other,
        };
    }

    public static string Markup(string text)
    {
        return $"[font=\"{Font}\" size=14][color=#e03030]{FormattedMessage.EscapeText(text)}[/color][/font]";
    }
}
