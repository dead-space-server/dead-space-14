// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Psychiatry;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map.Components;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Psychiatry;

public sealed partial class PsychiatryClientSystem
{
    private sealed partial class PursuitOverlay : Overlay
    {
        private readonly List<RSI.State> _layers = new();

        public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

        public PursuitOverlay(PsychiatryClientSystem owner, EntityUid subject, Entity<MapGridComponent> grid,
            PsychiatryScarePrototype threat)
        {
            _owner = owner;
            Subject = subject;
            Grid = grid;
            _threat = threat;
            ZIndex = (int) Content.Shared.DrawDepth.DrawDepth.Overdoors;
            var cache = IoCManager.Resolve<IResourceCache>();
            Load(threat.Sprite);
            foreach (var layer in threat.Layers)
                Load(layer);

            void Load(SpriteSpecifier spec)
            {
                if (spec is SpriteSpecifier.Rsi rsi &&
                    cache.TryGetResource<RSIResource>("/Textures/" + rsi.RsiPath.ToString().TrimStart('/'), out var file) &&
                    file.RSI.TryGetState(rsi.RsiState, out var state))
                    _layers.Add(state);
            }
        }

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (_owner._player.LocalEntity != Subject || !_owner.TryComp<EyeComponent>(Subject, out var eye) ||
                eye.Eye != args.Viewport.Eye || !_owner.EntityManager.EntityExists(Grid.Owner))
                return;

            var handle = args.WorldHandle;
            var rotation = _owner._xform.GetWorldRotation(Grid.Owner);
            handle.SetTransform(Matrix3x2.Identity);
            handle.UseShader(null);
            if (!Visible || _layers.Count == 0)
                return;

            var facing = Target - _position;
            var direction = Math.Abs(facing.X) > Math.Abs(facing.Y)
                ? (facing.X > 0 ? RsiDirection.East : RsiDirection.West)
                : (facing.Y > 0 ? RsiDirection.North : RsiDirection.South);
            var toward = facing.LengthSquared() < 0.0001f ? Vector2.UnitX : Vector2.Normalize(facing);
            var step = MathF.Sin(_stride * 6.4f);
            var progress = 1f - _strike / StrikeDuration;
            var hit = MathF.Sin(MathF.PI * MathF.Sqrt(progress));
            var windup = _windup > 0f ? MathF.Sin(MathF.PI * _windup / MeleeWindup) : 0f;
            var reach = _threat.Ranged ? -0.07f * hit : 0.15f * hit - 0.04f * windup;
            var pos = World(_position + toward * reach + new Vector2(0f, Math.Abs(step) * 0.036f));
            var opacity = Math.Clamp(Math.Min(_age, _threat.Duration - _age) * 5f, 0f, 1f);
            var tint = Color.White.WithAlpha(opacity);
            var size = new Vector2(1f, 1f);
            for (var i = 0; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                var frames = layer.GetFrames(layer.RsiDirections == RsiDirectionType.Dir1 ? RsiDirection.South : direction);
                var texture = frames[(int) (_age * 7f) % frames.Length];
                var angle = rotation;
                if (i == _layers.Count - 1 && !_threat.Ranged)
                    angle += Angle.FromDegrees((32f * windup - 52f * hit) * (facing.X < 0f ? -1 : 1));
                handle.DrawTextureRect(texture, new Box2Rotated(Box2.CenteredAround(pos, size), angle, pos), tint);
            }
        }
    }
}
