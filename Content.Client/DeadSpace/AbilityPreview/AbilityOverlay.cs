// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Wizard.Runes;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Actions;
using Content.Client.UserInterface.Systems.Actions.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.AbilityPreview;

internal interface IAbilitySlot
{
    EntityUid? Skill { get; }
}

internal abstract class AbilityOverlay(IClyde clyde, IGameTiming timing) : Overlay
{
    protected static EntityUid? PreviewAction(IUserInterfaceManager ui, out bool aiming)
    {
        var selected = ui.GetUIController<ActionUIController>().SelectingTargetFor;
        aiming = selected != null;
        if (aiming)
            return selected;
        for (var control = ui.CurrentlyHovered; control != null; control = control.Parent)
        {
            if (control is ActionButton button)
                return button.Action?.Owner;
            if (control is RadialMenuButton radial)
            {
                foreach (var child in radial.Children)
                    if (child is IAbilitySlot clock)
                        return clock.Skill;
            }
        }
        return null;
    }

    protected void DrawPath(DrawingHandleWorld handle, Vector2 center, Vector2 dest, float range, float radius, Color color)
    {
        var delta = dest - center;
        var dir = Vector2.Normalize(delta);
        var reach = Math.Min(delta.Length(), range);
        if (reach > 0.3f)
            Line(handle, center + dir * 0.3f, center + dir * reach, color.WithAlpha(0.55f), 0.027f);
        if (delta.LengthSquared() > range * range)
            Line(handle, center + dir * reach, dest, Invalid.WithAlpha(0.6f), 0.027f);
        if (radius > 0)
            Area(handle, dest, radius, color);
    }

    protected static readonly Color Aim = Color.FromHex("#85e5d7d0");
    protected static readonly Color Invalid = Color.FromHex("#f0776deb");
    protected static readonly Color Effect = Color.FromHex("#ffd38dda");
    protected readonly List<Vector2> _quad = new(6);
    protected float Seconds => (float) timing.CurTime.TotalSeconds;

    protected void Reticle(DrawingHandleWorld handle, Vector2 center, bool valid)
    {
        var color = valid ? Aim : Invalid;
        var pulse = 0.95f + 0.05f * MathF.Sin(Seconds * 6f);
        var glow = Box2.CenteredAround(center, new Vector2(0.52f));
        handle.DrawTextureRect(RuneCircleArt.Glow(clyde), glow, color.WithAlpha(0.35f));
        RuneCircleArt.DrawRing(clyde, handle, center, 0.29f * pulse, 1.7f,
            4, 0.6f, Seconds * 0.8f, color.WithAlpha(0.95f));
        if (valid)
            return;
        var slash = new Vector2(0.085f);
        var backslash = new Vector2(0.085f, -0.085f);
        Line(handle, center - slash, center + slash, color, 0.045f);
        Line(handle, center - backslash, center + backslash, color, 0.045f);
    }

    protected void Area(DrawingHandleWorld handle, Vector2 center, float radius, Color color)
    {
        handle.DrawCircle(center, radius, color.WithAlpha(0.07f));
        Ring(handle, center, radius, color);
    }

    protected void Ring(DrawingHandleWorld handle, Vector2 center, float radius, Color color)
    {
        var small = radius < 0.6f;
        RuneCircleArt.DrawRing(clyde, handle, center, radius, small ? 1.5f : 2f,
            small ? 4 : Math.Clamp((int) (radius * 10), 12, 120), 0.7f, -Seconds * 0.12f,
            color.WithAlpha(color.A * 0.8f));
    }

    protected void Line(DrawingHandleWorld handle, Vector2 start, Vector2 end, Color color, float width = 0.04f)
        => RuneCircleArt.Line(_quad, handle, start, end, width, color);

    protected void Lane(DrawingHandleWorld handle, Vector2 start, Vector2 direction, float length, float halfWidth, Color color)
    {
        if (length <= 0)
            return;
        var side = new Vector2(-direction.Y, direction.X) * halfWidth;
        var end = start + length * direction;
        Line(handle, start, end, color.WithAlpha(0.085f), halfWidth * 2);
        var edge = color.WithAlpha(0.68f);
        Line(handle, start + side, end + side, edge);
        Line(handle, start - side, end - side, edge);
        Line(handle, end - side, end + side, edge);
        var tip = end - direction * Math.Min(0.35f, length);
        Line(handle, tip - side * 0.35f, end, color);
        Line(handle, tip + side * 0.35f, end, color);
    }
}
