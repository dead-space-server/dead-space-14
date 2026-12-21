// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Changeling;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map;

namespace Content.Client.DeadSpace.Changeling;

public sealed partial class ChangelingAbsoluteEyeSystem
{
    private readonly List<(ChangelingStrikeEvent Strike, TimeSpan Started)> _strikes = [];

    private void OnStrike(ChangelingStrikeEvent strike)
        => _strikes.Add((strike, _timing.CurTime));

    private void UpdateFieldEffects()
    {
        for (var i = _strikes.Count - 1; i >= 0; i--)
        {
            if ((_timing.CurTime - _strikes[i].Started).TotalSeconds >= 0.65)
                _strikes.RemoveAt(i);
        }

        var eyes = EntityQueryEnumerator<ChangelingEyeMarkerComponent, SpriteComponent>();
        while (eyes.MoveNext(out var uid, out _, out var sprite))
        {
            var owner = TryComp<ChangelingVitalsComponent>(_player.LocalEntity, out var vitals) &&
                vitals.Eye == GetNetEntity(uid);
            var near = _player.LocalEntity is { } viewer && _transform.InRange(viewer, uid, 2.25f);
            var visible = owner || near;
            if (sprite.Visible != visible)
                _sprites.SetVisible((uid, sprite), visible);
            var alpha = owner ? 1f : 0.48f;
            if (MathF.Abs(sprite.Color.A - alpha) > 0.01f)
                _sprites.SetColor((uid, sprite), sprite.Color.WithAlpha(alpha));
        }
    }

    private sealed partial class SkillOverlay
    {
        private static readonly Color Ink = Color.FromHex("#2b172a");
        private static readonly Color Bone = Color.FromHex("#ffe7c0");
        private static readonly Color Marrow = Color.FromHex("#b33a54");
        private static readonly Color Bile = Color.FromHex("#97bc53");
        private static readonly Color Scent = Color.FromHex("#ff6565");
        private static readonly Color Shade = Color.FromHex("#c480ff");

        private void DrawStrikes(in OverlayDrawArgs args)
        {
            var handle = args.WorldHandle;
            var now = sys._timing.CurTime;
            foreach (var (strike, start) in sys._strikes)
            {
                if (strike.Origin.MapId != args.MapId)
                    continue;
                var origin = strike.Origin.Position;
                var age = (float) (now - start).TotalSeconds / 0.65f;
                if (age is < 0 or >= 1)
                    continue;

                if (strike.Kind == ChangelingStrike.Lance)
                {
                    var extent = Math.Clamp(Math.Min(age * 5, (1 - age) * 2.2f), 0, 1);
                    Lance(handle, origin, strike.Delta * extent);
                    continue;
                }

                var push = strike.Kind == ChangelingStrike.Shove;
                var color = push ? Aim : Effect;
                var pulse = color.WithAlpha(1 - age);
                var radius = strike.Delta.Length() * MathF.Sqrt(age);
                var sweep = push ? MathF.PI / 3 : MathF.PI;
                var normal = Vector2.Normalize(strike.Delta);
                var count = push ? 16 : 48;
                for (var i = 0; i < count; i++)
                {
                    var angle = (2 * i / (float) count - 1) * sweep;
                    var ray = new Angle(angle).RotateVec(normal);
                    var end = new Angle(angle + 1.8 * sweep / count).RotateVec(normal);
                    handle.DrawLine(origin + ray * radius, origin + end * radius, pulse);
                    if (i % 2 == 0)
                    {
                        var stone = origin + ray * (radius + 0.11f);
                        handle.DrawLine(stone - ray * 0.28f, stone, pulse);
                        handle.DrawCircle(stone, 0.047f, pulse);
                    }
                }
            }

            var blobs = sys.EntityQueryEnumerator<ChangelingResinComponent>();
            while (blobs.MoveNext(out var uid, out _))
            {
                var point = sys._transform.GetMapCoordinates(uid);
                if (point.MapId != args.MapId)
                    continue;
                var center = point.Position;
                handle.DrawCircle(center, 0.16f, Ink);
                handle.DrawCircle(center, 0.125f, Bile);
                handle.DrawCircle(center + new Vector2(-0.04f, 0.045f), 0.045f, Bone);
            }
        }

        private void DrawField(in OverlayDrawArgs args, EntityUid viewer, MapCoordinates from)
        {
            var handle = args.WorldHandle;
            var now = sys._timing.CurTime;
            if (!sys.TryComp<ChangelingVitalsComponent>(viewer, out var vitals))
                return;
            var beat = MathF.Sin((float) now.TotalSeconds * 5);
            if (vitals.Eye is { } marker && sys.TryGetEntity(marker, out var eye) &&
                sys._transform.GetMapCoordinates(eye.Value) is var here && here.MapId == args.MapId)
                Ring(handle, here.Position, 0.44f + 0.04f * beat, Shadow);

            foreach (var prey in vitals.Prey)
            {
                if (prey.MapId != args.MapId)
                    continue;
                var delta = prey.Position - from.Position;
                if (delta.LengthSquared() < 0.02f)
                    continue;
                var dir = Vector2.Normalize(delta);
                var side = new Vector2(-dir.Y, dir.X);
                for (var i = 0; i < 3; i++)
                {
                    var tip = from.Position + dir * (0.65f + 0.2f * i + 0.045f * beat);
                    handle.DrawLine(tip, tip - dir * 0.12f + side * 0.1f, Scent);
                    handle.DrawLine(tip, tip - dir * 0.12f - side * 0.1f, Scent);
                }
                Ring(handle, prey.Position, 0.36f + beat * 0.04f, Scent);
            }

            if (vitals.WatchPoint is not { } watch || watch.MapId != args.MapId ||
                sys.TryComp<EyeComponent>(viewer, out var view) && sys.HasComp<ChangelingEyeMarkerComponent>(view.Target))
                return;
            Ring(handle, watch.Position, 4, Shade.WithAlpha(0.48f));
            var rotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
            foreach (var net in vitals.Watched)
            {
                if (!sys.TryGetEntity(net, out var target) || !sys.TryComp<SpriteComponent>(target, out var sprite))
                    continue;
                var position = sys._transform.GetMapCoordinates(target.Value);
                if (position.MapId != args.MapId)
                    continue;
                if (!args.WorldAABB.Enlarged(1f).Contains(position.Position))
                    continue;

                var modulation = handle.Modulate;
                handle.Modulate = Shade;
                try
                {
                    sys._sprites.RenderSprite((target.Value, sprite), handle, rotation,
                        sys._transform.GetWorldRotation(target.Value), position.Position);
                }
                finally
                {
                    handle.SetTransform(Matrix3x2.Identity);
                    handle.Modulate = modulation;
                }
                handle.DrawCircle(position.Position, 0.42f, Shade, false);
            }
        }

        private static void Lance(DrawingHandleWorld handle, Vector2 start, Vector2 delta)
        {
            if (delta.LengthSquared() < 0.1f)
                return;
            var dir = Vector2.Normalize(delta);
            var side = new Vector2(-dir.Y, dir.X);
            var tip = start + delta;
            var basePoint = start + dir * 0.22f;
            for (var i = -4; i <= 4; i++)
            {
                var edge = Math.Abs(i);
                var tone = edge == 4 ? Ink : edge >= 2 ? Marrow : Bone;
                handle.DrawLine(basePoint + side * (i * 0.024f), tip + side * (i * 0.009f), tone);
            }
            for (var sign = -1; sign <= 1; sign += 2)
            {
                var barb = tip - dir * 0.42f + side * (sign * 0.16f);
                handle.DrawLine(tip, barb, Ink);
                handle.DrawLine(tip - dir * 0.05f, barb - side * (sign * 0.04f), Bone);
                handle.DrawLine(tip - dir * 0.29f, barb, Marrow);
                for (var i = 0.65f; i < delta.Length() - 0.45f; i += 0.48f)
                {
                    var hook = start + dir * i;
                    handle.DrawLine(hook, hook - dir * 0.16f + side * (sign * 0.14f), Bone);
                }
            }
        }
    }
}
