// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Changeling;

public sealed partial class ChangelingAbsoluteEyeSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEyeManager _eyes = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SpriteSystem _sprites = default!;

    private TimeSpan _next;
    private TimeSpan _validUntil;
    private ChangelingAimSnapshot? _snapshot;

    public override void Initialize()
    {
        SubscribeNetworkEvent<ChangelingAimSnapshot>(OnSnapshot);
        SubscribeNetworkEvent<ChangelingStrikeEvent>(OnStrike);
        _overlays.AddOverlay(new AimOverlay(this));
        _overlays.AddOverlay(new SkillOverlay(this));
        SubscribeLocalEvent<ChangelingDiamondComponent, ComponentStartup>(OnDiamond);
        SubscribeLocalEvent<ChangelingDiamondComponent, ComponentShutdown>(OnDiamondRemoved);
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<AimOverlay>();
        _overlays.RemoveOverlay<SkillOverlay>();
        base.Shutdown();
    }

    private void OnSnapshot(ChangelingAimSnapshot snapshot)
    {
        _snapshot = snapshot;
        _validUntil = _timing.CurTime + TimeSpan.FromSeconds(0.35);
    }

    public override void FrameUpdate(float frameTime)
    {
        UpdateFieldEffects();
        var smoke = EntityQueryEnumerator<ChangelingEscapeSmokeComponent, SpriteComponent>();
        while (smoke.MoveNext(out var uid, out var escape, out var sprite))
        {
            var alpha = _player.LocalEntity == escape.Worm && escape.Worm != null ? 0.18f : 1f;
            if (Math.Abs(sprite.Color.A - alpha) > 0.01f)
                _sprites.SetColor((uid, sprite), sprite.Color.WithAlpha(alpha));
        }

        if (_next > _timing.CurTime)
            return;
        _next = _timing.CurTime + TimeSpan.FromSeconds(0.1);
        if (_player.LocalEntity is not { } user || !TryComp<LimbAimComponent>(user, out var aim) || !aim.Aiming ||
            !_hands.TryGetActiveItem(user, out var held) || !HasComp<GunComponent>(held.Value) ||
            !_input.MouseScreenPosition.IsValid)
            return;

        var from = _transform.GetMapCoordinates(user);
        var to = _eyes.PixelToMap(_input.MouseScreenPosition);
        var delta = to.Position - from.Position;
        if (to.MapId == from.MapId && delta.LengthSquared() > 0.01f)
            RaiseNetworkEvent(new ChangelingAimSample(Vector2.Normalize(delta)));
    }

    private sealed class AimOverlay(ChangelingAbsoluteEyeSystem system) : Overlay
    {
        private static readonly Color AimLine = Color.FromHex("#cf5348b8");
        private static readonly Color AimMark = Color.FromHex("#f6a2a8db");

        public override OverlaySpace Space => OverlaySpace.WorldSpace;

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (system._player.LocalEntity is not { } viewer || !system.HasComp<ChangelingAbsoluteEyeComponent>(viewer) ||
                system._timing.CurTime > system._validUntil || system._snapshot is not { } snapshot || snapshot.Map != args.MapId)
                return;
            foreach (var ray in snapshot.Rays)
            {
                var span = ray.End - ray.Start;
                var length = span.Length();
                if (length < 0.25f)
                    continue;

                var direction = span / length;
                var side = new Vector2(-direction.Y, direction.X) * 0.085f;
                var mark = ray.Start + direction * 0.08f;
                args.WorldHandle.DrawLine(mark + side, mark + direction * 0.15f, AimMark);
                args.WorldHandle.DrawLine(mark - side, mark + direction * 0.15f, AimMark);
                for (var offset = 0.28f; offset < length; offset += 0.48f)
                    args.WorldHandle.DrawLine(ray.Start + direction * offset,
                        ray.Start + direction * Math.Min(offset + 0.32f, length), AimLine);
            }
        }
    }
}
