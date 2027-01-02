using Content.Server.Administration.Managers;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.GameTicking;
using Content.Server.Power.Components;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Ghost;
using Content.Shared.Mobs.Components;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Replays;
using Robust.Shared.Utility;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Access.Components;
using Content.Shared.Corvax.TTS;
//DS-14 start
using System.Linq;
using System.Text;
//DS-14 end
using System.Text.RegularExpressions;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Server.DeadSpace.Languages;
using Content.Server.DeadSpace.Lavaland;
using Content.Shared.DeadSpace.Languages.Prototypes;

namespace Content.Server.Radio.EntitySystems;

/// <summary>
///     This system handles intrinsic radios and the general process of converting radio messages into chat messages.
/// </summary>
public sealed partial class RadioSystem : EntitySystem
{
    [Dependency] private INetManager _netMan = default!;
    [Dependency] private IReplayRecordingManager _replay = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private LanguageSystem _language = default!; // DS14-Languages
    [Dependency] private IAdminManager _admin = default!; // DS14
    [Dependency] private GameTicker _gameTicker = default!; // DS14
    [Dependency] private LavalandTelecomRelaySystem _relay = default!; // DS14

    // set used to prevent radio feedback loops.
    private readonly HashSet<string> _messages = new();

    private EntityQuery<TelecomExemptComponent> _exemptQuery;

    // DS14-start
    // Fix this
    private static readonly Dictionary<string, string[]> Departments = new() //DS-14
    {
        { "fcdf03", ["командование", "кэп", "капитан", "глава персонала"] },
        { "d98b71", ["юридический отдел", "магистрат", "юрист", "агент внутренних дел"] },
        { "1563bd", ["служба безопасности", "бриг", "варден", "смотритель", "инструктор", "детектив", "пилот сб", "бригмед", "кадет"] },
        { "57b8f0", ["медицинский отдел", "главный врач", "ведущий врач", "химик", "врач", "парамед", "коронер", "психолог", "интерн"] },
        { "c68cfa", ["научный отдел", "рнд", "нио", "научный руководитель", "ведущий учёный", "учёный", "робоёб", "лаборант", "анома"] },
        { "f2ac26", ["инженерный отдел", "инженерный", "старший инженер", "ведущий инженер", "атмосферный техник", "атмос", "инженер", "инженер стажёр"] },
        { "a46106", ["отдел снабжения", "карго", "каргонцы", "ведущий утилизатор", "ведущий утиль", "утиль", "утилизатор", "грузчик"] },
        { "6ca729", ["сервисный отдел", "сервис", "менеджер", "шеф", "повар", "ботаник", "бармен", "боксер", "уборщик", "библиотекарь", "священик", "святой отец", "зоотехник", "репортёр", "музыкант"] },
        { "2ed2fd", ["искусственный интеллект", "юнит", "борг"] },
        { "fb77f3", ["клуня", "клоун"] },
        { "d0d0d0", ["мим"] }
    };
    //DS-14 start
    private static readonly (string Color, Regex Pattern)[] Highlights = Departments
        .Select(pair => (pair.Key, BuildHighlightPattern(pair.Value)))
        .ToArray();
    //DS-14 end
    // DS14-end

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<IntrinsicRadioReceiverComponent, RadioReceiveEvent>(OnIntrinsicReceive);
        SubscribeLocalEvent<IntrinsicRadioTransmitterComponent, EntitySpokeEvent>(OnIntrinsicSpeak);

        _exemptQuery = GetEntityQuery<TelecomExemptComponent>();
    }

    private void OnIntrinsicSpeak(EntityUid uid, IntrinsicRadioTransmitterComponent component, EntitySpokeEvent args)
    {
        if (args.Channel != null && component.Channels.Contains(args.Channel.ID))
        {
            SendRadioMessage(uid, args.Message, args.Channel, uid);
            args.Channel = null; // prevent duplicate messages from other listeners.
        }
    }

    private void OnIntrinsicReceive(EntityUid uid, IntrinsicRadioReceiverComponent component, ref RadioReceiveEvent args)
    {
        // DS14-Languages-start
        var msg = args.ChatMsg;

        if (args.LanguageId != null && !_language.KnowsLanguage(uid, args.LanguageId.Value))
            msg = args.LexiconChatMsg;

        // DS14-Languages-end

        // DS14-start
        if (TryComp(uid, out ActorComponent? actor))
        {
            if (!_gameTicker.UserHasJoinedGame(actor.PlayerSession))
                return;

            if (ShouldSendCommandLinkSender(uid, actor.PlayerSession, args.MessageSource))
                msg = WithCommandLinkSender(msg, args.MessageSource);

            _netMan.ServerSendMessage(msg, actor.PlayerSession.Channel);

            // DS14-TTS-Start
            if (uid != args.MessageSource &&
                !args.Receivers.Contains(uid)) // DS14: route radio cues even when the sender has no TTS voice.
            {
                args.Receivers.Add(uid);
            }
            // DS14-TTS-End
        }
        // DS14-end
    }

    // DS14-start
    private bool ShouldSendCommandLinkSender(EntityUid receiver, ICommonSession session, EntityUid source)
    {
        if (!HasComp<MobStateComponent>(source))
            return false;

        if (HasComp<StationAiHeldComponent>(receiver))
            return true;

        return _admin.IsAdmin(session) &&
               TryComp<GhostComponent>(receiver, out var ghost) &&
               ghost.CanGhostInteract;
    }

    private MsgChatMessage WithCommandLinkSender(MsgChatMessage message, EntityUid source)
    {
        var chat = message.Message;
        return new MsgChatMessage
        {
            Message = new ChatMessage(
                chat.Channel,
                chat.Message,
                chat.WrappedMessage,
                GetNetEntity(source),
                chat.SenderKey,
                chat.HideChat,
                chat.MessageColorOverride,
                chat.AudioPath,
                chat.AudioVolume),
        };
    }
    // DS14-end

    /// <summary>
    /// Send radio message to all active radio listeners
    /// </summary>
    public void SendRadioMessage(EntityUid messageSource, string message, ProtoId<RadioChannelPrototype> channel, EntityUid radioSource, bool escapeMarkup = true)
    {
        SendRadioMessage(messageSource, message, _prototype.Index(channel), radioSource, escapeMarkup: escapeMarkup);
    }

    /// <summary>
    /// Send radio message to all active radio listeners
    /// </summary>
    /// <param name="messageSource">Entity that spoke the message</param>
    /// <param name="radioSource">Entity that picked up the message and will send it, e.g. headset</param>
    public void SendRadioMessage(EntityUid messageSource, string message, RadioChannelPrototype channel, EntityUid radioSource, bool escapeMarkup = true)
    {
        // TODO if radios ever garble / modify messages, feedback-prevention needs to be handled better than this.
        if (!_messages.Add(message))
            return;

        //DS-14 start
        try
        {
            DeliverRadioMessage(messageSource, message, channel, radioSource, escapeMarkup);
        }
        finally
        {
            _messages.Remove(message);
        }
    }

    private void DeliverRadioMessage(EntityUid messageSource, string message, RadioChannelPrototype channel,
        EntityUid radioSource, bool escapeMarkup)
    {
        //DS-14 end
        var evt = new TransformSpeakerNameEvent(messageSource, MetaData(messageSource).EntityName);
        RaiseLocalEvent(messageSource, evt);

        var name = evt.VoiceName;
        name = FormattedMessage.EscapeText(name);

        SpeechVerbPrototype speech;
        if (evt.SpeechVerb != null && _prototype.Resolve(evt.SpeechVerb, out var evntProto))
            speech = evntProto;
        else
            speech = _chat.GetSpeechVerb(messageSource, message);

        // DS14-start

        var headsetColor = channel.Color;
        Color? headsetColorEnd = null;

        if (TryComp(radioSource, out HeadsetComponent? headset))
        {
            headsetColor = headset.Color;
            headsetColorEnd = headset.ColorEnd;
        }

        var job = String.Empty;
        if (_inventory.HasSlot(messageSource, "id"))
        {
            job = Loc.GetString("chat-radio-source-unknown");

            if (_inventory.TryGetSlotEntity(messageSource, "id", out var idSlotEntity))
            {
                if (TryComp(idSlotEntity, out PdaComponent? pda))
                    idSlotEntity = pda.ContainedId;

                job = TryComp(idSlotEntity, out IdCardComponent? idCard) && !string.IsNullOrEmpty(idCard.LocalizedJobTitle)
                    ? _chat.SanitizeMessageCapital(idCard.LocalizedJobTitle)
                    : Loc.GetString("chat-radio-source-unknown");
            }

            job = $"\\[{job}\\] ";
        }

        var headsetName = headsetColorEnd is { } colorEnd && colorEnd != headsetColor
            ? ChatMarkup.Gradient($"{job}{name}", headsetColor, colorEnd)
            : $"{job}{name}";

        if (_relay.IsOnLavaland(messageSource))
            headsetName = $"[color=white]\\[T\\][/color] {headsetName}";

        ProtoId<LanguagePrototype>? languageId = null;

        if (TryComp<LanguageComponent>(messageSource, out var language))
            languageId = language.SelectedLanguage;

        string langName = _language.GetLangName(languageId);
        var showLanguage = _language.ShowInChat(language?.SelectedLanguage); //DS-14

        // DS14: the words may reach different listeners differently garbled.
        (RadioReceiveEvent Event, string Lexicon, ChatMessage Chat) BuildMessage(string text)
        {
            var content = Highlight(escapeMarkup ? FormattedMessage.EscapeText(text) : text);

            var wrappedMessage = Loc.GetString(speech.Bold
                    ? showLanguage ? "chat-radio-message-wrap-bold-lang" : "chat-radio-message-wrap-bold" //DS-14
                    : showLanguage ? "chat-radio-message-wrap-lang" : "chat-radio-message-wrap", //DS-14
                ("channel-color", channel.Color),
                ("fontType", speech.FontId),
                ("fontSize", speech.FontSize),
                ("verb", Loc.GetString(_random.Pick(speech.SpeechVerbStrings))),
                ("language", Loc.GetString(langName)),
                ("channel", $"\\[{channel.LocalizedName}\\]"),
                ("name", name),
                ("message", content),
                ("headset-color", headsetColor),
                ("headset-name", headsetName),
                ("job", job));

            // most radios are relayed to chat, so lets parse the chat message beforehand
            var chat = new ChatMessage(
                ChatChannel.Radio,
                text,
                wrappedMessage,
                NetEntity.Invalid,
                null);
            var chatMsg = new MsgChatMessage { Message = chat };

            // DS14-Languages-start
            var lexiconMessage = text;
            var chatMsgLexicon = chatMsg;

            if (language != null)
            {
                lexiconMessage = _language.TransformWord(text, language.SelectedLanguage);

                var lexiconContent = escapeMarkup
                ? FormattedMessage.EscapeText(lexiconMessage)
                : lexiconMessage;

                lexiconContent = Highlight(lexiconContent);

                var wrappedLexiconMessage = Loc.GetString(speech.Bold ? "chat-radio-message-wrap-bold" : "chat-radio-message-wrap",
                ("channel-color", channel.Color),
                ("fontType", speech.FontId),
                ("fontSize", speech.FontSize),
                ("verb", Loc.GetString(_random.Pick(speech.SpeechVerbStrings))),
                ("channel", $"\\[{channel.LocalizedName}\\]"),
                ("name", name),
                ("message", lexiconContent),
                ("headset-color", headsetColor),
                ("headset-name", headsetName),
                ("job", job));

                var chatLexicon = new ChatMessage(
                    ChatChannel.Radio,
                    lexiconMessage,
                    wrappedLexiconMessage,
                    NetEntity.Invalid,
                    null);

                chatMsgLexicon = new MsgChatMessage { Message = chatLexicon };
            }

            return (new RadioReceiveEvent(text, messageSource, channel, radioSource, chatMsg, chatMsgLexicon, [], languageId), lexiconMessage, chat);
            // DS14-Languages-end
        }
        // DS14-end

        var clean = BuildMessage(message);

        var sendAttemptEv = new RadioSendAttemptEvent(channel, radioSource);
        RaiseLocalEvent(ref sendAttemptEv);
        RaiseLocalEvent(radioSource, ref sendAttemptEv);
        var canSend = !sendAttemptEv.Cancelled;

        var sourceMapId = Transform(radioSource).MapID;
        var hasActiveServer = HasActiveServer(sourceMapId, channel.ID);
        var sourceServerExempt = _exemptQuery.HasComp(radioSource);

        // DS14-start: the lavaland outpost's relay joins its radio with the station's, with interference far from it
        var sourceXform = Transform(radioSource);
        // Intercoms need no server of their own, but go through the relay all the same.
        var link = channel.LongRange ? null : _relay.GetLink(sourceMapId, channel.ID);
        var stationLinked = link is { } found && HasActiveServer(found.Station, channel.ID);
        var sourceNoise = link is { } sourceLink ? _relay.GetNoiseLevel(sourceLink, sourceXform) : 0;
        var garbled = new Dictionary<int, (RadioReceiveEvent Event, string Lexicon, ChatMessage Chat)>();
        // DS14-end

        var radioQuery = EntityQueryEnumerator<ActiveRadioComponent, TransformComponent>();
        while (canSend && radioQuery.MoveNext(out var receiver, out var radio, out var transform))
        {
            if (!radio.ReceiveAllChannels)
            {
                if (!radio.Channels.Contains(channel.ID) || (TryComp<IntercomComponent>(receiver, out var intercom) &&
                                                             !intercom.SupportedChannels.Contains(channel.ID)))
                    continue;
            }

            // DS14-start
            var relayed = stationLinked && link is { } mapLink && transform.MapID != sourceMapId &&
                          (transform.MapID == mapLink.Station || transform.MapUid == mapLink.Lavaland);
            if (!channel.LongRange && transform.MapID != sourceMapId && !radio.GlobalReceive && !relayed)
                continue;
            // DS14-end

            // don't need telecom server for long range channels or handheld radios and intercoms
            var needServer = !channel.LongRange && !sourceServerExempt;
            if (needServer && !hasActiveServer)
                continue;

            // check if message can be sent to specific receiver
            var attemptEv = new RadioReceiveAttemptEvent(channel, radioSource, receiver);
            RaiseLocalEvent(ref attemptEv);
            RaiseLocalEvent(receiver, ref attemptEv);
            if (attemptEv.Cancelled)
                continue;

            // send the message
            // DS14-start
            var ev = clean.Event;
            if (link is { } noisy && escapeMarkup && !radio.GlobalReceive)
            {
                var noise = Math.Max(sourceNoise, _relay.GetNoiseLevel(noisy, transform));
                if (noise > 0)
                {
                    if (!garbled.TryGetValue(noise, out var built))
                    {
                        built = BuildMessage(_chat.ObfuscateMessageReadability(message, LavalandTelecomRelaySystem.GetClarity(noisy, noise)));
                        garbled.Add(noise, built);
                    }

                    ev = built.Event;
                }
            }
            // DS14-end
            RaiseLocalEvent(receiver, ref ev);
        }

        var selectedLanguage = language != null ? language.SelectedLanguage : string.Empty; // DS14-Languages

        // DS14-start
        RaiseLocalEvent(new RadioSpokeEvent(messageSource, message, clean.Lexicon, selectedLanguage, clean.Event.Receivers.ToArray()));
        foreach (var (heard, lexicon, _) in garbled.Values)
        {
            RaiseLocalEvent(new RadioSpokeEvent(messageSource, heard.Message, lexicon, selectedLanguage, heard.Receivers.ToArray()));
        }
        // DS14-end

        if (name != Name(messageSource))
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} as {name} on {channel.LocalizedName}: {message}");
        else
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} on {channel.LocalizedName}: {message}");

        _replay.RecordServerMessage(clean.Chat);
    }

    /// <inheritdoc cref="TelecomServerComponent"/>
    private bool HasActiveServer(MapId mapId, string channelId)
    {
        var servers = EntityQuery<TelecomServerComponent, EncryptionKeyHolderComponent, ApcPowerReceiverComponent, TransformComponent>();
        foreach (var (_, keys, power, transform) in servers)
        {
            if (transform.MapID == mapId &&
                power.Powered &&
                keys.Channels.Contains(channelId))
            {
                return true;
            }
        }
        return false;
    }

    // DS14-start
    //DS-14 start
    private static string Highlight(string msg)
    {
        List<(int Start, int Length, string Color)>? spans = null;
        foreach (var (color, pattern) in Highlights)
        {
            foreach (var match in pattern.EnumerateMatches(msg))
            {
                spans ??= [];
                spans.Add((match.Index, match.Length, color));
            }
        }

        if (spans == null)
            return msg;

        spans.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : b.Length.CompareTo(a.Length));
        var result = new StringBuilder(msg.Length);
        var offset = 0;
        foreach (var (start, length, color) in spans)
        {
            if (start < offset)
                continue;

            result.Append(msg, offset, start - offset)
                .Append("[color=#").Append(color).Append(']')
                .Append(msg, start, length).Append("[/color]");
            offset = start + length;
        }

        return result.Append(msg, offset, msg.Length - offset).ToString();
    }

    private static Regex BuildHighlightPattern(string[] words)
    {
        static string Letter(char c) => c switch
        {
            'л' => "[лв]",
            'р' => "[рв]",
            'ы' => "[иы]",
            _ => Regex.Escape(c.ToString()),
        };

        var alternatives = words.OrderByDescending(word => word.Length)
            .Select(word => string.Join("+", word.Select(Letter)));
        return new Regex(@"\w*(?:" + string.Join("|", alternatives) + @")\w*",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    }
    //DS-14 end
    // DS14-end
}
