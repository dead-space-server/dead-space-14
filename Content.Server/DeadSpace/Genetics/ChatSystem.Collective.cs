// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Genetics;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.IdentityManagement;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    private bool CollectiveMember(EntityUid entity)
        => HasComp<GeneticCollectiveComponent>(entity) && _mobStateSystem.IsAlive(entity) &&
           !HasComp<SleepingComponent>(entity) && HasComp<ActorComponent>(entity);

    private void SendCollectiveMessage(EntityUid source, string message)
    {
        if (string.IsNullOrWhiteSpace(message) || !CollectiveMember(source) ||
            !TryComp<LanguageComponent>(source, out var speaker) || string.IsNullOrEmpty(speaker.SelectedLanguage) ||
            !speaker.KnownLanguages.Contains(speaker.SelectedLanguage) ||
            speaker.CantSpeakLanguages.Contains(speaker.SelectedLanguage))
            return;

        var map = Transform(source).MapID;
        var name = FormattedMessage.EscapeText(Identity.Name(source, EntityManager));
        var spoken = speaker.SelectedLanguage;
        var unknown = _language.TransformWord(message, spoken);
        var query = EntityQueryEnumerator<GeneticCollectiveComponent, ActorComponent>();
        while (query.MoveNext(out var uid, out _, out var actor))
        {
            if (!CollectiveMember(uid) || Transform(uid).MapID != map)
                continue;

            var body = _language.KnowsLanguage(uid, spoken) ? message : unknown;
            var wrapped = Loc.GetString("genetics-collective-format",
                ("speaker", name), ("message", FormattedMessage.EscapeText(body)));
            _chatManager.ChatMessageToOne(ChatChannel.Radio, body, wrapped, default, false,
                actor.PlayerSession.Channel, Color.FromHex("#78D2B0"), true);
        }
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Genetic collective {ToPrettyString(source)}: {message}");
    }

    private bool TryMixedSpeech(EntityUid source, string text, string wrapped, ChatTransmitRange range, string language)
    {
        if (!TryComp<GenomeComponent>(source, out var genome) || !genome.Phenotypes.Contains("GeneticsMixedSpeech") ||
            !TryComp<LanguageComponent>(source, out var speech) || _random.Next(4) != 0)
            return false;
        var secondary = speech.KnownLanguages.FirstOrDefault(id => id.Id != language && !speech.CantSpeakLanguages.Contains(id) &&
            !EntityManager.System<GeneticsSystem>().LanguageBlocked(source, id.Id));
        var split = text.IndexOf(' ', text.Length / 2);
        if (string.IsNullOrEmpty(secondary.Id) || split < 1 || split >= text.Length - 1)
            return false;
        var escaped = FormattedMessage.EscapeText(text);
        if (!wrapped.Contains(escaped))
            return false;

        void Part(string part, string channel)
        {
            var foreign = _language.TransformWord(part, channel);
            SendInVoiceRange(ChatChannel.Local, part, wrapped.Replace(escaped, FormattedMessage.EscapeText(part)), source,
                range, null, foreign, wrapped.Replace(escaped, FormattedMessage.EscapeText(foreign)), channel);
        }
        Part(text[..split], language);
        Part(text[(split + 1)..], secondary.Id);
        return true;
    }

    private bool _echoing;

    private void EchoLocalSpeech(EntityUid source, string message, string language)
    {
        if (_echoing || string.IsNullOrWhiteSpace(message) || !HasComp<ActorComponent>(source))
            return;

        var query = EntityQueryEnumerator<GenomeComponent, ActorComponent>();
        while (query.MoveNext(out var listener, out var genome, out _))
        {
            if (!genome.Phenotypes.Contains("GeneticsEcholalia") || listener == source ||
                !_mobStateSystem.IsAlive(listener) || !EntityManager.System<SharedTransformSystem>().InRange(Transform(source).Coordinates, Transform(listener).Coordinates, 2f) ||
                !EntityManager.System<GeneticsSystem>().CanEcho(listener, source, genome) ||
                !string.IsNullOrEmpty(language) && !_language.KnowsLanguage(listener, language))
                continue;

            var words = string.Join(" ", message.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3));
            if (words.Length == 0 || !char.IsLetter(words[0]))
                continue;

            _echoing = true;
            try
            {
                TrySendInGameICMessage(listener, words, InGameICChatType.Speak, hideChat: false, checkRadioPrefix: false);
            }
            finally
            {
                _echoing = false;
            }
        }
    }
}
