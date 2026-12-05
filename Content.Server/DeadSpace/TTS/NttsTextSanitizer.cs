// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Content.Server.Corvax.TTS;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.TTS;

internal static class NttsTextSanitizer
{
    private static readonly Regex UnsupportedMarks = new(@"[\p{M}-[\u0301]]|(?<![АЕЁИОУЫЭЮЯаеёиоуыэюя])\u0301");
    private static readonly Regex HorizontalSpace = new(@"[^\S\n]+");
    private static readonly Regex SentenceNewline = new(@"(?<=[\p{L}\d\u0301]) *\n");
    private static readonly Regex Whitespace = new(@"\s+");
    private static readonly Regex InlineStress = new(@"\+(?=[АЕЁИОУЫЭЮЯаеёиоуыэюя])");
    private static readonly Regex Unsupported = new(@"[^a-zA-ZäöüÄÖÜßіІїЇґҐєЄа-яА-ЯёЁ0-9,;:\-+?!.…%°−/\u0301\n ]+");
    private static readonly Regex IsolatedSigns = new(@"(?:-+|(?<![\p{L}\d\u0301]))[ьъЬЪ]+(?:[ -]+[ьъЬЪ]+)*(?![\p{L}\d\u0301])");
    private static readonly Regex MissingSpace = new(@"(?<=[\p{L}\d\u0301.!?…])([.,;:!?…]+)(?=\p{L})");
    private static readonly Regex SentenceCommas = new(@"(?<!\d),(?!\s*[.!?…])|,(?!\d|\s*[.!?…])");
    private static readonly Regex Cyrillic = new("[А-Яа-яЁё]");
    private static readonly Regex NttsNumbers = new(
        @"(?<![\p{L}\p{N}.,:/+\-−])(?<sign>[+\-−])?(?<whole>[0-9]{1,9})(?:[.,](?<fraction>[0-9]{1,3}))?(?: *(?<unit>°[CС]|°|км|кг|см|мм|мл|мг|м|г|%)(?![\p{L}\p{N}]))?(?![\p{L}\p{N}]|[.,:/+\-−][0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, (string One, string Few, string Many)> NttsUnits = new(StringComparer.OrdinalIgnoreCase)
    {
        ["км"] = ("километр", "километра", "километров"),
        ["м"] = ("метр", "метра", "метров"),
        ["см"] = ("сантиметр", "сантиметра", "сантиметров"),
        ["мм"] = ("миллиметр", "миллиметра", "миллиметров"),
        ["кг"] = ("килограмм", "килограмма", "килограммов"),
        ["г"] = ("грамм", "грамма", "граммов"),
        ["мг"] = ("миллиграмм", "миллиграмма", "миллиграммов"),
        ["мл"] = ("миллилитр", "миллилитра", "миллилитров"),
        ["%"] = ("процент", "процента", "процентов"),
        ["°"] = ("градус", "градуса", "градусов"),
        ["°C"] = ("градус Цельсия", "градуса Цельсия", "градусов Цельсия"),
        ["°С"] = ("градус Цельсия", "градуса Цельсия", "градусов Цельсия"),
    };

    public static string Prepare(string text)
    {
        // Remove recognized game markup while preserving ordinary words in brackets.
        text = FormattedMessage.RemoveMarkupPermissive(text);
        text = text.Normalize(NormalizationForm.FormC).ReplaceLineEndings("\n");
        text = UnsupportedMarks.Replace(text, "");
        text = HorizontalSpace.Replace(text, " ");
        text = Unsupported.Replace(text, " ");
        // NTTS reads isolated signs by name, including repeated signs in stuttered speech.
        text = IsolatedSigns.Replace(text, "");
        text = SentenceNewline.Replace(text, ". ");
        text = Whitespace.Replace(text, " ").Trim();
        if (!text.Any(char.IsLetterOrDigit))
            return string.Empty;

        text = MissingSpace.Replace(text, "$1 ");
        text = InlineStress.Replace(text, "");
        var hasCyrillic = Cyrillic.IsMatch(text);
        if (hasCyrillic)
        {
            var expanded = TTSSystem.ApplyPronunciationDictionary(NttsNumbers.Replace(text, ReplaceNttsNumber));
            // Avoid exceeding the provider limit when spelling out long lists of numbers.
            if (expanded.Length < 500)
                text = expanded;
        }

        if (text.Contains('+'))
            text = Whitespace.Replace(text.Replace("+", hasCyrillic ? " плюс " : " plus "), " ").Trim();

        text = SentenceCommas.Replace(text, ".");
        return char.IsLetter(text[^1]) || text[^1] == '\u0301' ? text + "." : text;
    }

    private static string ReplaceNttsNumber(Match match)
    {
        var digits = match.Groups["whole"].Value;
        if (digits.Length > 1 && digits[0] == '0')
            return match.Value;

        var whole = int.Parse(digits, CultureInfo.InvariantCulture);
        var fractionDigits = match.Groups["fraction"].Value;
        var sign = match.Groups["sign"].Value switch
        {
            "+" => "плюс ",
            "-" or "−" => "минус ",
            _ => "",
        };
        var count = NttsPlural(whole);
        var words = NumberConverter.NumberToText(whole, fractionDigits.Length == 0).TrimEnd();
        if (fractionDigits.Length > 0)
        {
            var fraction = int.Parse(fractionDigits, CultureInfo.InvariantCulture);
            var denominator = fractionDigits.Length switch
            {
                1 => NttsPlural(fraction) == 1 ? "десятая" : "десятых",
                2 => NttsPlural(fraction) == 1 ? "сотая" : "сотых",
                _ => NttsPlural(fraction) == 1 ? "тысячная" : "тысячных",
            };
            words = $"{words} {(count == 1 ? "целая" : "целых")} {NumberConverter.NumberToText(fraction, false).TrimEnd()} {denominator}";
            count = 2;
        }

        if (NttsUnits.TryGetValue(match.Groups["unit"].Value, out var unit))
            words += " " + (count == 1 ? unit.One : count is 2 or 3 or 4 ? unit.Few : unit.Many);
        return sign + words;
    }

    private static int NttsPlural(int value) => value % 100 is >= 11 and <= 14 ? 0 : value % 10;
}
