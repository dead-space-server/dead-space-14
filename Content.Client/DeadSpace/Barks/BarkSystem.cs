// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chat;
using Content.Shared.DeadSpace.Barks;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Barks;

/// <summary>
/// Babbles what others say: lays a phrase out as syllables with a little uneven rhythm and wobble of pitch, a rise at the
/// end of a question and a push on a shout, then plays them one by one from the speaker.
/// </summary>
public sealed partial class BarkSystem : EntitySystem
{
    /// <summary>How far each syllable may stray from the voice's pitch.</summary>
    private const float PitchWobble = 0.06f;

    /// <summary>How unevenly the syllables fall, as a share of the gap.</summary>
    private const float RhythmWobble = 0.15f;

    /// <summary>How far the last syllable of a question rises, for voices without a question take.</summary>
    private const float QuestionRise = 1.2f;

    private const float ShoutBoost = 3f;
    private const float WhisperDrop = -7f;
    private const float WhisperReach = 4f;

    /// <summary>Loudness of the editor's preview when babble is turned off in the settings.</summary>
    private const float PreviewGain = 0.6f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private readonly List<Syllable> _pending = new();
    private float _gain;
    private bool _hear;

    /// <param name="Source">Who says it; null for the editor's preview, which plays everywhere.</param>
    private readonly record struct Syllable(EntityUid? Source, TimeSpan At, SoundSpecifier Sound, AudioParams Params);

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, BarkCVars.Volume, value => _gain = value, true);
        Subs.CVar(_cfg, BarkCVars.Hear, OnHearChanged, true);
        SubscribeNetworkEvent<BarkSpokeEvent>(OnBark);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _pending.Clear();
    }

    /// <summary>
    /// Plays a sample phrase in the voice, for the character editor.
    /// </summary>
    public void Preview(ProtoId<BarkVoicePrototype> voice, float pitch, float speed)
    {
        var (syllables, tone) = BarkSettings.Shape(Loc.GetString("bark-preview-phrase"));
        Lay(null, voice, pitch, speed, syllables, tone, false, _gain > 0f ? _gain : PreviewGain);
    }

    private void OnHearChanged(bool hear)
    {
        _hear = hear;
        if (!hear)
            _pending.RemoveAll(syllable => syllable.Source != null);
    }

    private void OnBark(BarkSpokeEvent ev)
    {
        // The server stops sending once it learns the setting; this covers the moment in between.
        if (!_hear || _gain <= 0f)
            return;

        var speaker = GetEntity(ev.Speaker);
        if (!Exists(speaker))
            return;

        Lay(speaker, ev.Voice, ev.Pitch, ev.Speed, ev.Syllables, ev.Tone, ev.Whisper, _gain);
    }

    private void Lay(EntityUid? source, ProtoId<BarkVoicePrototype> voiceId, float pitch, float speed, int syllables,
        BarkTone tone, bool whisper, float gain)
    {
        if (!_prototypes.TryIndex(voiceId, out var voice))
            return;

        // Whoever starts a new phrase stops the old one.
        _pending.RemoveAll(syllable => syllable.Source == source);

        var gap = voice.Gap / BarkSettings.ClampSpeed(speed);
        var basePitch = voice.Pitch * BarkSettings.ClampPitch(pitch);
        var volume = voice.Volume + SharedAudioSystem.GainToVolume(gain)
                     + (tone == BarkTone.Exclaim ? ShoutBoost : 0f)
                     + (whisper ? WhisperDrop : 0f);
        var reach = whisper ? WhisperReach : SharedChatSystem.VoiceRange;
        var count = Math.Clamp(syllables, 1, BarkSettings.MaxSyllables);

        var at = _timing.RealTime;
        for (var i = 0; i < count; i++)
        {
            var sound = voice.Sound;
            var syllablePitch = basePitch * (1f + _random.NextFloat(-PitchWobble, PitchWobble));

            if (i == count - 1)
            {
                switch (tone)
                {
                    case BarkTone.Ask when voice.AskSound != null:
                        sound = voice.AskSound;
                        break;
                    case BarkTone.Ask:
                        syllablePitch *= QuestionRise;
                        break;
                    case BarkTone.Exclaim when voice.ExclaimSound != null:
                        sound = voice.ExclaimSound;
                        break;
                }
            }

            var audio = sound.Params
                .WithPitchScale(syllablePitch)
                .WithVolume(sound.Params.Volume + volume)
                .WithMaxDistance(reach);
            _pending.Add(new Syllable(source, at, sound, audio));

            at += TimeSpan.FromSeconds(gap * (1f + _random.NextFloat(-RhythmWobble, RhythmWobble)));
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_pending.Count == 0)
            return;

        var now = _timing.RealTime;
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var syllable = _pending[i];
            if (syllable.At > now)
                continue;

            _pending.RemoveAt(i);
            Play(syllable);
        }
    }

    private void Play(Syllable syllable)
    {
        var sound = _audio.ResolveSound(syllable.Sound);
        if (syllable.Source is not { } source)
        {
            _audio.PlayGlobal(sound, Filter.Local(), false, syllable.Params);
            return;
        }

        if (TerminatingOrDeleted(source))
            return;

        _audio.PlayEntity(sound, Filter.Local(), source, false, syllable.Params);
    }
}
