// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

public enum GizmoInk
{
    Background,
    Text,
    Accent,
    Code,
    Keyword,
    Strings,
    Numbers,
    Comments,
    Lines,
    Errors,
}

public static class GizmoTermTheme
{
    public sealed class Preset(string name, string background, string text, string accent, string strings, string numbers)
    {
        public readonly string Name = name;
        public readonly Color Background = Color.FromHex(background);
        public readonly Color Text = Color.FromHex(text);
        public readonly Color Accent = Color.FromHex(accent);
        public readonly Color Strings = Color.FromHex(strings);
        public readonly Color Numbers = Color.FromHex(numbers);
    }

    public static readonly Preset[] Presets =
    {
        new("phosphor", "#070a08", "#9cffb0", "#d7b56d", "#8be5ef", "#ffae85"),
        new("amber", "#140e06", "#ffb000", "#ffe1a8", "#f7d785", "#ff9773"),
        new("ice", "#070c14", "#8fd0ff", "#d5ecff", "#93edcf", "#ffc68a"),
        new("paper", "#e7e2d4", "#26221d", "#80351f", "#185439", "#513880"),
        new("matrix", "#000000", "#00ff41", "#7dff9a", "#bfe568", "#5aefcd"),
        new("tron", "#000814", "#6ef3ff", "#9bbcff", "#7becc0", "#ffb472"),
        new("rain", "#0c0a08", "#f3e6c8", "#ff7a18", "#a9dfbf", "#ffbfa2"),
        new("bsod", "#0000aa", "#ffffff", "#c8d0ff", "#94ffe5", "#ffed9a"),
        new("blood", "#140406", "#ff5a5a", "#ffc1c1", "#fdb583", "#ff97c7"),
        new("violet", "#120818", "#e0b0ff", "#ffd0f2", "#98e8d6", "#ffc178"),
        new("snow", "#101418", "#e8f4ff", "#9fd0ff", "#a2e8b3", "#fdb2d6"),
        new("ember", "#1a0c06", "#ffb060", "#ffe0b0", "#ffac96", "#efbdff"),
        new("chalk", "#fafbfc", "#1d2633", "#57268f", "#00634c", "#943811"),
        new("sky", "#e3f1ff", "#132d47", "#064b95", "#146338", "#753287"),
        new("mint", "#e0f3e8", "#17372e", "#005645", "#773260", "#664009"),
        new("rose", "#fbe8eb", "#3a202e", "#8a1847", "#145552", "#4d398f"),
        new("lilac", "#efe8fc", "#2c2343", "#552290", "#005759", "#8a322c"),
    };

    private static Color[] Palette(params string[] values)
    {
        var colors = new Color[values.Length];
        for (var i = 0; i < values.Length; i++)
            colors[i] = Color.FromHex(values[i]);
        return colors;
    }

    private static readonly Color[] Backgrounds = Palette(
        "#070a08", "#140e06", "#070c14", "#121212", "#1a1020", "#e7e2d4",
        "#fafbfc", "#e3f1ff", "#e0f3e8", "#fbe8eb", "#efe8fc");

    private static readonly Color[] OnDark = Palette(
        "#ffffff", "#b6c4ce", "#ff9292", "#ffb060", "#ffe38a", "#9cffb0",
        "#70ead6", "#8fd0ff", "#adb6ff", "#dbabff", "#ff96cd");

    private static readonly Color[] OnLight = Palette(
        "#15171c", "#454c54", "#92162e", "#86340b", "#674900", "#105725",
        "#00534d", "#004e78", "#243f93", "#622281", "#831457");

    private const int MaxSettingsLength = 128;
    private static readonly Color[] Colors = new Color[Enum.GetValues<GizmoInk>().Length];
    private static readonly int[] Choices = new int[Colors.Length];
    public static int Active { get; private set; }
    public static Color Background => Get(GizmoInk.Background);
    public static Color Text => Get(GizmoInk.Text);
    public static Color Accent => Get(GizmoInk.Accent);
    public static Color Muted => Get(GizmoInk.Lines);
    public static Color Wash { get; private set; }
    public static Color Selection { get; private set; }
    public static event Action? Changed;

    static GizmoTermTheme()
    {
        ApplyPreset(0);
    }

    public static Color Get(GizmoInk ink) => Colors[(int) ink];
    public static int Choice(GizmoInk ink) => Choices[(int) ink];
    public static int SwatchCount => Backgrounds.Length;

    private static float Luminance(Color color)
    {
        var linear = Color.FromSrgb(color);
        return linear.R * 0.2126f + linear.G * 0.7152f + linear.B * 0.0722f;
    }

    public static bool Light(Color background) => Luminance(background) > 0.179f;

    private static Color Readable(Color color)
    {
        var target = Light(Background) ? Color.Black : Color.White;
        var surface = Luminance(Selection) + 0.05f;
        for (var i = 0; i < 20; i++)
        {
            var candidate = Color.InterpolateBetween(color, target, i / 20f);
            var ink = Luminance(candidate) + 0.05f;
            if (Math.Max(surface, ink) >= 4.65f * Math.Min(surface, ink))
                return candidate;
        }
        return target;
    }

    public static Color Swatch(GizmoInk ink, int choice)
    {
        var preset = Presets[Active];
        if (ink == GizmoInk.Background)
            return choice < 0 ? preset.Background : Backgrounds[choice];

        var light = Light(Background);
        if (choice >= 0)
            return Readable((light ? OnLight : OnDark)[choice]);

        if (Light(preset.Background) != light)
            preset = Presets[light ? 3 : 0];

        return Readable(ink switch
        {
            GizmoInk.Accent or GizmoInk.Keyword => preset.Accent,
            GizmoInk.Strings => preset.Strings,
            GizmoInk.Numbers => preset.Numbers,
            GizmoInk.Comments or GizmoInk.Lines => Color.InterpolateBetween(preset.Text, Background, 0.36f),
            GizmoInk.Errors => Color.FromHex(light ? "#970d22" : "#ff8a8a"),
            _ => preset.Text,
        });
    }

    private static void Refresh()
    {
        Colors[0] = Swatch(GizmoInk.Background, Choices[0]);
        var shade = Light(Background) ? Color.Black : Color.White;
        Wash = Color.InterpolateBetween(Background, shade, 0.065f);
        Selection = Color.InterpolateBetween(Background, shade, Light(Background) ? 0.12f : 0.16f);
        for (var i = 1; i < Colors.Length; i++)
            Colors[i] = Swatch((GizmoInk) i, Choices[i]);
        Changed?.Invoke();
    }

    public static void Choose(GizmoInk ink, int choice)
    {
        Choices[(int) ink] = Math.Clamp(choice, -1, SwatchCount - 1);
        Refresh();
    }

    public static void ApplyPreset(int index)
    {
        Active = Math.Clamp(index, 0, Presets.Length - 1);
        Array.Fill(Choices, -1);
        Refresh();
    }

    public static string Save() => Presets[Active].Name + "," + string.Join(",", Choices);

    public static void Restore(string settings)
    {
        if (settings.Length > MaxSettingsLength)
        {
            ApplyPreset(0);
            return;
        }

        var values = settings.Split(',');
        Active = Math.Max(0, Array.FindIndex(Presets, p => p.Name == values[0]));
        for (var i = 0; i < Choices.Length; i++)
            Choices[i] = i + 1 < values.Length && int.TryParse(values[i + 1], out var choice) &&
                         choice >= 0 && choice < SwatchCount ? choice : -1;
        Refresh();
    }
}
