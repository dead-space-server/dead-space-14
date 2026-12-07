// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared.DeadSpace.TTS;

namespace Content.Server.DeadSpace.TTS;

internal static class NttsAudioProcessor
{
    internal const string NaturalFilter = "alimiter=limit=0.841:level=false:latency=true";

    public static async Task<byte[]> ProcessAsync(string executable, byte[] input, TtsAudioProfile profile,
        CancellationToken cancellation)
    {
        var rate = FindSampleRate(input);
        if (rate == 0)
            throw new InvalidDataException("Unsupported NTTS audio");

        var filter = profile switch
        {
            TtsAudioProfile.Radio => "highpass=f=950,lowpass=f=550,acrusher=bits=4:mix=0.46:mode=log,loudnorm=I=-13:LRA=7:TP=-1.5",
            TtsAudioProfile.StationAnnouncement =>
                FormattableString.Invariant($"asetrate={Math.Round(rate * 0.955)},aresample={rate},") +
                "highpass=f=160,lowpass=f=4100,acrusher=bits=5:mix=0.65:mode=log,tremolo=f=28:d=0.18," +
                "aecho=0.85:0.9:44:0.18,loudnorm=I=-13:LRA=7:TP=-1.5",
            _ => NaturalFilter,
        };
        // Build a continuous timeline from the filtered samples before encoding Vorbis.
        filter += ",asetpts=N/SR/TB";

        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        string[] arguments =
        [
            "-hide_banner", "-loglevel", "error", "-xerror", "-protocol_whitelist", "pipe",
            "-f", "ogg", "-i", "pipe:0", "-map", "0:a:0", "-map_metadata", "-1",
            "-af", filter, "-ac", "1", "-ar", rate.ToString(CultureInfo.InvariantCulture),
            "-c:a", "libvorbis", "-q:a", "5", "-f", "ogg", "pipe:1",
        ];
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = start };
        try
        {
            cancellation.ThrowIfCancellationRequested();
            if (!process.Start())
                throw new InvalidOperationException("FFmpeg did not start");
        }
        catch (Win32Exception error)
        {
            throw new InvalidOperationException("FFmpeg could not start. Check tts.ntts_ffmpeg_path.", error);
        }

        // A failed reader must stop FFmpeg even if it is blocked writing to that pipe.
        using var run = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        using var stopProcess = run.Token.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception)
            {
                // FFmpeg can exit between HasExited and Kill.
            }
        });

        var output = ReadOutputAsync(process.StandardOutput.BaseStream, run);
        var errorOutput = DrainErrorsAsync(process.StandardError, run.Token);
        var write = WriteInputAsync(process, input, run.Token);
        await Task.WhenAll(process.WaitForExitAsync(), output, errorOutput, write).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();

        if (process.ExitCode != 0)
            throw new InvalidDataException($"FFmpeg exited with code {process.ExitCode}: {await errorOutput.ConfigureAwait(false)}");

        var bytes = await output.ConfigureAwait(false);
        if (FindSampleRate(bytes, vorbisOnly: true) != rate)
            throw new InvalidDataException("FFmpeg returned invalid Vorbis audio");

        return bytes;
    }

    private static async Task<byte[]> ReadOutputAsync(Stream stream, CancellationTokenSource run)
    {
        try
        {
            return await NttsSpeechSynthesis.ReadAudioAsync(stream, run.Token).ConfigureAwait(false);
        }
        catch
        {
            run.Cancel();
            throw;
        }
    }

    private static async Task<string> DrainErrorsAsync(StreamReader reader, CancellationToken cancellation)
    {
        const int maxErrorChars = 2048;
        var error = new char[maxErrorChars];
        var length = 0;
        var buffer = new char[512];
        while (true)
        {
            var count = await reader.ReadAsync(buffer, cancellation).ConfigureAwait(false);
            if (count == 0)
                return new string(error, 0, length).Trim();
            var kept = Math.Min(count, maxErrorChars - length);
            buffer.AsSpan(0, kept).CopyTo(error.AsSpan(length));
            length += kept;
        }
    }

    private static async Task WriteInputAsync(Process process, byte[] input, CancellationToken cancellation)
    {
        await using var stream = process.StandardInput.BaseStream;
        try
        {
            await stream.WriteAsync(input, cancellation).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // An early FFmpeg exit closes stdin. Report the process error instead.
        }
    }

    // Reads the first identification packet and rejects incomplete Ogg pages.
    internal static int FindSampleRate(ReadOnlySpan<byte> audio, bool vorbisOnly = false)
    {
        var rate = 0;
        var offset = 0;
        var ended = false;
        while (offset < audio.Length)
        {
            var page = audio[offset..];
            if (page.Length < 27 || !page.StartsWith("OggS"u8) || page[4] != 0 || ended)
                return 0;
            var segments = page[26];
            if (page.Length < 27 + segments)
                return 0;
            var bodyLength = 0;
            foreach (var size in page.Slice(27, segments))
                bodyLength += size;
            var headerSize = 27 + segments;
            if (bodyLength > page.Length - headerSize)
                return 0;

            if (offset == 0)
            {
                if ((page[5] & 2) == 0 || segments == 0)
                    return 0;
                var packet = page.Slice(headerSize, page[27]);
                if (packet.Length >= 30 && packet.StartsWith("\x01vorbis"u8))
                    rate = BinaryPrimitives.ReadInt32LittleEndian(packet[12..]);
                else if (!vorbisOnly && packet.Length >= 19 && packet.StartsWith("OpusHead"u8))
                    rate = 48000;
                if (rate is < 8000 or > 192000)
                    return 0;
            }

            offset += headerSize + bodyLength;
            ended = (page[5] & 4) != 0;
        }

        return ended ? rate : 0;
    }
}
