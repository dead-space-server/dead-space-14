// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
namespace Content.Shared.DeadSpace.TTS;

public enum TtsAudioProfile : byte
{
    Natural,
    Radio,
    StationAnnouncement,
}

public static class TtsAudioLimits
{
    public const int MaxAudioBytes = 2 * 1024 * 1024;

    public static byte[]? Bounded(byte[]? data)
        => data is { Length: > 0 and <= MaxAudioBytes } ? data : null;
}
