// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Phobias;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.Utility;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Phobias;

internal enum PhobiaVariant
{
    Standard,
    LooseMask,
    Mild,
}

public sealed class PhobiaOverlay : Overlay
{
    internal const float SecondCue = 1.65f;
    private readonly IEntityManager _entities;
    private readonly SharedTransformSystem _transform;
    private readonly IGameTiming _timing;
    private readonly TimeSpan _start;
    private readonly RSI.State? _primary;
    private readonly RSI.State? _secondary;
    private readonly Font? _font;
    private static readonly Color LaughFill = Color.FromHex("#F1F3F5");
    private static readonly Color LaughInk = Color.FromHex("#1A222E");
    private static readonly Color WhisperFill = Color.FromHex("#221B29");
    private static readonly Color WhisperInk = Color.FromHex("#FFE0D1");
    private readonly string _firstLine;
    private readonly string _secondLine;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;
    public EntityUid Viewer { get; }
    public EntityUid Target { get; }
    public PhobiaEffectPrototype Effect { get; }
    internal PhobiaVariant Variant { get; }
    internal bool Mild => Variant == PhobiaVariant.Mild;
    internal float Duration => Mild ? Effect.Duration * 0.5f : Effect.Duration;
    internal float Elapsed => (float) (_timing.CurTime - _start).TotalSeconds;

    internal PhobiaOverlay(EntityUid viewer, EntityUid target, PhobiaEffectPrototype effect, PhobiaVariant variant,
        string firstLine, string secondLine, IEntityManager entities, SharedTransformSystem transform, IGameTiming timing, IResourceCache resources)
    {
        Viewer = viewer;
        Target = target;
        Effect = effect;
        Variant = variant;
        _entities = entities;
        _transform = transform;
        _timing = timing;
        _start = timing.CurTime;
        _primary = LoadState(resources, effect.Sprite);
        _secondary = LoadState(resources, effect.SecondarySprite);
        _firstLine = firstLine;
        _secondLine = secondLine;
        if (firstLine.Length > 0 || secondLine.Length > 0)
            _font = new VectorFont(resources.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 11);
    }

    private static RSI.State? LoadState(IResourceCache resources, SpriteSpecifier.Rsi? sprite)
    {
        if (sprite != null && resources.TryGetResource<RSIResource>(SpriteSystem.TextureRoot / sprite.RsiPath, out var rsi)
            && rsi.RSI.TryGetState(sprite.RsiState, out var state))
            return state;

        return null;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.ViewportControl == null || !_entities.TryGetComponent<EyeComponent>(Viewer, out var eye)
            || args.Viewport.Eye != eye.Eye || !_entities.TryGetComponent<SpriteComponent>(Target, out var sprite)
            || !sprite.AddToTree)
            return;

        var map = _transform.GetMapCoordinates(Target);
        if (map.MapId != args.MapId || !args.WorldBounds.Contains(map.Position))
            return;

        var matrix = args.ViewportControl.GetWorldToScreenMatrix();
        var position = Vector2.Transform(map.Position, matrix);
        var unit = Vector2.TransformNormal(Vector2.UnitX, matrix).Length();
        var time = Elapsed;
        var intensity = Math.Clamp(MathF.Min(time / 0.35f, (Duration - time) / 0.45f), 0f, 1f);
        if (intensity <= 0 || unit <= 0)
            return;

        var handle = args.ScreenHandle;
        var original = handle.GetTransform();
        handle.SetTransform(Matrix3x2.Identity);
        if (Effect.ID == PhobiaSystem.Arachnophobia.Id)
        {
            if (!Mild)
            {
                handle.DrawEntity(Target, position, new Vector2(unit / 32f * (1f + 2.3f * intensity)),
                    null, eye.Eye.Rotation, sprite: sprite);
            }
            DrawSwarm(handle, args.ViewportBounds, unit, time, intensity);
        }
        else
        {
            var clown = Effect.ID == PhobiaSystem.Coulrophobia.Id;
            var center = position + new Vector2(sprite.Offset.X, -sprite.Offset.Y) * unit;
            var size = sprite.Scale * unit;
            if (clown)
                DrawClown(handle, args.ViewportBounds, sprite, eye.Eye.Rotation, position, unit, time, intensity);

            var text = clown || time < SecondCue ? _firstLine : _secondLine;
            DrawSpeech(handle, center - new Vector2(0, size.Y * 0.64f), text, intensity, clown);
        }

        handle.SetTransform(original);
    }

    private void DrawClown(DrawingHandleScreen handle, UIBox2i bounds, SpriteComponent sprite, Angle eyeRotation,
        Vector2 position, float unit, float time, float intensity)
    {
        if (Variant == PhobiaVariant.LooseMask)
        {
            var pulse = (0.55f + 0.07f * MathF.Sin(time * 16f)) * intensity;
            handle.DrawEntity(Target, position, new Vector2(unit / 32f * (1f + pulse)),
                null, eyeRotation, sprite: sprite);
        }
        else
        {
            var angle = (_transform.GetWorldRotation(Target) + eyeRotation).Reduced().FlipPositive();
            var facing = sprite.EnableDirectionOverride
                ? sprite.DirectionOverride.Convert(RsiDirectionType.Dir4)
                : SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
            DrawGrin(position, facing);
        }

        if (time < SecondCue)
            return;

        var peek = Math.Clamp((time - SecondCue) / 0.5f, 0f, 1f) * intensity;
        var edge = new Vector2(bounds.Right + unit * sprite.Scale.X * (0.53f - 0.64f * peek),
            bounds.Top + bounds.Height * 0.37f);
        handle.DrawEntity(Target, edge, new Vector2(unit / 32f), Angle.Zero,
            overrideDirection: Direction.South, sprite: sprite);
        if (Variant != PhobiaVariant.LooseMask)
            DrawGrin(edge, RsiDirection.South);

        void DrawGrin(Vector2 origin, RsiDirection direction)
        {
            if (_primary == null || direction == RsiDirection.North)
                return;

            var frames = _primary.GetFrames(_primary.RsiDirections == RsiDirectionType.Dir1 ? RsiDirection.South : direction);
            var frame = frames[(int) (time / _primary.GetDelay(0)) % frames.Length];
            var center = origin + new Vector2(sprite.Offset.X, -sprite.Offset.Y) * unit;
            handle.SetTransform(center, -sprite.Rotation);
            DrawSprite(handle, frame, Vector2.Zero, sprite.Scale * unit, intensity);
            handle.SetTransform(Matrix3x2.Identity);
        }
    }

    private void DrawSwarm(DrawingHandleScreen handle, UIBox2i bounds, float unit, float time, float intensity)
    {
        var count = Mild ? 2 : 10;
        var reach = Mild ? 0.13f : 0.39f;
        var travelTime = Mild ? 1.9f : 2.7f;
        for (var i = 0; i < count; i++)
        {
            var progress = (time - 0.16f * i) / travelTime;
            if (progress <= 0 || progress >= 1)
                continue;

            var left = i % 2 == 0;
            var distance = (progress * reach - 0.02f) * bounds.Width;
            var x = left ? bounds.Left + distance : bounds.Right - distance;
            var height = Mild ? 0.3f + i * 0.4f : 0.13f + i * 0.081f;
            var y = bounds.Top + bounds.Height * height + MathF.Sin(i + time * 6f) * unit * 0.24f;
            var state = i % 3 == 0 ? _secondary ?? _primary : _primary;
            if (state == null)
                continue;

            var direction = left ? RsiDirection.East : RsiDirection.West;
            var frames = state.GetFrames(state.RsiDirections == RsiDirectionType.Dir1 ? RsiDirection.South : direction);
            var frame = frames[((int) (time * 9f) + i) % frames.Length];
            var scale = Mild ? 0.32f : 0.42f + i % 3 * 0.11f;
            DrawSprite(handle, frame, new Vector2(x, y), new Vector2(unit * scale),
                intensity * MathF.Min(1f, (1f - progress) * 5f));
        }
    }

    private static void DrawSprite(DrawingHandleScreen handle, Texture texture, Vector2 center, Vector2 size, float opacity)
    {
        handle.DrawTextureRect(texture, UIBox2.FromDimensions(center - size / 2f, size), Color.White.WithAlpha(opacity));
    }

    private void DrawSpeech(DrawingHandleScreen handle, Vector2 anchor, string text, float opacity, bool clown)
    {
        if (_font == null || text.Length == 0)
            return;

        var dimensions = handle.GetDimensions(_font, text, 1f);
        var padding = new Vector2(8, 4);
        var size = dimensions + padding * 2;
        var top = anchor - new Vector2(size.X / 2, size.Y + 5);
        var fill = (clown ? LaughFill : WhisperFill).WithAlpha(opacity);
        var ink = (clown ? LaughInk : WhisperInk).WithAlpha(opacity);
        handle.DrawRect(UIBox2.FromDimensions(top - Vector2.One, size + new Vector2(2)), Color.Black.WithAlpha(opacity));
        handle.DrawRect(UIBox2.FromDimensions(top, size), fill);
        for (var i = 0; i < 5; i++)
        {
            handle.DrawRect(UIBox2.FromDimensions(anchor - new Vector2(5 - i), new Vector2(10 - 2 * i, 1)), fill);
        }
        handle.DrawString(_font, top + padding, text, 1f, ink);
    }
}
