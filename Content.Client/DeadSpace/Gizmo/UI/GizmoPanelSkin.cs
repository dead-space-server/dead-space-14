// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed record GizmoPanelSkin(string Name, Color Base, Color Surface, Color Edge, Color Ink, Color Dim, Color Accent)
{
    private static Color C(string value) => Color.FromHex(value);

    public static GizmoPanelSkin? Create(string name, string accent)
    {
        GizmoPanelSkin? skin = name switch
        {
            "orbit" => new(name, C("#0b1521"), C("#112435"), C("#294356"), C("#ecf7ff"), C("#8faec4"), C("#57e5d2")),
            "foundry" => new(name, C("#191b20"), C("#26292e"), C("#484a4e"), C("#fff4d8"), C("#c6beae"), C("#ffb640")),
            "phosphor" => new(name, C("#071610"), C("#0e261c"), C("#22533a"), C("#c5ffbb"), C("#83ba8c"), C("#79fa94")),
            _ => null,
        };
        return skin != null && accent.Length != 0 ? skin with { Accent = C(accent) } : skin;
    }

    public Color Contrast => (Accent.R * 0.299f + Accent.G * 0.587f + Accent.B * 0.114f) > 0.55f
        ? Base : Color.White;

    public PanelContainer Group(BoxContainer body)
    {
        var card = new PanelContainer
        {
            HorizontalExpand = true,
            PanelOverride = GizmoChrome.Frame(Surface, Edge),
        };
        body.Margin = new Thickness(12, 8);
        card.AddChild(body);
        return card;
    }

    public void PaintKey(Button key, bool primary, BaseButton.DrawModeEnum state)
    {
        var hover = state == BaseButton.DrawModeEnum.Hover;
        var pressed = state == BaseButton.DrawModeEnum.Pressed;
        var disabled = state == BaseButton.DrawModeEnum.Disabled;
        var fill = disabled ? Base : pressed ? Edge : primary ? Accent : Surface;
        if (hover)
            fill = Color.InterpolateBetween(fill, primary ? Contrast : Accent, 0.14f);
        key.StyleBoxOverride = GizmoChrome.Frame(fill, hover || pressed || primary && !disabled ? Accent : Edge);
        key.Label.FontColorOverride = disabled ? Dim : pressed ? Accent : primary ? Contrast : Ink;
    }
}

internal sealed class GizmoPanelMeter(GizmoPanelSkin skin, Color ink, int steps) : ProgressBar
{
    protected override void Draw(DrawingHandleScreen h)
    {
        var width = PixelSize.X;
        var height = PixelSize.Y;
        var count = Math.Min(steps, Math.Max(1, width / 5));
        var fraction = Math.Clamp(Value / MaxValue, 0f, 1f);
        var gap = Math.Max(1, (int) MathF.Round(2 * UIScale));
        for (var i = 0; i < count; i++)
        {
            var x = i * width / count;
            var end = (i + 1) * width / count - (i == count - 1 ? 0 : gap);
            if (end <= x)
                continue;
            var part = Math.Clamp(fraction * count - i, 0f, 1f);
            var active = x + MathF.Round((end - x) * part);
            if (active < end)
                h.DrawRect(new UIBox2(active, 0, end, height), skin.Edge);
            if (active > x)
                h.DrawRect(new UIBox2(x, 0, active, height), ink);
        }
    }
}

internal sealed class GizmoPanelIllustration : Control
{
    private readonly GizmoPanelSkin _skin;
    private readonly Texture _sprite;

    public GizmoPanelIllustration(GizmoPanelSkin skin, Texture sprite, int height)
    {
        _skin = skin;
        _sprite = sprite;
        MinHeight = height;
        HorizontalExpand = VerticalExpand = RectClipContent = true;
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        var w = PixelSize.X;
        var height = PixelSize.Y;
        var center = new Vector2(w / 2, height / 2);
        var accent = _skin.Accent;
        var grid = _skin.Edge.WithAlpha(0.52f);
        h.DrawRect(PixelSizeBox, _skin.Base);
        var pitch = Math.Max(10, (int) MathF.Round(16 * UIScale));
        for (var x = w / 2 % pitch; x < w; x += pitch)
            h.DrawLine(new Vector2(x, 0), new Vector2(x, height), grid);
        for (var y = height / 2 % pitch; y < height; y += pitch)
            h.DrawLine(new Vector2(0, y), new Vector2(w, y), grid);

        if (_skin.Name == "orbit")
        {
            var r = Math.Min(w, height) * 0.4f;
            h.DrawCircle(center, r, accent.WithAlpha(0.06f));
            h.DrawCircle(center, r, accent.WithAlpha(0.36f), false);
            h.DrawCircle(center, r + 6, accent.WithAlpha(0.14f), false);
            for (var i = 0; i < 32; i++)
            {
                var angle = i * MathF.Tau / 32;
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                h.DrawLine(center + dir * (r + 4), center + dir * (r + (i % 4 == 0 ? 11 : 6)), accent.WithAlpha(0.64f));
            }
        }
        else if (_skin.Name == "foundry")
        {
            for (var x = -6; x < w; x += 14)
            for (var i = 0; i < 6; i++)
                h.DrawRect(new UIBox2(x + i, height - i - 1, x + i + 7, height - i), accent);
        }

        var size = new Vector2(_sprite.Width, _sprite.Height);
        var scale = Math.Min((w - 12) / size.X, (height - 12) / size.Y);
        if (scale <= 0)
            return;
        var half = size * (scale >= 1 ? MathF.Floor(scale) : scale) / 2;
        h.DrawTextureRect(_sprite, new UIBox2(center - half, center + half));
        if (_skin.Name == "phosphor")
        {
            for (var y = 0; y < height; y += 3)
                h.DrawRect(new UIBox2(0, y, w, y + 1), accent.WithAlpha(0.12f));
        }

        for (var i = 0; i < 4; i++)
        {
            var x = (i & 1) == 0 ? 6 : w - 7;
            var y = (i & 2) == 0 ? 6 : height - (_skin.Name == "foundry" ? 13 : 7);
            var corner = new Vector2(x, y);
            h.DrawLine(corner, corner + new Vector2((i & 1) == 0 ? 9 : -9, 0), accent);
            h.DrawLine(corner, corner + new Vector2(0, (i & 2) == 0 ? 9 : -9), accent);
        }
    }
}
