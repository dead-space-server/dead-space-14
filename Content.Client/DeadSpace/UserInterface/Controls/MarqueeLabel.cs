// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.UserInterface.Controls;

/// <summary>
/// A label that takes whatever width it is given. Text that doesn't fit slides to its end and back, so it can be read
/// in full; text that fits stands still.
/// </summary>
public sealed partial class MarqueeLabel : Label
{
    /// <summary>UI units a second.</summary>
    private const float Speed = 30f;

    /// <summary>Seconds the text rests at each end.</summary>
    private const float Pause = 1.5f;

    [Dependency] private IConfigurationManager _cfg = default!;

    private float _textWidth;
    private float _time;

    public MarqueeLabel()
    {
        IoCManager.InjectDependencies(this);
        RectClipContent = true;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        _textWidth = size.X;
        return size with { X = 0f };
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _time = _textWidth > Width && !_cfg.GetCVar(CCVars.ReducedMotion) ? _time + args.DeltaSeconds : 0f;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var overflow = _textWidth - Width;
        if (overflow <= 0f)
        {
            base.Draw(handle);
            return;
        }

        // The label draws a text wider than itself from its alignment; the slide starts from the left edge.
        var start = Align switch
        {
            AlignMode.Left => 0f,
            AlignMode.Right => overflow,
            _ => overflow / 2f,
        };

        var transform = handle.GetTransform();
        var shift = MathF.Round((start - Slide(overflow, _time)) * UIScale);
        handle.SetTransform(Matrix3x2.CreateTranslation(shift, 0f) * transform);
        base.Draw(handle);
        handle.SetTransform(transform);
    }

    /// <summary>How far the text has slid at <paramref name="time"/>: rest, to the end, rest, back.</summary>
    private static float Slide(float overflow, float time)
    {
        var travel = overflow / Speed;
        var t = time % (2f * (Pause + travel));
        if (t > Pause + travel)
            return overflow - Math.Clamp((t - 2f * Pause - travel) * Speed, 0f, overflow);

        return Math.Clamp((t - Pause) * Speed, 0f, overflow);
    }
}
