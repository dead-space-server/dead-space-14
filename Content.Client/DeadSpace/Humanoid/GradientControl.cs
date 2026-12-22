// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Humanoid;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Humanoid;

public sealed class GradientControl : BoxContainer
{
    private const float DefaultDensity = 0.5f;

    private readonly CheckBox _toggle;
    private readonly BoxContainer _panel;
    private readonly OptionButton _styleOption;
    private readonly ColorSelectorSliders _picker;
    private readonly Slider _densitySlider;
    private readonly Label _densityLabel;
    private readonly Button _reset;

    private bool _enabled;
    private Color _color = Color.Black;
    private GradientStyle _style = GradientStyle.Classic;
    private float _density = DefaultDensity;
    private bool _silent;

    public Color HintColor = Color.White;

    public event Action<bool, Color, GradientStyle, float>? OnGradientChanged;

    public GradientControl()
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        SeparationOverride = 4;

        _toggle = new CheckBox
        {
            Text = Loc.GetString("gradient-enabled"),
            HorizontalExpand = true,
        };

        _panel = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            SeparationOverride = 4,
            Visible = false,
        };

        _styleOption = new OptionButton { HorizontalExpand = true };
        foreach (var style in Enum.GetValues<GradientStyle>())
            _styleOption.AddItem(Loc.GetString(StyleKey(style)), (int) style);

        _picker = new ColorSelectorSliders
        {
            HorizontalExpand = true,
            SelectorType = ColorSelectorSliders.ColorSelectorType.Hsv,
        };

        _densityLabel = new Label { HorizontalExpand = true };
        _reset = new Button { Text = Loc.GetString("gradient-reset") };

        _densitySlider = new Slider
        {
            MinValue = 0,
            MaxValue = 1,
            HorizontalExpand = true,
        };

        AddChild(_toggle);
        AddChild(_panel);

        _panel.AddChild(_styleOption);
        _panel.AddChild(_picker);
        _panel.AddChild(_densityLabel);
        _panel.AddChild(_densitySlider);
        _panel.AddChild(_reset);

        _toggle.OnToggled += _ =>
        {
            _enabled = _toggle.Pressed;

            if (_toggle.Pressed && _color == Color.Black)
                _color = HintColor;

            Publish();
        };

        _styleOption.OnItemSelected += args =>
        {
            _styleOption.SelectId(args.Id);
            _style = (GradientStyle) args.Id;
            Publish();
        };

        _picker.OnColorChanged += color =>
        {
            if (_silent)
                return;

            _color = color;
            Publish();
        };

        _densitySlider.OnValueChanged += range =>
        {
            if (_silent)
                return;

            _density = range.Value;
            Publish();
        };

        _reset.OnPressed += _ =>
        {
            _density = DefaultDensity;
            Publish();
        };

        Refresh();
    }

    public void SetData(bool enabled, Color color, GradientStyle style, float density)
    {
        _silent = true;
        _enabled = enabled;
        _color = color;
        _style = Enum.IsDefined(style) ? style : GradientStyle.Classic;
        _density = Math.Clamp(float.IsFinite(density) ? density : DefaultDensity, 0f, 1f);
        Refresh();
        _silent = false;
    }

    private void Publish()
    {
        Refresh();
        OnGradientChanged?.Invoke(_enabled, _color, _style, _density);
    }

    private void Refresh()
    {
        _toggle.Pressed = _enabled;
        _panel.Visible = _enabled;
        _styleOption.SelectId((int) _style);

        if (_picker.Color != _color)
            _picker.Color = _color;

        _densitySlider.SetValueWithoutEvent(_density);
        _densityLabel.Text = Loc.GetString(DensityKey(_style),
            ("value", (int) MathF.Round(_density * 100f)));
    }

    private static string StyleKey(GradientStyle style)
    {
        return $"gradient-style-{style.ToString().ToLowerInvariant()}";
    }

    private static string DensityKey(GradientStyle style)
    {
        return $"gradient-density-{style.ToString().ToLowerInvariant()}";
    }
}
