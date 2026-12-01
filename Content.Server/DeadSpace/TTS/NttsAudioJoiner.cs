// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading;
using OggVorbisEncoder;

namespace Content.Server.DeadSpace.TTS;

public static class NttsAudioJoiner
{
    private readonly record struct WavClip(ReadOnlyMemory<byte> Pcm, int Rate, int Channels)
    {
        public int Frames => Pcm.Length / (Channels * sizeof(short));
    }

    public static byte[] Join(IReadOnlyList<(byte[] Data, double Pause)> chunks, CancellationToken cancellation)
    {
        var clips = new WavClip[chunks.Count];
        var totalFrames = 0;
        for (var i = 0; i < chunks.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            clips[i] = ReadWav(chunks[i].Data);
            var clip = clips[i];
            if (clip.Rate != clips[0].Rate || clip.Channels != clips[0].Channels)
                throw new InvalidDataException("Inconsistent NTTS audio formats");

            totalFrames += clip.Frames + (int) Math.Round(clip.Rate * chunks[i].Pause);
            if (totalFrames > clip.Rate * 120)
                throw new InvalidDataException("Excessive NTTS audio duration");
        }

        var rate = clips[0].Rate;
        var channels = clips[0].Channels;
        var samples = Enumerable.Range(0, channels).Select(_ => new float[totalFrames]).ToArray();
        var transitionFrames = rate * 4 / 1000;
        const float pcmScale = 0.89125f / 32768; // Leave 1 dB of headroom before Vorbis encoding.
        var offset = 0;
        for (var i = 0; i < clips.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            var clip = clips[i];
            var pcm = clip.Pcm.Span;
            for (var frame = 0; frame < clip.Frames; frame++)
            {
                // Taper the edges at joins so cuts from non-zero samples cannot click.
                var fadeIn = i > 0 ? Math.Min(1f, frame / (float) transitionFrames) : 1f;
                var fadeOut = i + 1 < clips.Length ? Math.Min(1f, (clip.Frames - frame - 1) / (float) transitionFrames) : 1f;
                var scale = pcmScale * Math.Min(fadeIn, fadeOut);
                for (var channel = 0; channel < channels; channel++)
                {
                    var sample = BinaryPrimitives.ReadInt16LittleEndian(pcm[((frame * channels + channel) * sizeof(short))..]);
                    samples[channel][offset + frame] = sample * scale;
                }
            }

            offset += clip.Frames + (int) Math.Round(rate * chunks[i].Pause);
        }

        try
        {
            return Encode(samples, rate, cancellation);
        }
        catch (ArithmeticException ex)
        {
            throw new InvalidDataException("Unable to encode NTTS audio as Ogg Vorbis", ex);
        }
    }

    private static WavClip ReadWav(byte[] bytes)
    {
        var data = bytes.AsSpan();
        if (data.Length < 12 || !data[..4].SequenceEqual("RIFF"u8) || !data[8..12].SequenceEqual("WAVE"u8)
            || BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != data.Length - 8)
            throw new InvalidDataException("Invalid NTTS WAV header");

        var channels = 0;
        var rate = 0;
        ReadOnlyMemory<byte> pcm = default;
        for (var offset = 12; offset < data.Length;)
        {
            var header = data[offset..];
            if (header.Length < 8)
                throw new InvalidDataException("Incomplete NTTS WAV chunk");

            var length = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
            if (length < 0 || length > header.Length - 8)
                throw new InvalidDataException("Invalid NTTS WAV chunk size");

            var chunk = header.Slice(8, length);
            if (header[..4].SequenceEqual("fmt "u8))
            {
                if (length < 16 || BinaryPrimitives.ReadUInt16LittleEndian(chunk) != 1
                    || BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]) != 16)
                    throw new InvalidDataException("NTTS WAV must contain 16-bit PCM");
                channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
            }
            else if (header[..4].SequenceEqual("data"u8))
            {
                pcm = bytes.AsMemory(offset + 8, length);
            }
            offset += 8 + length + (length & 1);
        }

        if (channels is < 1 or > 2 || rate is < 8000 or > 48000 || pcm.Length == 0
            || pcm.Length % (channels * sizeof(short)) != 0 || pcm.Length / (channels * sizeof(short)) > rate * 120)
            throw new InvalidDataException("Invalid NTTS WAV audio data");

        return new WavClip(pcm, rate, channels);
    }

    private static byte[] Encode(float[][] samples, int sampleRate, CancellationToken cancellation = default)
    {
        using var output = new MemoryStream();
        var info = VorbisInfo.InitVariableBitRate(samples.Length, sampleRate, 0.9f);
        var stream = new OggStream(1);
        stream.PacketIn(HeaderPacketBuilder.BuildInfoPacket(info));
        stream.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(new Comments()));
        stream.PacketIn(HeaderPacketBuilder.BuildBooksPacket(info));
        WritePages(stream, output, true);
        var encoder = ProcessingState.Create(info);
        // Encoder 1.2.2 starts its first window in the input buffer: supply the pre-roll so no speech is discarded.
        var preRoll = info.CodecSetup.BlockSizes[1] / 2;
        encoder.WriteData(Enumerable.Range(0, samples.Length).Select(_ => new float[preRoll]).ToArray(), preRoll);
        for (var offset = 0; offset < samples[0].Length; offset += 512)
        {
            cancellation.ThrowIfCancellationRequested();
            encoder.WriteData(samples, Math.Min(512, samples[0].Length - offset), offset);
            while (!stream.Finished && encoder.PacketOut(out var packet))
            {
                stream.PacketIn(packet);
                WritePages(stream, output, false);
            }
        }
        encoder.WriteEndOfStream();
        while (!stream.Finished && encoder.PacketOut(out var packet))
        {
            stream.PacketIn(packet);
            WritePages(stream, output, false);
        }
        WritePages(stream, output, true);
        return output.ToArray();
    }

    private static void WritePages(OggStream stream, Stream output, bool force)
    {
        while (stream.PageOut(out var page, force))
        {
            output.Write(page.Header);
            output.Write(page.Body);
        }
    }
}
