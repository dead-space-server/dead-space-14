using Content.Server.DeadSpace.TTS;
using Content.Server.DeadSpace.Gizmo; //DS-14
using Content.Shared.DeadSpace.Gizmo; //DS-14
using Content.Shared.DeadSpace.TTS;
using CancellationTokenSource = System.Threading.CancellationTokenSource;
using System.Threading.Tasks;
using System.Linq;
using Content.Server.Chat.Systems;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Atmos;
using Content.Shared.DeadSpace.Audio;
using Content.Shared.Chat;
using Content.Shared.CCVar;
using Content.Shared.Corvax.CCCVars;
using Content.Shared.Corvax.TTS;
using Content.Shared.GameTicking;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Players.RateLimiting;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Content.Server.DeadSpace.Languages;
using Content.Shared.DeadSpace.Languages.Prototypes;

namespace Content.Server.Corvax.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private TTSManager _ttsManager = default!;
    [Dependency] private IRobustRandom _rng = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private SharedTransformSystem _transform = default!; // DS14

    // DS14-start
    private CancellationTokenSource _announcementTimers = new();
    private static readonly string[] SuitSlots = ["head", "outerClothing"];
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private BarotraumaSystem _barotrauma = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    // DS14-end

    private readonly List<string> _sampleText =
        new()
        {
            "Съешь же ещё этих мягких французских булок, да выпей чаю.",
            "Клоун, прекрати разбрасывать банановые кожурки офицерам под ноги!",
            "Капитан, вы уверены что хотите назначить клоуна на должность главы персонала?",
            "Эс Бэ! Тут человек в сером костюме, с тулбоксом и в маске! Помогите!!",
            "Я надеюсь что инженеры внимательно следят за сингулярностью...",
            "Вы слышали эти странные крики в техах? Мне кажется туда ходить небезопасно.",
            "Вы не видели Гамлета? Мне кажется он забега́л к вам на кухню.", // DS14
            "Здесь есть доктор? Человек умирает от отравленного пончика! Нужна помощь!",
            "Возле эвакуационного шаттла разгерметизация! Инженеры, нам срочно нужна ваша помощь!",
            "Бармен, налей мне самого крепкого вина, которое есть в твоих запасах!"
        };

    private const int MaxMessageChars = 100 * 3; // same as SingleBubbleCharLimit * 3
    private bool _isEnabled = false;

    public override void Initialize()
    {
        _cfg.OnValueChanged(CCCVars.TTSEnabled, v => _isEnabled = v, true);

        SubscribeLocalEvent<TransformSpeechEvent>(OnTransformSpeech);
        SubscribeLocalEvent<TTSComponent, EntitySpokeEvent>(OnEntitySpoke);
        SubscribeLocalEvent<TTSComponent, EntitySpokeToEntityEvent>(OnEntitySpokeToEntity);
        SubscribeLocalEvent<RadioSpokeEvent>(OnRadioSpokeEvent);
        SubscribeLocalEvent<AnnounceSpokeEvent>(OnAnnounceSpokeEvent);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        SubscribeNetworkEvent<RequestPreviewTTSEvent>(OnRequestPreviewTTS);

        RegisterRateLimits();
    }

    // DS14-start
    public override void Shutdown()
    {
        _announcementTimers.Cancel();
        _announcementTimers.Dispose();
        _ttsManager.ResetCache();
        base.Shutdown();
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _announcementTimers.Cancel();
        _announcementTimers.Dispose();
        _announcementTimers = new();
        _ttsManager.ResetCache();
    }
    // DS14-end

    private async void OnRequestPreviewTTS(RequestPreviewTTSEvent ev, EntitySessionEventArgs args)
    {
        if (!_isEnabled ||
            !_prototypeManager.TryIndex<TTSVoicePrototype>(ev.VoiceId, out var protoVoice))
            return;

        // DS14-start
        var provider = _cfg.GetCVar(TTSProviderCVars.Provider);
        if (protoVoice.Provider != provider)
            return;
        // DS14-end

        if (HandleRateLimit(args.SenderSession) != RateLimitStatus.Allowed)
            return;

        var previewText = _rng.Pick(_sampleText);
        var soundData = await GenerateTTS(previewText, protoVoice.Speaker, provider); // DS14
        if (soundData is null)
            return;

        RaiseNetworkEvent(new PlayTTSEvent(soundData), Filter.SinglePlayer(args.SenderSession));
    }

    private async void OnEntitySpoke(EntityUid uid, TTSComponent component, EntitySpokeEvent args)
    {
        // DS14-start
        var provider = _cfg.GetCVar(TTSProviderCVars.Provider);
        var voiceId = TTSVoices.GetVoice(component, provider);
        // DS14-end
        if (!_isEnabled ||
            ExceedsSynthesisTextLimit(args.Message) ||
            voiceId == null)
            return;

        var voiceEv = new TransformSpeakerVoiceEvent(uid, voiceId);
        RaiseLocalEvent(uid, voiceEv);
        voiceId = voiceEv.VoiceId;

        if (TTSVoices.Resolve(_prototypeManager, provider, voiceId) is not { } protoVoice) // DS14
            return;

        if (args.ObfuscatedMessage != null)
        {
            HandleWhisper(uid, args.Message, args.LexiconMessage, args.LanguageId, args.ObfuscatedMessage, protoVoice.Speaker, provider, args.IsRadioSpeech); // DS14
            return;
        }

        HandleSay(uid, args.Message, args.LexiconMessage, args.LanguageId, protoVoice.Speaker, provider, args.IsRadioSpeech); // DS14
    }

    private async void OnEntitySpokeToEntity(EntityUid uid, TTSComponent component, EntitySpokeToEntityEvent args)
    {
        // DS14-start
        var provider = _cfg.GetCVar(TTSProviderCVars.Provider);
        var voiceId = TTSVoices.GetVoice(component, provider);
        // DS14-end
        if (!_isEnabled ||
            ExceedsSynthesisTextLimit(args.Message) ||
            voiceId == null)
            return;

        var voiceEv = new TransformSpeakerVoiceEvent(uid, voiceId);
        RaiseLocalEvent(uid, voiceEv);
        voiceId = voiceEv.VoiceId;

        if (TTSVoices.Resolve(_prototypeManager, provider, voiceId) is not { } protoVoice) // DS14
            return;

        HandleDirectSay(args.Target, args.Message, args.LexiconMessage, args.LanguageId, protoVoice.Speaker, provider); // DS14
    }

    // DS14-start
    private void OnRadioSpokeEvent(RadioSpokeEvent args)
    {
        var provider = _cfg.GetCVar(TTSProviderCVars.Provider);
        var receivers = new HashSet<EntityUid>(args.Receivers) { args.Source }.ToArray();
        if (!_isEnabled || ExceedsSynthesisTextLimit(args.Message) ||
            !TryComp<TTSComponent>(args.Source, out var component) ||
            TTSVoices.GetVoice(component, provider) is not { } voiceId)
        {
            SendRadioCues(receivers);
            return;
        }
        var voiceEv = new TransformSpeakerVoiceEvent(args.Source, voiceId);
        RaiseLocalEvent(args.Source, voiceEv);
        if (TTSVoices.Resolve(_prototypeManager, provider, voiceEv.VoiceId) is not { } protoVoice)
        {
            SendRadioCues(receivers);
            return;
        }
        HandleRadio(args.Source, receivers, args.Message, args.LexiconMessage, args.LanguageId, protoVoice.Speaker, provider);
    }

    private void SendRadioCues(EntityUid[] receivers)
    {
        foreach (var receiver in receivers)
        {
            if (!TerminatingOrDeleted(receiver))
                RaiseNetworkEvent(new PlayTTSEvent(Array.Empty<byte>(), isRadio: true), Filter.Entities(receiver));
        }
    }

    internal bool HasSealedSuit(EntityUid uid)
    {
        foreach (var slot in SuitSlots)
        {
            if (!_inventory.TryGetSlotEntity(uid, slot, out var clothing) ||
                !_barotrauma.TryGetPressureProtectionValues(clothing.Value, out _, out _, out var multiplier, out var modifier) ||
                multiplier + modifier <= Atmospherics.HazardLowPressure)
                return false;
        }
        return true;
    }

    private bool UseSuitRadio(EntityUid source, ICommonSession session, ChatSystem.ICChatRecipientData data)
    {
        if (data.AudioSourceOverride != null || session.AttachedEntity is not { } listener ||
            !HasSealedSuit(source) || !HasSealedSuit(listener))
            return false;
        return (_atmos.GetTileMixture(source)?.Pressure ?? 0f) < 10f ||
               (_atmos.GetTileMixture(listener)?.Pressure ?? 0f) < 10f;
    }
    // DS14-end

    private async void OnAnnounceSpokeEvent(AnnounceSpokeEvent args)
    {
        var provider = _cfg.GetCVar(TTSProviderCVars.Provider); // DS14
        var voiceId = args.Voice;
        if (!_isEnabled ||
            ExceedsSynthesisTextLimit(args.Message, _cfg.GetCVar(CCVars.ChatMaxAnnouncementLength)) ||
            voiceId == null)
            return;

        if (args.Source != null)
        {
            var voiceEv = new TransformSpeakerVoiceEvent(args.Source.Value, voiceId);
            RaiseLocalEvent(args.Source.Value, voiceEv);
            voiceId = voiceEv.VoiceId;
        }

        // DS14-start
        if (TTSVoices.Resolve(_prototypeManager, provider, voiceId) is not { } protoVoice)
            return;

        var profile = HasComp<StationAiHeldComponent>(args.Source)
            ? TtsAudioProfile.StationAnnouncement
            : TtsAudioProfile.Natural;
        Timer.Spawn(6000, () => HandleAnnounce(args.Message, args.LexiconMessage, args.LanguageId, protoVoice.Speaker,
            provider, args.Filter, profile), _announcementTimers.Token);
        // DS14-end
    }

    private async void HandleSay(EntityUid uid, string message, string lexiconMessage, ProtoId<LanguagePrototype> languageId, string speaker, string provider, bool suppressEcho) // DS14
    {
        // DS14-start
        var recipientData = GetExpandedVoiceRecipients(uid, SharedChatSystem.VoiceRange);
        //DS-14 start
        var gizmo = HasComp<GizmoRuntimeComponent>(uid);
        if (gizmo && recipientData.Count == 0)
            return;
        //DS-14 end
        var recipients = recipientData.Keys;
        var suitRecipients = new HashSet<ICommonSession>();
        foreach (var (session, data) in recipientData)
        {
            if (UseSuitRadio(uid, session, data))
                suitRecipients.Add(session);
        }
        // DS14-end
        var soundData = await GenerateTTS(message, speaker, provider, gizmo: gizmo); //DS-14

        if (soundData is null) return; //DS-14

        byte[]? soundLexiconData = null;
        var understanding = new HashSet<ICommonSession>(_language.GetUnderstanding(languageId));

        if (NeedsLexiconTTS(languageId, recipients, understanding))
            soundLexiconData = await GenerateTTS(lexiconMessage, speaker, provider, gizmo: gizmo); //DS-14

        // DS14-start: carry recipient-specific remote hearing attenuation and source.
        foreach (var (session, data) in recipientData)
        {
            if (!TryNetEntity(data.AudioSourceOverride ?? uid, out var audioSource))
                continue; //DS-14

            if (!understanding.Contains(session))
            {
                if (soundLexiconData is null)
                    RaiseNetworkEvent(new PlayTTSEvent(new byte[0], audioSource, isSoundLexicon: true, languageId: languageId, distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);
                else
                    RaiseNetworkEvent(new PlayTTSEvent(soundLexiconData, audioSource, distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);
            }
            else
                RaiseNetworkEvent(new PlayTTSEvent(soundData, audioSource, isSoundLexicon: false, distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);
        }
        // DS14-end

    }

    private async void HandleDirectSay(EntityUid uid, string message, string lexiconMessage, ProtoId<LanguagePrototype> languageId, string speaker, string provider) // DS14
    {
        var soundData = await GenerateTTS(message, speaker, provider); // DS14

        byte[]? soundLexiconData = null;

        if (_language.NeedGenerateDirectTTS(uid, languageId))
            soundLexiconData = await GenerateTTS(lexiconMessage, speaker, provider); // DS14

        if (soundData is null || !TryNetEntity(uid, out var netUid))
            return; //DS-14

        if (!_language.KnowsLanguage(uid, languageId))
        {
            if (soundLexiconData is null)
                RaiseNetworkEvent(new PlayTTSEvent(new byte[0], netUid, isSoundLexicon: true, languageId: languageId), uid);
            else
                RaiseNetworkEvent(new PlayTTSEvent(soundLexiconData, netUid), uid);
        }
        else
            RaiseNetworkEvent(new PlayTTSEvent(soundData, netUid), uid);
    }

    private async void HandleRadio(EntityUid source, EntityUid[] uids, string message, string lexiconMessage, ProtoId<LanguagePrototype> languageId, string speaker, string provider) // DS14
    {
        //DS-14 start
        var gizmo = HasComp<GizmoRuntimeComponent>(source);
        if (gizmo)
        {
            if (HasComp<ActorComponent>(source))
                SendRadioCues([source]);
            uids = Array.FindAll(uids, uid => uid != source && HasComp<ActorComponent>(uid));
            if (uids.Length == 0)
                return;
        }
        //DS-14 end
        var radioFiltered = provider == TTSVoices.Ntts; // DS14
        var soundData = await GenerateTTS(message, speaker, provider, profile: TtsAudioProfile.Radio, gizmo: gizmo); //DS-14

        // DS14-start
        if (soundData is null)
        {
            SendRadioCues(uids);
            return;
        }
        // DS14-end

        byte[]? soundLexiconData = null;

        if (_language.NeedGenerateRadioTTS(languageId, uids, out var understandings, out var notUnderstandings))
            soundLexiconData = await GenerateTTS(lexiconMessage, speaker, provider, profile: TtsAudioProfile.Radio, gizmo: gizmo); //DS-14

        foreach (var uid in understandings)
        {
            if (!TryNetEntity(uid, out var netUid))
                continue; //DS-14

            RaiseNetworkEvent(new PlayTTSEvent(soundData, netUid, isRadio: true, radioCueOnly: uid == source, radioFiltered: radioFiltered), Filter.Entities(uid)); // DS14
        }

        foreach (var uid in notUnderstandings)
        {
            if (!TryNetEntity(uid, out var netUid))
                continue; //DS-14

            if (soundLexiconData is null)
                RaiseNetworkEvent(new PlayTTSEvent(new byte[0], netUid, isRadio: true, isSoundLexicon: true, languageId: languageId, radioCueOnly: uid == source), Filter.Entities(uid)); // DS14
            else
                RaiseNetworkEvent(new PlayTTSEvent(soundLexiconData, netUid, isRadio: true, radioCueOnly: uid == source, radioFiltered: radioFiltered), Filter.Entities(uid)); // DS14
        }

    }

    private async void HandleAnnounce(string message, string lexiconMessage, ProtoId<LanguagePrototype> languageId, string speaker, string provider, Filter filter, TtsAudioProfile profile) // DS14
    {
        var soundData = await GenerateTTS(message, speaker, provider, profile: profile); // DS14

        byte[]? soundLexiconData = null;
        List<ICommonSession> understanding = new List<ICommonSession>();

        if (_language.NeedGenerateFilterTTS(languageId, filter, out understanding))
            soundLexiconData = await GenerateTTS(lexiconMessage, speaker, provider, profile: profile); // DS14

        if (soundData is null) return;

        foreach (var session in filter.Recipients)
        {
            if (!understanding.Contains(session))
            {
                if (soundLexiconData is null)
                    RaiseNetworkEvent(new PlayTTSEvent(new byte[0], isSoundLexicon: true, languageId: languageId), session);
                else
                    RaiseNetworkEvent(new PlayTTSEvent(soundLexiconData), session);
            }
            else
                RaiseNetworkEvent(new PlayTTSEvent(soundData), session);
        }
    }

    private async void HandleWhisper(EntityUid uid, string message, string lexiconMessage, ProtoId<LanguagePrototype> languageId, string obfMessage, string speaker, string provider, bool suppressEcho) // DS14
    {
        // DS14-start
        var recipientData = GetExpandedVoiceRecipients(uid, SpatialAudio.WhisperRange);
        //DS-14 start
        var gizmo = HasComp<GizmoRuntimeComponent>(uid);
        if (gizmo && recipientData.Count == 0)
            return;
        //DS-14 end
        var recipients = recipientData.Keys;
        var suitRecipients = new HashSet<ICommonSession>();
        foreach (var (session, data) in recipientData)
        {
            if (UseSuitRadio(uid, session, data))
                suitRecipients.Add(session);
        }
        // DS14-end
        var fullSoundData = await GenerateTTS(message, speaker, provider, isWhisper: true, gizmo: gizmo); //DS-14

        if (fullSoundData is null) return; //DS-14

        byte[]? lexiconSoundData = null;
        var understanding = new HashSet<ICommonSession>(_language.GetUnderstanding(languageId));

        if (NeedsLexiconTTS(languageId, recipients, understanding))
            lexiconSoundData = await GenerateTTS(lexiconMessage, speaker, provider, gizmo: gizmo); //DS-14

        // DS14-start: beyond clear whisper range, never deliver the full spoken text as audio.
        byte[]? obfuscatedSoundData = null;
        foreach (var (listener, data) in recipientData) //DS-14
        {
            if (gizmo && !understanding.Contains(listener)) //DS-14
                continue; //DS-14
            if ((data.AudioRangeOverride ?? data.Range) <= SharedChatSystem.WhisperClearRange)
                continue;
            obfuscatedSoundData = await GenerateTTS(obfMessage, speaker, provider, isWhisper: true, gizmo: gizmo); //DS-14
            break;
        }
        // DS14-end

        // DS14-start: carry recipient-specific remote hearing attenuation and source.
        foreach (var (session, data) in recipientData)
        {
            if (!TryNetEntity(data.AudioSourceOverride ?? uid, out var audioSource))
                continue; //DS-14

            if ((data.AudioRangeOverride ?? data.Range) > SharedChatSystem.WhisperClearRange && understanding.Contains(session))
            {
                if (obfuscatedSoundData != null)
                    RaiseNetworkEvent(new PlayTTSEvent(obfuscatedSoundData, audioSource, isWhisper: true,
                        distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);
                continue;
            }

            if (!understanding.Contains(session))
            {
                if (lexiconSoundData is null)
                    RaiseNetworkEvent(new PlayTTSEvent(new byte[0], audioSource, isWhisper: true, isSoundLexicon: true, languageId: languageId, distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);
                else
                    RaiseNetworkEvent(new PlayTTSEvent(lexiconSoundData, audioSource, isWhisper: true, distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);
            }
            else
                RaiseNetworkEvent(new PlayTTSEvent(fullSoundData, audioSource, isWhisper: true, distanceOverride: data.AudioRangeOverride, isSuitRadio: suitRecipients.Contains(session), suppressEcho: suppressEcho), session);

        }
        // DS14-end
    }

    // DS14-start: PVS can follow a movable remote eye, so establish ordinary listeners by their attached entities first.
    private Dictionary<ICommonSession, ChatSystem.ICChatRecipientData> GetExpandedVoiceRecipients(EntityUid source, float voiceRange)
    {
        var recipients = new Dictionary<ICommonSession, ChatSystem.ICChatRecipientData>();
        var sourceXform = Transform(source);
        var sourcePosition = _transform.GetWorldPosition(sourceXform);

        foreach (var session in Filter.Pvs(source).Recipients)
        {
            if (session.AttachedEntity is not { Valid: true } listener ||
                !TryComp(listener, out TransformComponent? listenerXform) ||
                listenerXform.MapID != sourceXform.MapID)
            {
                continue;
            }

            var distance = (sourcePosition - _transform.GetWorldPosition(listenerXform)).Length();
            if (distance >= voiceRange)
                continue;

            recipients.TryAdd(session, new ChatSystem.ICChatRecipientData(distance, false));
        }

        RaiseLocalEvent(new ExpandICChatRecipientsEvent(source, voiceRange, recipients));

        return recipients;
    }
    // DS14-end

    private bool NeedsLexiconTTS(
        ProtoId<LanguagePrototype> languageId,
        IEnumerable<ICommonSession> recipients,
        HashSet<ICommonSession> understanding)
    {
        if (string.IsNullOrEmpty(languageId))
            return false;

        if (!_prototypeManager.TryIndex(languageId, out var languageProto) || !languageProto.GenerateTTSForLexicon)
            return false;

        foreach (var session in recipients)
        {
            if (!understanding.Contains(session))
                return true;
        }

        return false;
    }

    //DS-14
    private bool TryNetEntity(EntityUid uid, out NetEntity netEntity)
    {
        if (TerminatingOrDeleted(uid))
        {
            netEntity = default;
            return false;
        }

        netEntity = GetNetEntity(uid);
        return true;
    }

    // DS14-start
    internal static bool ExceedsSynthesisTextLimit(string text, int limit = MaxMessageChars)
    {
        return text.Length > limit;
    }

    //DS-14 start
    internal async Task<byte[]?> SynthesizeWhisper(string text, Content.Shared.Humanoid.Sex sex)
    {
        var provider = _cfg.GetCVar(TTSProviderCVars.Provider);
        if (!_isEnabled || ExceedsSynthesisTextLimit(text) ||
            !_prototypeManager.TryIndex<TTSVoicePrototype>(TTSVoices.DefaultVoice(provider, sex), out var voice) ||
            voice.Provider != provider)
            return null;

        var audio = await GenerateTTS(text, voice.Speaker, provider, isWhisper: true);
        return TtsAudioLimits.Bounded(audio);
    }
    //DS-14 end

    private Task<byte[]?> GenerateTTS(string text, string speaker, string provider,
        TtsAudioProfile profile = TtsAudioProfile.Natural, bool isWhisper = false, bool gizmo = false) //DS-14
    {
        //DS-14 start
        if (gizmo && text.Length > _cfg.GetCVar(GizmoCVars.TtsMaxChars))
            return Task.FromResult<byte[]?>(null);
        //DS-14 end

        if (provider == TTSVoices.Silero)
        {
            var ssml = PrepareSileroText(text, isWhisper);
            return ssml is null
                ? Task.FromResult<byte[]?>(null)
                : _ttsManager.ConvertSileroTextToSpeech(speaker, ssml, gizmo); //DS-14
        }

        if (provider != TTSVoices.Ntts)
            return Task.FromResult<byte[]?>(null);

        text = NttsTextSanitizer.Prepare(text);
        return string.IsNullOrWhiteSpace(text)
            ? Task.FromResult<byte[]?>(null)
            : _ttsManager.ConvertNttsTextToSpeech(speaker, text, profile, gizmo); //DS-14
    }
    // DS14-end
}
