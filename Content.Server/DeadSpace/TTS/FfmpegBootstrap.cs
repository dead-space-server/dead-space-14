// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Content.Server.DeadSpace.TTS;

internal static class FfmpegBootstrap
{
    private const string PackageVersion = "0.8.2";
    private const string DefaultExecutable = "ffmpeg";

    private sealed record Archive(string Url, long Size, string Sha256, string Entry);

    private static readonly Dictionary<string, Archive> Archives = new()
    {
        ["win-x64"] = new(
            "https://files.pythonhosted.org/packages/d9/07/73b19acba7237928a8199c5526d9370b842bf51db457c4cbe835d7d2b9cd/imageio_ffmpeg-0.8.2-py3-none-win_amd64.whl",
            38893844, "c5d528e1daa9c17c71d7a600c31e1a0983ca739a20dd014159b2b7431b0b1ea7",
            "imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe"),
        ["linux-x64"] = new(
            "https://files.pythonhosted.org/packages/5d/14/3b70aad546d18016d41ab45f41046ea0ab857a9b353fdf12f3f07a7a6f15/imageio_ffmpeg-0.8.2-py3-none-manylinux_2_28_x86_64.whl",
            67998765, "4749aa8d7c46c0c194373e97d0dba0b8cee66cd1c4fcea84a91ac37d46f79dc1",
            "imageio_ffmpeg/binaries/ffmpeg-linux-x86_64-v9.0.2"),
    };

    internal static async Task<string?> PrepareAsync(HttpClient client, ISawmill log, string configuredPath,
        string? userData, bool autoInstall)
    {
        try
        {
            if (configuredPath != DefaultExecutable)
            {
                if (!string.IsNullOrWhiteSpace(configuredPath) && await HasVorbisAsync(configuredPath).ConfigureAwait(false))
                    return configuredPath;

                log.Warning("Configured FFmpeg is unavailable or lacks libvorbis. Check tts.ntts_ffmpeg_path.");
                return null;
            }

            var binaryName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : DefaultExecutable;
            var searchPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var entry in searchPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var directory = entry.Trim().Trim('"');
                if (!Path.IsPathFullyQualified(directory))
                    continue;

                var file = Path.Combine(directory, binaryName);
                if (File.Exists(file) && await HasVorbisAsync(file).ConfigureAwait(false))
                    return file;
            }

            var rid = RuntimeInformation.RuntimeIdentifier;
            if (userData is null || !Archives.TryGetValue(rid, out var archive))
            {
                log.Warning($"FFmpeg with libvorbis was not found. Configure tts.ntts_ffmpeg_path for {rid}.");
                return null;
            }

            var installDir = Path.Combine(userData, "tools", "ffmpeg", PackageVersion, rid);
            var installed = Path.Combine(installDir, binaryName);
            if (File.Exists(installed) && await HasVorbisAsync(installed).ConfigureAwait(false))
                return installed;

            if (!autoInstall)
            {
                log.Warning("FFmpeg with libvorbis was not found. Check PATH or tts.ntts_ffmpeg_path.");
                return null;
            }

            log.Info($"Downloading FFmpeg for {rid}.");
            await InstallAsync(client, archive, installDir, installed).ConfigureAwait(false);
            log.Info($"FFmpeg with libvorbis is ready at '{installed}'.");
            return installed;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or HttpRequestException
                                       or OperationCanceledException or CryptographicException or InvalidDataException or NotSupportedException)
        {
            log.Warning($"Could not prepare FFmpeg for NTTS: {error.Message}");
            return null;
        }
    }

    private static async Task InstallAsync(HttpClient client, Archive archive, string directory, string destination)
    {
        Directory.CreateDirectory(directory);
        var stage = Path.Combine(directory, Guid.NewGuid().ToString("N"));
        var executable = stage + "-" + Path.GetFileName(destination);
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        var cancellation = deadline.Token;
        try
        {
            using var response = await client.GetAsync(archive.Url, HttpCompletionOption.ResponseHeadersRead, cancellation)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is { } length && length != archive.Size)
                throw new InvalidDataException("FFmpeg archive size does not match the pinned release");

            await using var buffer = new FileStream(stage + ".zip", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                64 * 1024, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            await using var source = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
            var block = new byte[64 * 1024];
            while (true)
            {
                var count = await source.ReadAsync(block, cancellation).ConfigureAwait(false);
                if (count == 0)
                    break;
                if (buffer.Length + count > archive.Size)
                    throw new InvalidDataException("FFmpeg archive exceeds the pinned size");
                await buffer.WriteAsync(block.AsMemory(0, count), cancellation).ConfigureAwait(false);
            }

            buffer.Position = 0;
            var hash = await SHA256.HashDataAsync(buffer, cancellation).ConfigureAwait(false);
            if (buffer.Length != archive.Size || !hash.AsSpan().SequenceEqual(Convert.FromHexString(archive.Sha256)))
                throw new InvalidDataException("FFmpeg archive did not match the pinned SHA-256");

            buffer.Position = 0;
            using var zip = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true);
            var entry = zip.GetEntry(archive.Entry) ?? throw new InvalidDataException("FFmpeg binary missing from the archive");
            await using (var input = entry.Open())
            await using (var output = new FileStream(executable, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await input.CopyToAsync(output, cancellation).ConfigureAwait(false);
            }

            if (OperatingSystem.IsLinux())
                File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            if (!await HasVorbisAsync(executable).ConfigureAwait(false))
                throw new InvalidDataException("Downloaded FFmpeg cannot run or lacks libvorbis");

            File.Move(executable, destination, overwrite: true);
        }
        finally
        {
            File.Delete(executable);
        }
    }

    private static async Task<bool> HasVorbisAsync(string executable)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("-hide_banner");
        start.ArgumentList.Add("-encoders");

        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start())
                return false;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or ArgumentException)
        {
            return false;
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var error = process.StandardError.ReadToEndAsync(deadline.Token);
            await Task.WhenAll(output, error, process.WaitForExitAsync(deadline.Token)).ConfigureAwait(false);
            return process.ExitCode == 0 &&
                   (await output.ConfigureAwait(false)).Contains(" libvorbis ", StringComparison.Ordinal);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception)
            {
                // FFmpeg may have exited after the cancellation.
            }
            return false;
        }
    }
}
