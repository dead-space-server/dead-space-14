// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Audio;
using Content.Client.DeadSpace.Lavaland.Bosses;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.Lavaland.Components;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Lavaland;

/// <summary>
/// Now and then a track of <see cref="LavalandAmbientMusicComponent"/> plays to the local player on its map.
/// It goes with the boss music settings and gives way to the boss and raid music.
/// </summary>
public sealed partial class LavalandAmbientMusicSystem : EntitySystem
{
    private const float FadeInDuration = 3f;
    private const float FadeOutDuration = 3f;

    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ContentAudioSystem _contentAudio = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private LavalandBossHudSystem _bossMusic = default!;

    private EntityUid? _stream;

    /// <summary>The map the timer was set on; another map sets it anew.</summary>
    private EntityUid? _map;

    private TimeSpan _nextPlay;
    private bool _enabled = true;
    private float _volume = 1f;

    public override void Initialize()
    {
        base.Initialize();
        _cfg.OnValueChanged(CCCCVars.BossMusicEnabled, OnEnabledChanged, true);
        _cfg.OnValueChanged(CCCCVars.BossMusicVolume, OnVolumeChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _cfg.UnsubValueChanged(CCCCVars.BossMusicEnabled, OnEnabledChanged);
        _cfg.UnsubValueChanged(CCCCVars.BossMusicVolume, OnVolumeChanged);
        Stop();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var map = _player.LocalEntity is { } local ? Transform(local).MapUid : null;
        if (map is not { } mapUid || !TryComp<LavalandAmbientMusicComponent>(mapUid, out var music))
        {
            _map = null;
            Stop();
            return;
        }

        var now = _timing.CurTime;
        if (_map != mapUid)
        {
            // The first track comes a while after arriving, not at once.
            _map = mapUid;
            _nextPlay = now + NextInterval(music);
        }

        if (_stream != null && !Exists(_stream))
            _stream = null;

        if (!_enabled || _bossMusic.MusicPlaying)
        {
            Stop();
            // A track missed meanwhile is not played the moment the fight ends.
            if (now >= _nextPlay)
                _nextPlay = now + NextInterval(music);
            return;
        }

        if (_stream != null || now < _nextPlay)
            return;

        var stream = _audio.PlayGlobal(new SoundCollectionSpecifier(music.Collection), Filter.Local(), false, Params());
        _stream = stream?.Entity;
        if (stream != null)
            _contentAudio.FadeIn(_stream, stream.Value.Component, FadeInDuration);

        // Counted from the start: a track is a few minutes long, far less than the pause.
        _nextPlay = now + NextInterval(music);
    }

    private TimeSpan NextInterval(LavalandAmbientMusicComponent music)
    {
        var min = (float) music.MinInterval.TotalSeconds;
        var max = Math.Max(min, (float) music.MaxInterval.TotalSeconds);
        return TimeSpan.FromSeconds(_random.NextFloat(min, max));
    }

    private AudioParams Params()
    {
        return AudioParams.Default.WithVolume(SharedAudioSystem.GainToVolume(Math.Max(_volume, 0.001f)));
    }

    private void Stop()
    {
        if (_stream == null)
            return;

        _contentAudio.FadeOut(_stream, duration: FadeOutDuration);
        _stream = null;
    }

    private void OnEnabledChanged(bool enabled)
    {
        _enabled = enabled;
    }

    private void OnVolumeChanged(float volume)
    {
        _volume = Math.Clamp(volume, 0f, 1f);
        if (_stream != null)
            _audio.SetVolume(_stream, Params().Volume);
    }
}
