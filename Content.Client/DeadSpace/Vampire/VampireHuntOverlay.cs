// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Vampire;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Vampire;

public sealed class VampireHuntOverlay : Overlay
{
    private readonly IEntityManager _entities;
    private readonly IPlayerManager _player;
    private readonly IGameTiming _timing;
    private readonly SharedTransformSystem _transform;
    private readonly SpriteSystem _sprites;
    private static readonly ResPath TrailPath = new("/Textures/_DeadSpace/Vampire/blood_trail.rsi");
    private static readonly SpriteSpecifier.Rsi Trail = new(TrailPath, "mist");
    private static readonly SpriteSpecifier.Rsi AlternateTrail = new(TrailPath, "mist_alt");
    private readonly Vector2[] _point = new Vector2[3];

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public VampireHuntOverlay(IEntityManager entities, IPlayerManager player, IGameTiming timing,
        SharedTransformSystem transform, SpriteSystem sprites)
    {
        _entities = entities;
        _player = player;
        _timing = timing;
        _transform = transform;
        _sprites = sprites;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args) =>
        _player.LocalEntity is { } local &&
        _entities.HasComponent<VampireHuntComponent>(local) &&
        _entities.TryGetComponent<EyeComponent>(local, out var eye) && args.Viewport.Eye == eye.Eye;

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } local || !_entities.TryGetComponent<VampireHuntComponent>(local, out var hunt) ||
            !_entities.TryGetComponent<TransformComponent>(local, out var xform) ||
            !_entities.TryGetEntity(hunt.Map, out var map) || xform.MapUid != map)
            return;

        var handle = args.WorldHandle;
        var rotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var pulse = 0.65f + 0.35f * MathF.Pow(MathF.Sin((float) _timing.RealTime.TotalSeconds * 5), 4);
        var red = Color.FromHex("#ff6451").WithAlpha(pulse);

        for (var i = 0; i < hunt.Trails.Count; i++)
        {
            var position = hunt.Trails[i];
            if (!args.WorldBounds.Contains(position))
                continue;

            var fading = 0.32f + 0.60f * (i + 1f) / hunt.Trails.Count;
            var box = Box2.UnitCentered.Translated(position);
            handle.DrawTextureRect(_sprites.Frame0(i % 2 == 0 ? Trail : AlternateTrail), box, Color.White.WithAlpha(fading));
        }

        foreach (var (target, lastPosition) in hunt.Hearts)
        {
            var position = lastPosition;
            if (_entities.TryGetEntity(target, out var uid) &&
                _entities.TryGetComponent<TransformComponent>(uid, out var targetXform) && targetXform.MapUid == map)
                position = _transform.GetWorldPosition(targetXform);

            var heart = position + rotation.RotateVec(new Vector2(0, 0.16f));
            var right = rotation.RotateVec(new Vector2(0.06f, 0));
            var up = rotation.RotateVec(new Vector2(0, 0.10f));
            handle.DrawCircle(heart, 0.23f * pulse, red.WithAlpha(0.26f));
            handle.DrawCircle(heart - right, 0.07f, red);
            handle.DrawCircle(heart + right, 0.07f, red);
            _point[0] = heart - right * 2;
            _point[1] = heart + right * 2;
            _point[2] = heart - up;
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _point, red);
        }
    }
}
