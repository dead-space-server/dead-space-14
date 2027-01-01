// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.NewYear;

public sealed class NewYearBackdrop : Control
{
    private static readonly Color Ice = Color.FromHex("#B7DBF3");
    private static readonly Color Gold = Color.FromHex("#FFCC80");
    private static readonly Color Scarlet = Color.FromHex("#E85845");
    private static readonly Color Snow = Color.FromHex("#F2F7FC");

    private readonly IConfigurationManager _cfg;
    private readonly bool _credits;
    private readonly Texture? _garland;
    private readonly Texture?[] _tree = new Texture?[5];
    private float _time;
    private bool _still;

    public NewYearBackdrop(IConfigurationManager cfg, IResourceCache cache, bool credits)
    {
        _cfg = cfg;
        _credits = credits;
        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
        if (cache.TryGetResource<RSIResource>(new ResPath("/Textures/_DeadSpace/Objects/NewYear/festive.rsi"), out var decorations) &&
            decorations.RSI.TryGetState("garland", out var garland))
            _garland = garland.GetFrame(RsiDirection.South, 0);

        if (credits && cache.TryGetResource<RSIResource>(new ResPath("/Textures/_DeadSpace/Objects/Decoration/new-year-tree.rsi"), out var trees) &&
            trees.RSI.TryGetState("base", out var tree))
        {
            for (var i = 0; i < _tree.Length; i++)
                _tree[i] = tree.GetFrame(RsiDirection.South, i);
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (!VisibleInTree)
            return;

        _still = _cfg.GetCVar(CCVars.ReducedMotion);
        if (!_still)
            _time = (_time + args.DeltaSeconds) % 3600f;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var w = PixelSize.X;
        var h = PixelSize.Y;
        var unit = Math.Max(1f, MathF.Round(UIScale));
        for (var i = 0; i < Math.Clamp(w * h / 12000, 42, 170); i++)
        {
            var depth = (i % 5 + 2) / 6f;
            var phase = i * 1.77f;
            var x = (w * (i * 0.618034f % 1f)) + 11 * UIScale * MathF.Sin(phase + _time * 0.6f);
            var y = (h + 8) * ((i * 0.371f + _time * (0.024f + depth * 0.024f)) % 1f) - 4f;
            var radius = unit * (i % 4 == 0 ? 1f : 0.6f);
            var tint = Ice.WithAlpha(depth * (_credits ? 0.5f : 0.74f));
            Dot(handle, x, y, radius, tint);
            if (i % 9 == 0)
                Star(handle, x, y, unit, Snow.WithAlpha(0.52f));
        }

        if (_garland != null)
        {
            var count = Math.Clamp((int)(w / (58 * UIScale)), 4, 60);
            var step = w / (float)count;
            var span = step * (32f / 31f);
            var top = 2 * UIScale - span * 0.25f;
            for (var i = 0; i < count; i++)
            {
                var x = i * step;
                handle.DrawTextureRect(_garland, new UIBox2(x, top, x + span, top + span));
                var glow = 0.53f + 0.25f * MathF.Sin(i * 1.6f + _time * 2.2f);
                var color = i % 4 == 0 ? Ice : i % 3 == 0 ? Scarlet : Gold;
                Dot(handle, x + step / 2, top + span * 0.46f, 4 * unit, color.WithAlpha(0.11f * glow));
                Dot(handle, x + step / 2, top + span * 0.46f, 1.7f * unit, color.WithAlpha(glow));
            }
        }

        if (!_credits)
            return;

        var side = MathF.Min(150 * UIScale, w * 0.112f);
        if (_tree[(int)(_time * 10) % _tree.Length] is { } tree)
            handle.DrawTextureRect(tree, new UIBox2(w - side, h - side, w, h), Color.White.WithAlpha(0.88f));

        if (_still)
            return;

        for (var i = 0; i < 4; i++)
        {
            var age = (_time + i * 1.49f) % 6f;
            if (age > 1.85f)
                continue;

            var x = w * (i % 2 == 0 ? 0.1f : 0.9f);
            var y = h * (0.21f + 0.105f * i);
            var travel = 1f - MathF.Exp(-3f * age);
            var hue = i == 1 ? Ice : i == 2 ? Scarlet : Gold;
            var alpha = 1f - age / 1.85f;
            for (var j = 0; j < 32; j++)
            {
                var a = j * MathF.Tau / 32 + i;
                var r = travel * MathF.Min(w * 0.087f, 104 * UIScale) * (j % 2 == 0 ? 1 : 0.66f);
                var p = x + MathF.Cos(a) * r;
                var q = y + MathF.Sin(a) * r + 18 * UIScale * age * age;
                if (j % 4 == 0)
                    Star(handle, p, q, unit, hue.WithAlpha(alpha));
                else
                    Dot(handle, p, q, 1.35f * unit, hue.WithAlpha(alpha * 0.8f));
            }
        }
    }

    private static void Dot(DrawingHandleScreen handle, float x, float y, float r, Color color)
    {
        handle.DrawRect(new UIBox2(MathF.Floor(x - r), MathF.Floor(y - r),
            MathF.Ceiling(x + r), MathF.Ceiling(y + r)), color);
    }

    private static void Star(DrawingHandleScreen handle, float x, float y, float u, Color color)
    {
        handle.DrawRect(new UIBox2(x - 3 * u, y - u, x + 3 * u, y + u), color);
        handle.DrawRect(new UIBox2(x - u, y - 3 * u, x + u, y + 3 * u), color);
    }
}
