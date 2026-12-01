// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Content.Server.DeadSpace.TTS;

public static class NttsSpeechSynthesis
{
    private const int MaxParts = 3;
    private static readonly Regex Boundaries = new(@"[.!?,;:…]+(?:[ \t]+[.!?…]+)*(?=\s|$)|\n+");
    private static readonly Regex Words = new(@"[\p{L}\p{N}]+");

    public readonly record struct Part(string Text, double Pause);

    public static List<Part> Split(string text)
    {
        var cuts = new List<(int End, double Pause)> { (text.Length, 0) };
        var candidates = Boundaries.Matches(text)
            .Select(match => (End: match.Index + match.Length, Pause: PauseAfter(match.Value)))
            .OrderByDescending(cut => cut.Pause);
        // Prefer stronger boundaries while keeping enough context on both sides of each cut.
        foreach (var cut in candidates)
        {
            if (cuts.Count == MaxParts)
                break;

            var next = cuts.FindIndex(boundary => boundary.End > cut.End);
            if (next < 0)
                continue;
            var start = next > 0 ? cuts[next - 1].End : 0;
            if (HasContext(text[start..cut.End]) && HasContext(text[cut.End..cuts[next].End]))
                cuts.Insert(next, cut);
        }

        var parts = new List<Part>(cuts.Count);
        var offset = 0;
        foreach (var (end, pause) in cuts)
        {
            var chunk = text[offset..end].Trim();
            if (char.IsLetter(chunk[^1]))
                chunk += ".";
            parts.Add(new Part(chunk, pause));
            offset = end;
        }

        return parts;
    }

    private static double PauseAfter(string punctuation) =>
        punctuation.Contains('…') || punctuation.Contains("..", StringComparison.Ordinal) ? 0.65
        : punctuation.IndexOfAny(['.', '!', '?', '\n']) >= 0 ? 0.4
        : 0.2;

    private static bool HasContext(string text)
    {
        var words = Words.Matches(text);
        return words.Count >= 2 && words.Sum(word => word.Length) >= 10;
    }

    public static async Task<(byte[] Audio, bool Cacheable)> GenerateAsync(HttpClient client, string url, string token,
        string speaker, string text, bool pauses, TimeSpan timeout)
    {
        var parts = pauses ? Split(text) : [new Part(text, 0)];
        using var deadline = new CancellationTokenSource(timeout);

        var chunks = new List<(byte[] Data, double Pause)>(parts.Count);
        try
        {
            foreach (var part in parts)
            {
                var data = await RequestAsync(client, url, token, speaker, part.Text, deadline.Token, "wav");
                chunks.Add((data, part.Pause));
            }
            var audio = await Task.Run(() => NttsAudioJoiner.Join(chunks, deadline.Token), deadline.Token);
            return (audio, true);
        }
        catch (Exception ex) when (ex is InvalidDataException or OperationCanceledException ||
            ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests or HttpStatusCode.BadRequest
                or HttpStatusCode.UnprocessableEntity or HttpStatusCode.UnsupportedMediaType })
        {
            using var fallback = new CancellationTokenSource(timeout);
            return (await RequestAsync(client, url, token, speaker, text, fallback.Token), false);
        }
    }

    private static async Task<byte[]> RequestAsync(HttpClient client, string url, string token, string speaker,
        string text, CancellationToken cancellation, string format = "ogg")
    {
        for (var retry = false; ; retry = true)
        {
            TimeSpan delay;
            using (var request = NttsSpeechRequest.Create(url, token, speaker, text, format))
            using (var response = await client.SendAsync(request, cancellation))
            {
                if (retry || response.StatusCode != HttpStatusCode.TooManyRequests)
                {
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsByteArrayAsync(cancellation);
                }

                var retryAfter = response.Headers.RetryAfter;
                delay = retryAfter?.Delta ?? (retryAfter?.Date - DateTimeOffset.UtcNow) ?? TimeSpan.FromSeconds(1);
            }
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, cancellation);
        }
    }
}
