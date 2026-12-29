// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Content.Server.DeadSpace.TTS;

internal static class NttsSpeechSynthesis
{
    internal const int MaxAudioBytes = Content.Shared.DeadSpace.TTS.TtsAudioLimits.MaxAudioBytes;

    public static async Task<byte[]> RequestAsync(HttpClient client, string url, string token, string speaker,
        string text, CancellationToken cancellation)
    {
        using var request = NttsSpeechRequest.Create(url, token, speaker, text);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > MaxAudioBytes)
            throw new InvalidDataException("NTTS response exceeds the audio size limit");

        await using var input = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        var audio = await ReadAudioAsync(input, cancellation).ConfigureAwait(false);
        if (NttsAudioProcessor.FindSampleRate(audio) == 0)
            throw new InvalidDataException("NTTS returned invalid or unsupported Ogg audio");

        return audio;
    }

    internal static async Task<byte[]> ReadAudioAsync(Stream stream, CancellationToken cancellation)
    {
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (true)
        {
            var count = await stream.ReadAsync(buffer, cancellation).ConfigureAwait(false);
            if (count == 0)
                return output.ToArray();
            if (output.Length + count > MaxAudioBytes)
                throw new InvalidDataException("NTTS audio exceeds the size limit");
            output.Write(buffer, 0, count);
        }
    }
}
