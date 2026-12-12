// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.FrameProbe;

/// <summary>
/// Limits shared by both ends of a frame probe.
/// </summary>
public static class FrameProbeLimits
{
    /// <summary>The longest side of a sampled frame, in pixels.</summary>
    public const int MaxSide = 1024;

    /// <summary>Bytes in one part.</summary>
    public const int PartSize = 8 * 1024;

    /// <summary>The most bytes one frame may take.</summary>
    public const int MaxBytes = 512 * 1024;

    public const int MaxParts = (MaxBytes + PartSize - 1) / PartSize;

    /// <summary>
    /// Seconds between parts, both ways (about 100 KB/s). Sent all at once, a frame floods the reliable channel with
    /// hundreds of small fragments and a slow connection times out.
    /// </summary>
    public const float PartInterval = 0.08f;
}

/// <summary>
/// Asks a client for one frame of its viewport after the given delay.
/// </summary>
[Serializable, NetSerializable]
public sealed class FrameProbeRequestEvent(int token, float delay) : EntityEventArgs
{
    public int Token = token;
    public float Delay = delay;
}

/// <summary>
/// One part of a sampled frame, encoded as JPEG. <see cref="Count"/> of zero means the frame could not be taken.
/// </summary>
[Serializable, NetSerializable]
public sealed class FrameProbePartEvent(int token, int index, int count, byte[] data) : EntityEventArgs
{
    public int Token = token;
    public int Index = index;
    public int Count = count;
    public byte[] Data = data;
}

/// <summary>
/// Announces a frame that is about to arrive in parts, and what to call it.
/// </summary>
[Serializable, NetSerializable]
public sealed class FrameProbeHeaderEvent(int token, int count, string title) : EntityEventArgs
{
    public int Token = token;
    public int Count = count;
    public string Title = title;
}
