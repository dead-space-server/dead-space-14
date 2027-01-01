// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Chat.UI;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.DeadSpace.Necromorphs.Unitology.Components;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Necromorphs.Unitology;

/// <summary>An ordinary speech bubble whose text is still being typed.</summary>
public sealed class UnitologyRiteSpeechBubble : SpeechBubble
{
    /// <summary>Unlike ordinary speech, the rite may set its font.</summary>
    public static readonly Type[] Tags = [typeof(FontTag), typeof(ColorTag)];

    // Filled by BuildBubble, which the base constructor calls.
    private RichTextLabel _content = default!;

    public UnitologyRiteSpeechBubble(string speaker, string text, EntityUid senderEntity)
        : base(new ChatMessage(ChatChannel.Local, text, speaker, default, null), senderEntity, "sayBox")
    {
    }

    public void SetText(string text)
    {
        _content.SetMessage(FormattedMessage.FromMarkupOrThrow(UnitologyRite.Markup(text)), Tags);
        Remeasure();
    }

    protected override Control BuildBubble(ChatMessage message, string speechStyleClass, Color? fontColor = null)
    {
        var background = Color.White.WithAlpha(ConfigManager.GetCVar(CCVars.SpeechBubbleBackgroundOpacity));
        var header = new RichTextLabel { Margin = new Thickness(1) };
        header.SetMessage(FormatSpeech($"[bold]{FormattedMessage.EscapeText(message.WrappedMessage)}[/bold]"));

        _content = new RichTextLabel
        {
            MaxWidth = SpeechMaxWidth,
            Margin = new Thickness(4),
        };
        _content.SetMessage(FormattedMessage.FromMarkupOrThrow(UnitologyRite.Markup(message.Message)), Tags);

        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children =
            {
                new PanelContainer
                {
                    StyleClasses = { "speechBox", speechStyleClass },
                    Children = { header },
                    HorizontalAlignment = HAlignment.Center,
                    ModulateSelfOverride = background,
                },
                new PanelContainer
                {
                    StyleClasses = { "speechBox", speechStyleClass },
                    Children = { _content },
                    HorizontalAlignment = HAlignment.Center,
                    ModulateSelfOverride = background,
                },
            },
        };
    }
}
