using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared.Corvax.CCCVars;
using Content.Shared.DeadSpace.TTS;
using Content.Shared.DeadSpace.Gizmo; //DS-14
using Content.Server.DeadSpace.TTS;
using Prometheus;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;

namespace Content.Server.Corvax.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSManager
{
    private static readonly Histogram RequestTimings = Metrics.CreateHistogram(
        "tts_req_timings",
        "Timings of TTS API requests",
        new HistogramConfiguration()
        {
            LabelNames = new[] { "type" },
            Buckets = Histogram.ExponentialBuckets(.1, 1.5, 10),
        });

    private static readonly Counter WantedCount = Metrics.CreateCounter(
        "tts_wanted_count",
        "Amount of wanted TTS audio.");

    private static readonly Counter ReusedCount = Metrics.CreateCounter(
        "tts_reused_count",
        "Amount of reused TTS audio from cache.");

    //DS-14 start
    private static readonly Counter GizmoRequests = Metrics.CreateCounter(
        "gizmo_tts_requests_total",
        "HTTP synthesis requests started by gizmos.",
        new CounterConfiguration { LabelNames = new[] { "provider" } });

    private int? GizmoLimit(bool gizmo) => gizmo ? _cfg.GetCVar(GizmoCVars.TtsMaxConcurrent) : null;
    //DS-14 end

    [Dependency] private IConfigurationManager _cfg = default!;

    private readonly HttpClient _httpClient = new();
    private ISawmill _sawmill = default!;
    private string _apiUrl = string.Empty;
    private string _apiToken = string.Empty;

    // DS14-start
    [Dependency] private IResourceManager _resources = default!;

    private readonly TtsAudioCache<AudioKey> _cache = new();
    private readonly HttpClient _sileroClient = new() { Timeout = Timeout.InfiniteTimeSpan };
    private CancellationTokenSource _sileroRequests = new();
    private readonly object _ffmpegSetupLock = new();
    private (string Path, bool AutoInstall, Task<string?> Ready)? _ffmpegSetup;
    private readonly SemaphoreSlim _nttsRequests = new(8);
    private readonly SemaphoreSlim _ffmpegProcesses = new(Math.Clamp(Environment.ProcessorCount / 2, 1, 4));

    private readonly record struct AudioKey(string Provider, string Url, string TokenHash, string Speaker,
        string Text, TtsAudioProfile? Profile = null, string? Executable = null);
    // DS14-end

    public void Initialize()
    {
        _sawmill = Logger.GetSawmill("tts");
        _cfg.OnValueChanged(CCCVars.TTSMaxCache, max => ResetCache(max), true); // DS14
        _cfg.OnValueChanged(CCCVars.TTSApiUrl, v => _apiUrl = v, true);
        _cfg.OnValueChanged(CCCVars.TTSApiToken, v => _apiToken = v, true);
        // DS14-start
        _cfg.OnValueChanged(CCCVars.TTSEnabled, _ => StartFfmpegSetup());
        _cfg.OnValueChanged(TTSProviderCVars.Provider, _ => StartFfmpegSetup());
        _cfg.OnValueChanged(TTSProviderCVars.NttsFfmpegPath, _ => StartFfmpegSetup());
        _cfg.OnValueChanged(TTSProviderCVars.NttsAutoInstallFfmpeg, _ => StartFfmpegSetup());
        StartFfmpegSetup();
        // DS14-end
    }

    // DS14-start
    public async Task<byte[]?> ConvertSileroTextToSpeech(string speaker, string ssml, bool gizmo = false) //DS-14
    {
        var generation = _cache.Generation;
        var url = _apiUrl;
        var token = _apiToken;
        var key = new AudioKey(TTSVoices.Silero, url, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))),
            speaker, ssml);
        var roundCancellation = _sileroRequests.Token;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(roundCancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(_cfg.GetCVar(CCCVars.TTSApiTimeout)));
        var cancellation = deadline.Token;
        WantedCount.Inc();
        try
        {
            //DS-14 start
            var audio = _cache.GetOrCreate(key, generation,
                () => MeasureAsync(() =>
                {
                    if (gizmo)
                        GizmoRequests.WithLabels(TTSVoices.Silero).Inc();
                    return RequestSileroAsync(_sileroClient, url, token, speaker, ssml, cancellation);
                }, "Silero", roundCancellation), out var reused, GizmoLimit(gizmo));
            //DS-14 end
            if (reused)
                ReusedCount.Inc();
            return await audio.WaitAsync(cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public async Task<byte[]?> ConvertNttsTextToSpeech(string speaker, string text, TtsAudioProfile profile, bool gizmo = false) //DS-14
    {
        var url = _cfg.GetCVar(TTSProviderCVars.NttsApiUrl);
        var token = _cfg.GetCVar(TTSProviderCVars.NttsApiToken);
        var generation = _cache.Generation;
        var key = new AudioKey(TTSVoices.Ntts, url, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))),
            speaker, text);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(_cfg.GetCVar(CCCVars.TTSApiTimeout)));
        var cancellation = deadline.Token;
        WantedCount.Inc();
        try
        {
            var executable = await GetFfmpegAsync().WaitAsync(cancellation).ConfigureAwait(false);
            if (executable is null)
                return null;

            var processedKey = key with { Profile = profile, Executable = executable };
            var audio = _cache.GetOrCreate(processedKey, generation,
                () => ProcessNttsAsync(key, token, executable, profile, generation, cancellation, gizmo), out var reused); //DS-14
            if (reused)
                ReusedCount.Inc();
            return await audio.WaitAsync(cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private void StartFfmpegSetup()
    {
        if (_cfg.GetCVar(CCCVars.TTSEnabled) && _cfg.GetCVar(TTSProviderCVars.Provider) == TTSVoices.Ntts)
            _ = GetFfmpegAsync();
    }

    private Task<string?> GetFfmpegAsync()
    {
        var path = _cfg.GetCVar(TTSProviderCVars.NttsFfmpegPath);
        var autoInstall = _cfg.GetCVar(TTSProviderCVars.NttsAutoInstallFfmpeg);
        lock (_ffmpegSetupLock)
        {
            if (_ffmpegSetup is { } current && current.Path == path && current.AutoInstall == autoInstall)
                return current.Ready;

            var dataDirectory = _resources.UserData.RootDir;
            var ready = Task.Run(() => FfmpegBootstrap.PrepareAsync(_httpClient, _sawmill, path, dataDirectory, autoInstall));
            _ffmpegSetup = (path, autoInstall, ready);
            return ready;
        }
    }

    public void ResetCache(int? maxEntries = null)
    {
        _cache.Reset(maxEntries);
        var previous = _sileroRequests;
        _sileroRequests = new CancellationTokenSource();
        previous.Cancel();
        previous.Dispose();
    }

    private async Task<byte[]?> ProcessNttsAsync(AudioKey key, string token, string executable, TtsAudioProfile profile,
        int generation, CancellationToken cancellation, bool gizmo) //DS-14
    {
        //DS-14 start
        var source = await _cache.GetOrCreate(key, generation,
            () => RequestNttsAsync(key, token, cancellation, gizmo), out _, GizmoLimit(gizmo))
            .WaitAsync(cancellation).ConfigureAwait(false);
        //DS-14 end
        if (source is null)
            return null;

        return await MeasureAsync(async () =>
        {
            await _ffmpegProcesses.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                return await Task.Run(() => NttsAudioProcessor.ProcessAsync(executable, source, profile, cancellation), cancellation)
                    .ConfigureAwait(false);
            }
            finally
            {
                _ffmpegProcesses.Release();
            }
        }, "NttsFfmpeg").ConfigureAwait(false);
    }

    //DS-14 start
    private Task<byte[]?> RequestNttsAsync(AudioKey key, string token, CancellationToken cancellation, bool gizmo)
    {
        if (gizmo && !_nttsRequests.Wait(0, cancellation))
            return Task.FromResult<byte[]?>(null);

        return MeasureAsync(async () =>
        {
            if (!gizmo)
                await _nttsRequests.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                if (gizmo)
                    GizmoRequests.WithLabels(TTSVoices.Ntts).Inc();
                return await NttsSpeechSynthesis.RequestAsync(_httpClient, key.Url, token, key.Speaker, key.Text, cancellation)
                    .ConfigureAwait(false);
            }
            finally
            {
                _nttsRequests.Release();
            }
        }, "NttsHttp");
    }
    //DS-14 end

    internal static async Task<byte[]> RequestSileroAsync(HttpClient client, string url, string token, string speaker,
        string text, CancellationToken cancellation)
    {
        var body = new GenerateVoiceRequest { ApiToken = token, Text = text, Speaker = speaker };
        using var response = await client.PostAsJsonAsync(url, body, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<GenerateVoiceResponse>(cancellationToken: cancellation)
            .ConfigureAwait(false);
        var audio = Convert.FromBase64String(json.Results.First().Audio);
        return audio.Length > 0 ? audio : throw new InvalidDataException("Silero returned empty audio");
    }

    private async Task<byte[]?> MeasureAsync(Func<Task<byte[]>> generate, string stage, CancellationToken roundCancellation = default)
    {
        var started = Stopwatch.GetTimestamp();
        var result = "Error";
        try
        {
            var audio = await generate().ConfigureAwait(false);
            result = "Success";
            return audio;
        }
        catch (OperationCanceledException)
        {
            if (roundCancellation.IsCancellationRequested)
                result = "Canceled";
            else
            {
                result = "Timeout";
                _sawmill.Warning($"{stage} timed out");
            }
        }
        catch (HttpRequestException error)
        {
            _sawmill.Warning($"{stage} failed ({error.StatusCode?.ToString() ?? error.HttpRequestError.ToString()})");
        }
        catch (Exception error)
        {
            _sawmill.Warning($"{stage} failed: {error.Message}");
        }
        finally
        {
            RequestTimings.WithLabels(stage == "Silero" ? result : stage + result).Observe(Stopwatch.GetElapsedTime(started).TotalSeconds);
        }
        return null;
    }
    // DS14-end

    private struct GenerateVoiceRequest
    {
        public GenerateVoiceRequest()
        {
        }

        [JsonPropertyName("api_token")]
        public string ApiToken { get; set; } = "";

        [JsonPropertyName("text")]
        public string Text { get; set; } = "";

        [JsonPropertyName("speaker")]
        public string Speaker { get; set; } = "";

        [JsonPropertyName("ssml")]
        public bool SSML { get; private set; } = true;

        [JsonPropertyName("word_ts")]
        public bool WordTS { get; private set; } = false;

        [JsonPropertyName("put_accent")]
        public bool PutAccent { get; private set; } = true;

        [JsonPropertyName("put_yo")]
        public bool PutYo { get; private set; } = false;

        [JsonPropertyName("sample_rate")]
        public int SampleRate { get; private set; } = 24000;

        [JsonPropertyName("format")]
        public string Format { get; private set; } = "ogg";
    }

    private struct GenerateVoiceResponse
    {
        [JsonPropertyName("results")]
        public List<VoiceResult> Results { get; set; }

        [JsonPropertyName("original_sha1")]
        public string Hash { get; set; }
    }

    private struct VoiceResult
    {
        [JsonPropertyName("audio")]
        public string Audio { get; set; }
    }
}
