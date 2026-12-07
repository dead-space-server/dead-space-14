// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

public static class GizmoTermTheme
{
    public static readonly Color[] Backgrounds =
    {
        Color.FromHex("#070a08"),
        Color.FromHex("#140e06"),
        Color.FromHex("#070c14"),
        Color.FromHex("#121212"),
        Color.FromHex("#1a1020"),
        Color.FromHex("#e7e2d4"),
    };

    public static readonly Color[] Texts =
    {
        Color.FromHex("#9cffb0"),
        Color.FromHex("#ffb000"),
        Color.FromHex("#8fd0ff"),
        Color.FromHex("#e6e6e6"),
        Color.FromHex("#ff8ad8"),
        Color.FromHex("#1c1a16"),
    };

    public static readonly Color[] Accents =
    {
        Color.FromHex("#d7b56d"),
        Color.FromHex("#ffe1a8"),
        Color.FromHex("#d5ecff"),
        Color.FromHex("#ffffff"),
        Color.FromHex("#ffb0d0"),
        Color.FromHex("#8a4030"),
    };

    public static Color Background { get; private set; } = Backgrounds[0];
    public static Color Text { get; private set; } = Texts[0];
    public static Color Accent { get; private set; } = Accents[0];
    public static event Action? Changed;

    public static Color Muted => new(Text.R * 0.45f, Text.G * 0.45f, Text.B * 0.45f);

    public static Color Wash => new(
        Background.R * 0.78f + Text.R * 0.22f,
        Background.G * 0.78f + Text.G * 0.22f,
        Background.B * 0.78f + Text.B * 0.22f);

    public static void Apply(Color background, Color text, Color accent)
    {
        Background = background;
        Text = text;
        Accent = accent;
        Changed?.Invoke();
    }

    public static readonly (string Name, Color Background, Color Text, Color Accent)[] Presets =
    {
        ("phosphor", Color.FromHex("#070a08"), Color.FromHex("#9cffb0"), Color.FromHex("#d7b56d")),
        ("amber", Color.FromHex("#140e06"), Color.FromHex("#ffb000"), Color.FromHex("#ffe1a8")),
        ("ice", Color.FromHex("#070c14"), Color.FromHex("#8fd0ff"), Color.FromHex("#d5ecff")),
        ("paper", Color.FromHex("#e7e2d4"), Color.FromHex("#1c1a16"), Color.FromHex("#8a4030")),
        ("matrix", Color.FromHex("#000000"), Color.FromHex("#00ff41"), Color.FromHex("#7dff9a")),
        ("tron", Color.FromHex("#000814"), Color.FromHex("#6ef3ff"), Color.FromHex("#9bbcff")),
        ("rain", Color.FromHex("#0c0a08"), Color.FromHex("#f3e6c8"), Color.FromHex("#ff7a18")),
        ("bsod", Color.FromHex("#0000aa"), Color.FromHex("#ffffff"), Color.FromHex("#c8d0ff")),
        ("blood", Color.FromHex("#140406"), Color.FromHex("#ff5a5a"), Color.FromHex("#ffc1c1")),
        ("violet", Color.FromHex("#120818"), Color.FromHex("#e0b0ff"), Color.FromHex("#ffd0f2")),
        ("snow", Color.FromHex("#101418"), Color.FromHex("#e8f4ff"), Color.FromHex("#9fd0ff")),
        ("ember", Color.FromHex("#1a0c06"), Color.FromHex("#ffb060"), Color.FromHex("#ffe0b0")),
    };

    public static void ApplyPreset(int index)
    {
        var preset = Presets[Math.Clamp(index, 0, Presets.Length - 1)];
        Apply(preset.Background, preset.Text, preset.Accent);
    }
}

public sealed class GizmoSwatch : PanelContainer
{
    private readonly StyleBoxFlat _box;
    public event Action? OnPressed;

    public GizmoSwatch(Color color)
    {
        MouseFilter = MouseFilterMode.Stop;
        MinSize = new System.Numerics.Vector2(36, 22);
        Margin = new Thickness(0, 2, 6, 2);
        _box = new StyleBoxFlat(color)
        {
            BorderColor = Color.White,
            BorderThickness = new Thickness(1),
        };
        PanelOverride = _box;
        OnKeyBindDown += args =>
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;
            args.Handle();
            OnPressed?.Invoke();
        };
    }

    public void SetBorder(Color color)
    {
        _box.BorderColor = color;
    }
}
