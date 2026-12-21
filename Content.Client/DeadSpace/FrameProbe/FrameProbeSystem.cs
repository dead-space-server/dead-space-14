// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Content.Client.Viewport;
using Content.Shared.DeadSpace.FrameProbe;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Client.Utility;
using Robust.Shared.Asynchronous;
using Robust.Shared.Timing;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Content.Client.DeadSpace.FrameProbe;

/// <summary>
/// Viewport frame sampling: encodes off the main thread and sends in parts, and displays received frames.
/// </summary>
public sealed partial class FrameProbeSystem : EntitySystem
{
    private const float MaxDelay = 5f;

    /// <summary>A frame that never comes back (e.g. a client without a window) stops blocking new ones after this.</summary>
    private static readonly TimeSpan SampleTimeout = TimeSpan.FromSeconds(10);
    private static readonly Vector2 WindowSize = new(960, 600);

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ITaskManager _tasks = default!;

    private (int Token, TimeSpan Due)? _scheduled;
    private TimeSpan? _samplingSince;
    private readonly Queue<FrameProbePartEvent> _outgoing = new();
    private TimeSpan _nextPart;

    private int _incomingToken;
    private string _incomingTitle = string.Empty;
    private byte[]?[]? _incoming;
    private int _incomingReceived;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<FrameProbeRequestEvent>(OnRequest);
        SubscribeNetworkEvent<FrameProbeHeaderEvent>(OnHeader);
        SubscribeNetworkEvent<FrameProbePartEvent>(OnPart);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _scheduled = null;
        _outgoing.Clear();
        _incoming = null;
    }

    private void OnRequest(FrameProbeRequestEvent ev)
    {
        if (_samplingSince is { } since && _timing.RealTime - since > SampleTimeout)
            _samplingSince = null;

        if (_scheduled != null || _samplingSince != null)
            return;

        var delay = Math.Clamp(ev.Delay, 0f, MaxDelay);
        _scheduled = (ev.Token, _timing.RealTime + TimeSpan.FromSeconds(delay));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_scheduled is { } scheduled && _timing.RealTime >= scheduled.Due)
        {
            _scheduled = null;
            Sample(scheduled.Token);
        }

        if (_outgoing.Count > 0 && _timing.RealTime >= _nextPart && _outgoing.TryDequeue(out var part))
        {
            RaiseNetworkEvent(part);
            _nextPart = _timing.RealTime + TimeSpan.FromSeconds(FrameProbeLimits.PartInterval);
        }
    }

    private void Sample(int token)
    {
        _samplingSince = _timing.RealTime;
        _clyde.Screenshot(ScreenshotType.Final, image =>
        {
            // Reading the window back gives black on some drivers, overlays and swap chains; the world's own
            // render target does not depend on any of them, so it is taken instead, without the UI.
            if (IsBlack(image) && (_eye.MainViewport as ScalingViewport)?.Viewport is { } viewport)
            {
                image.Dispose();
                viewport.RenderTarget.CopyPixelsToMemory<Rgb24>(world => EncodeAndSend(token, world));
                return;
            }

            EncodeAndSend(token, image);
        });
    }

    /// <summary>Whether no sampled pixel is brighter than near-black.</summary>
    private static bool IsBlack(Image<Rgb24> image)
    {
        // The client sandbox does not allow the image's indexer, only its pixel span.
        var pixels = image.GetPixelSpan();
        // A prime step spreads the samples over all rows and columns whatever the frame size.
        for (var i = 0; i < pixels.Length; i += 97)
        {
            var pixel = pixels[i];
            if (Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) > 8)
                return false;
        }

        return true;
    }

    private void EncodeAndSend(int token, Image<Rgb24> image)
    {
        // The encoding runs on the thread pool; only the sending goes back to the main thread.
        Task.Run(() =>
        {
            byte[]? data = null;
            try
            {
                data = Encode(image);
            }
            catch (Exception)
            {
                data = null;
            }
            finally
            {
                image.Dispose();
            }

            _tasks.RunOnMainThread(() => Send(token, data));
        });
    }

    /// <summary>
    /// Encodes the frame, scaling it down further while it is too big to send: a busy, noisy frame can be.
    /// </summary>
    private static byte[]? Encode(Image<Rgb24> image)
    {
        var longest = Math.Max(image.Width, image.Height);
        var side = Math.Min(longest, FrameProbeLimits.MaxSide);
        for (var attempt = 0; attempt < 4; attempt++, side = side * 3 / 4)
        {
            using var stream = new MemoryStream();
            if (side < longest)
            {
                var scale = (float) side / longest;
                var width = Math.Max(1, (int) (image.Width * scale));
                var height = Math.Max(1, (int) (image.Height * scale));
                using var scaled = image.Clone(context => context.Resize(width, height));
                scaled.SaveAsJpeg(stream);
            }
            else
            {
                image.SaveAsJpeg(stream);
            }

            if (stream.Length <= FrameProbeLimits.MaxBytes)
                return stream.ToArray();
        }

        return null;
    }

    private void Send(int token, byte[]? data)
    {
        _samplingSince = null;
        if (data == null || data.Length == 0 || data.Length > FrameProbeLimits.MaxBytes)
        {
            _outgoing.Enqueue(new FrameProbePartEvent(token, 0, 0, Array.Empty<byte>()));
            return;
        }

        var count = (data.Length + FrameProbeLimits.PartSize - 1) / FrameProbeLimits.PartSize;
        for (var i = 0; i < count; i++)
        {
            var start = i * FrameProbeLimits.PartSize;
            var part = data.AsSpan(start, Math.Min(FrameProbeLimits.PartSize, data.Length - start)).ToArray();
            _outgoing.Enqueue(new FrameProbePartEvent(token, i, count, part));
        }
    }

    private void OnHeader(FrameProbeHeaderEvent ev)
    {
        if (ev.Count <= 0 || ev.Count > FrameProbeLimits.MaxParts)
            return;

        _incomingToken = ev.Token;
        _incomingTitle = ev.Title;
        _incoming = new byte[ev.Count][];
        _incomingReceived = 0;
    }

    private void OnPart(FrameProbePartEvent ev)
    {
        if (_incoming == null || ev.Token != _incomingToken || ev.Count != _incoming.Length ||
            ev.Index < 0 || ev.Index >= _incoming.Length || _incoming[ev.Index] != null)
            return;

        _incoming[ev.Index] = ev.Data;
        if (++_incomingReceived < _incoming.Length)
            return;

        var parts = _incoming;
        _incoming = null;

        using var stream = new MemoryStream();
        foreach (var part in parts)
        {
            stream.Write(part!, 0, part!.Length);
        }

        stream.Position = 0;
        Show(stream, _incomingTitle);
    }

    private void Show(Stream stream, string title)
    {
        OwnedTexture texture;
        try
        {
            using var image = Image.Load<Rgba32>(stream);
            texture = _clyde.LoadTextureFromImage(image);
        }
        catch (Exception e)
        {
            Log.Error($"Could not show a sampled frame: {e.Message}");
            return;
        }

        var window = new DefaultWindow
        {
            Title = title,
            MinSize = WindowSize,
        };
        window.Contents.AddChild(new TextureRect
        {
            Texture = texture,
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            HorizontalExpand = true,
            VerticalExpand = true,
        });
        window.OnClose += texture.Dispose;
        window.OpenCentered();
    }
}
