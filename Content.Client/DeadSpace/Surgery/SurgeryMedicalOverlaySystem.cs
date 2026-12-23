// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Hands.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Timing;
using static Content.Shared.DeadSpace.Surgery.SurgerySanitationViewComponent;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryMedicalOverlaySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SurgeryClientSystem _surgery = default!;

    private MedicalOverlay _overlay = default!;
    private VectorFont _font = default!;
    private int _lastLevel = -1;
    private string _label = string.Empty;

    public override void Initialize()
    {
        base.Initialize();
        _font = new VectorFont(_cache.GetResource<FontResource>("/Fonts/Bedstead/Bedstead.otf"), 11);
        _overlays.AddOverlay(_overlay = new MedicalOverlay(this));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay(_overlay);
        base.Shutdown();
    }

    private sealed class MedicalOverlay(SurgeryMedicalOverlaySystem system) : Overlay
    {
        public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities | OverlaySpace.WorldSpaceBelowFOV | OverlaySpace.ScreenSpace;

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (args.Space == OverlaySpace.WorldSpaceBelowFOV)
            {
                system.DrawHoses(args);
                system._surgery.DrawObserved(args);
            }
            else
                system.DrawSanitation(args);
            if (args.Space == OverlaySpace.ScreenSpace)
                system.DrawVision(args);
        }
    }

    internal static UIBox2? ObscuredHalf(UIBox2 bounds, SurgeryEye remaining) => remaining switch
    {
        SurgeryEye.Right => new UIBox2(bounds.Left, bounds.Top, bounds.Center.X, bounds.Bottom),
        SurgeryEye.Left => new UIBox2(bounds.Center.X, bounds.Top, bounds.Right, bounds.Bottom),
        _ => null,
    };

    private void DrawVision(in OverlayDrawArgs args)
    {
        if (_players.LocalEntity is not { } player || !TryComp<LimbBodyComponent>(player, out var body)
            || body.EyesGone != 1 || !TryComp<EyeComponent>(player, out var eye) || args.Viewport.Eye != eye.Eye)
            return;

        var remaining = SurgeryEyesComponent.Remaining(body, CompOrNull<SurgeryEyesComponent>(player));
        if (ObscuredHalf(args.ViewportBounds, remaining) is { } obscured)
            args.ScreenHandle.DrawRect(obscured, Color.Black);
    }

    private void DrawSanitation(in OverlayDrawArgs args)
    {
        if (!TryComp<SurgerySanitationViewComponent>(_players.LocalEntity, out var view)
            || view.Levels.Length != Width * Width || view.Grid is not { } grid
            || !TryComp(grid, out TransformComponent? transform) || transform.MapID != args.MapId)
            return;

        var center = Vector2.Transform(view.Position, _transform.GetWorldMatrix(grid));
        if (args.Space == OverlaySpace.ScreenSpace)
        {
            if (_lastLevel != view.Total)
            {
                _lastLevel = view.Total;
                _label = Loc.GetString("surgery-sanitation-total", ("level", view.Total));
            }

            var handle = args.ScreenHandle;
            var size = handle.GetDimensions(_font, _label, 1f);
            var screen = _eye.WorldToScreen(center);
            var offset = Vector2.Distance(screen, _eye.WorldToScreen(center + Vector2.UnitY));
            var position = screen - new Vector2(size.X * 0.5f, MathF.Max(64f, offset * 0.8f) + size.Y);
            handle.DrawRect(new UIBox2(position - new Vector2(5, 2), position + size + new Vector2(5, 2)), SurgeryHint.Back);
            handle.DrawString(_font, position, _label, Tint(view.Total));
            return;
        }

        var angle = _transform.GetWorldRotation(grid);
        for (var y = -Radius; y <= Radius; y++)
        for (var x = -Radius; x <= Radius; x++)
        {
            var level = view.Levels[Center + y * Width + x];
            if (level == byte.MaxValue)
                continue;

            var tile = center + angle.RotateVec(new Vector2(x, y));
            var area = Box2.CenteredAround(tile, new Vector2(0.98f));
            var color = Tint(level).WithAlpha(0.09f + level * 0.004f);
            args.WorldHandle.DrawRect(new Box2Rotated(area, angle, tile), color);
        }
    }

    private static Color Tint(byte level) => level < 50
        ? new Color(0.42f + level * 0.011f, 0.88f, 0.72f - level * 0.007f)
        : new Color(0.97f, 0.88f - (level - 50) * 0.011f, 0.37f);

    private void DrawHoses(in OverlayDrawArgs args)
    {
        if (_surgery.IsZoomed)
            return;

        var hoses = EntityQueryEnumerator<SurgerySupportHoseComponent, TransformComponent>();
        while (hoses.MoveNext(out var uid, out var hose, out var source))
        {
            if (source.MapID != args.MapId || !TryComp(hose.Target, out TransformComponent? target)
                || target.MapID != args.MapId)
                continue;

            var (socket, anchor, color) = hose.Organ switch
            {
                LimbOrganMask.Lungs => (new Vector2(10, 3), new Vector2(0, 8), new Color(136, 158, 163)),
                LimbOrganMask.Heart => (new Vector2(-5, -4), new Vector2(-5, 1), new Color(150, 79, 74)),
                _ => (new Vector2(10, -2), new Vector2(5, 1), new Color(88, 130, 144)),
            };
            if (hose.Portable)
                socket = new Vector2(4, -3);
            var start = _transform.GetWorldPosition(uid) + _transform.GetWorldRotation(uid).RotateVec(socket / 32f);
            var hand = hose.Hand switch
            {
                HandLocation.Left => 6,
                HandLocation.Right => -6,
                _ => 0,
            };
            var end = _surgery.ToWorld(hose.Target, (hose.Connected ? anchor : new Vector2(hand, -3)) / 32f);
            if (Vector2.DistanceSquared(start, end) > 16f)
                continue;

            var pulse = (int) (_timing.CurTime.TotalSeconds * 10) % 12;
            var flow = hose.Connected && hose.Organ != LimbOrganMask.Lungs;
            if (flow)
                color = new Color(119, 53, 61);
            var previous = start;
            var shadow = new Vector2(0, 1f / 32f);
            for (var i = 1; i <= 12; i++)
            {
                var t = i / 12f;
                var point = Vector2.Lerp(start, end, t) - new Vector2(0, 0.9f * t * (1f - t));
                args.WorldHandle.DrawLine(previous - shadow, point - shadow, Color.Black.WithAlpha(0.65f));
                var segment = flow && (i - 1 - pulse + 12) % 12 < 3 ? new Color(180, 81, 81) : color;
                args.WorldHandle.DrawLine(previous, point, segment);
                previous = point;
            }
        }
    }
}
