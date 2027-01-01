// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Necromorphs.Unitology.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Necromorphs.Unitology;

/// <summary>The words of the rite at the bottom of the performer's screen: typed letters light up, a wrong one flashes the frame.</summary>
public sealed class UnitologyRitePanel : PanelContainer
{
    private const float ErrorTime = 0.4f;
    private static readonly Color BorderColor = Color.FromHex("#6e1616");
    private static readonly Color ErrorColor = Color.FromHex("#ff3030");

    private readonly RichTextLabel _text = new() { SetWidth = 560 };
    private readonly LineEdit _input = new() { HidePlaceHolderOnFocus = true };
    private readonly ProgressBar _progress;
    private readonly StyleBoxFlat _frame;
    private int _typed;
    private float _error;

    public readonly string Phrase;

    /// <summary>The right letter and how many are typed with it.</summary>
    public event Action<char, int>? LetterTyped;

    public UnitologyRitePanel(string phrase, int typed)
    {
        Phrase = phrase;
        _typed = typed;

        HorizontalAlignment = HAlignment.Center;
        VerticalAlignment = VAlignment.Bottom;
        Margin = new Thickness(0, 0, 0, 170);
        MouseFilter = MouseFilterMode.Stop;
        PanelOverride = _frame = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex("#120a0ceb"),
            BorderColor = BorderColor,
            BorderThickness = new Thickness(2),
        };

        _progress = new ProgressBar
        {
            MaxValue = phrase.Length,
            MinHeight = 6,
            BackgroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = Color.FromHex("#3c282a") },
            ForegroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = Color.FromHex("#e03030") },
        };
        _input.PlaceHolder = Loc.GetString("unitology-rite-panel-refocus");
        _input.OnTextChanged += OnInput;

        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            Margin = new Thickness(14, 10),
            Children =
            {
                new Label
                {
                    Text = Loc.GetString("unitology-rite-panel-title"),
                    FontColorOverride = Color.FromHex("#be7878"),
                },
                _text,
                _progress,
                _input,
            },
        });
        Redraw();
    }

    public void Focus()
    {
        _input.GrabKeyboardFocus();
    }

    private void OnInput(LineEdit.LineEditEventArgs args)
    {
        var text = args.Text;
        if (text.Length == 0)
            return;

        _input.Clear();

        // One letter at a time: the rite cannot be pasted.
        if (text.Length != 1 || _typed >= Phrase.Length)
            return;

        if (!UnitologyRite.Matches(Phrase[_typed], text[0]))
        {
            _error = ErrorTime;
            return;
        }

        _typed++;
        Redraw();
        LetterTyped?.Invoke(text[0], _typed);
    }

    private void Redraw()
    {
        var next = Math.Min(_typed + 1, Phrase.Length);
        var markup = $"[font=\"{UnitologyRite.Font}\" size=18]" +
                     $"[color=#e03030]{FormattedMessage.EscapeText(Phrase[.._typed])}[/color]" +
                     $"[color=#ffffff]{FormattedMessage.EscapeText(Phrase[_typed..next])}[/color]" +
                     $"[color=#80747a]{FormattedMessage.EscapeText(Phrase[next..])}[/color][/font]";
        _text.SetMessage(FormattedMessage.FromMarkupOrThrow(markup), UnitologyRiteSpeechBubble.Tags);
        _progress.Value = _typed;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_error <= 0f)
            return;

        _error = Math.Max(_error - args.DeltaSeconds, 0f);
        _frame.BorderColor = Color.InterpolateBetween(BorderColor, ErrorColor, _error / ErrorTime);
    }
}
