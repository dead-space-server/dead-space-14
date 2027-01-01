// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Languages;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.DeadSpace.Wizard.Runes;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    /// <param name="voiced">
    /// If false, only the chat line is sent: no TTS, and no bubble, for words the client has already shown over the speaker.
    /// </param>
    public void SendIncantation(EntityUid source, string plain, string markup, float range, bool voiced = true)
    {
        var sender = voiced ? source : EntityUid.Invalid;
        var nameEv = new TransformSpeakerNameEvent(source, Name(source));
        RaiseLocalEvent(source, nameEv);

        var wrapped = Loc.GetString("rune-incantation-wrap",
            ("entityName", FormattedMessage.EscapeText(nameEv.VoiceName)),
            ("message", markup));

        foreach (var (session, data) in GetRecipients(source, range))
        {
            if (session.AttachedEntity is not { Valid: true } listener)
                continue;

            var entRange = MessageRangeCheck(session, data, ChatTransmitRange.Normal);
            if (entRange == MessageRangeCheckResult.Disallowed || IsCriticalHearingBlocked(listener, source, ChatChannel.Local))
                continue;

            _chatManager.ChatMessageToOne(ChatChannel.Local, plain, wrapped, sender, entRange == MessageRangeCheckResult.HideChat, session.Channel);
        }

        _replay.RecordServerMessage(new ChatMessage(ChatChannel.Local, plain, wrapped, GetNetEntity(sender), null, MessageRangeHideChatForReplay(ChatTransmitRange.Normal)));
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Incantation from {ToPrettyString(source):user}: {plain}");

        if (!voiced)
            return;

        var lexicon = plain;
        var languageId = LanguageSystem.DefaultLanguageId;
        if (TryComp<LanguageComponent>(source, out var language) && !string.IsNullOrEmpty(language.SelectedLanguage))
        {
            lexicon = _language.TransformWord(plain, language.SelectedLanguage);
            languageId = language.SelectedLanguage;
        }

        if (lexicon.Length > RuneIncantation.MaxLength)
            lexicon = lexicon[..RuneIncantation.MaxLength];

        RaiseLocalEvent(source, new EntitySpokeEvent(source, plain, plain, lexicon, languageId, null, null), true);
    }
}
