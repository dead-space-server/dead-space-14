// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Wizard.Runes;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.DeadSpace.Wizard.Runes;

public sealed partial class RuneTimeStopVisualSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<EntityUid, Color> _gray = new();
    private readonly HashSet<EntityUid> _inside = new();
    private readonly HashSet<EntityUid> _found = new();
    private RuneTimeStopFloorOverlay? _floor;
    private RuneTimeStopDomeOverlay? _dome;

    public override void Initialize()
    {
        base.Initialize();
        _floor = new RuneTimeStopFloorOverlay(EntityManager, _timing);
        _dome = new RuneTimeStopDomeOverlay(EntityManager, _timing);
        _overlays.AddOverlay(_floor);
        _overlays.AddOverlay(_dome);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        if (_floor != null)
            _overlays.RemoveOverlay(_floor);
        if (_dome != null)
            _overlays.RemoveOverlay(_dome);
        RestoreAll();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _inside.Clear();
        var now = _timing.CurTime;
        var fields = EntityQueryEnumerator<RuneTimeStopCircleComponent, TransformComponent>();
        while (fields.MoveNext(out var uid, out var circle, out var xform))
        {
            var wave = circle.WaveRadius(now);
            if (wave <= 0.05f)
                continue;

            var center = _transform.GetWorldPosition(xform);
            _found.Clear();
            _lookup.GetEntitiesInRange(xform.MapID, center, wave, _found);
            foreach (var inside in _found)
            {
                if (inside == uid || BelongsTo(inside, circle.Caster))
                    continue;

                _inside.Add(inside);
            }
        }

        foreach (var (uid, color) in _gray)
        {
            if (_inside.Contains(uid))
                continue;

            if (!TerminatingOrDeleted(uid) && TryComp<SpriteComponent>(uid, out var sprite))
                _sprite.SetColor((uid, sprite), color);
        }

        var gone = new List<EntityUid>();
        foreach (var uid in _gray.Keys)
        {
            if (!_inside.Contains(uid))
                gone.Add(uid);
        }

        foreach (var uid in gone)
            _gray.Remove(uid);

        foreach (var uid in _inside)
        {
            if (_gray.ContainsKey(uid) || !TryComp<SpriteComponent>(uid, out var sprite))
                continue;

            var color = sprite.Color;
            _gray[uid] = color;
            var gray = (color.R + color.G + color.B) / 3f * 0.55f;
            _sprite.SetColor((uid, sprite), new Color(gray, gray, gray + 0.02f, color.A * 0.72f));
        }
    }

    private void RestoreAll()
    {
        foreach (var (uid, color) in _gray)
        {
            if (!TerminatingOrDeleted(uid) && TryComp<SpriteComponent>(uid, out var sprite))
                _sprite.SetColor((uid, sprite), color);
        }

        _gray.Clear();
    }

    private bool BelongsTo(EntityUid uid, EntityUid owner)
    {
        if (!owner.IsValid())
            return false;

        var current = uid;
        while (current.IsValid())
        {
            if (current == owner)
                return true;

            if (!TryComp(current, out TransformComponent? xform))
                return false;

            if (xform.GridUid == current || xform.MapUid == current)
                return false;

            current = xform.ParentUid;
        }

        return false;
    }
}

public sealed class RuneTimeStopFloorOverlay : Overlay
{
    private readonly IEntityManager _entities;
    private readonly IGameTiming _timing;
    private readonly SharedTransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public RuneTimeStopFloorOverlay(IEntityManager entities, IGameTiming timing)
    {
        _entities = entities;
        _timing = timing;
        _transform = entities.System<SharedTransformSystem>();
        ZIndex = (int) DrawDepth.FloorTiles;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var now = _timing.CurTime;
        var query = _entities.EntityQueryEnumerator<RuneTimeStopCircleComponent, TransformComponent>();
        while (query.MoveNext(out _, out var circle, out var xform))
        {
            var wave = circle.WaveRadius(now);
            if (xform.MapID != args.MapId || wave <= 0.05f)
                continue;

            var center = _transform.GetWorldPosition(xform);
            var time = (float) now.TotalSeconds;
            handle.DrawCircle(center, wave, new Color(0.55f, 0.56f, 0.62f, 0.16f));
            DrawClocks(handle, center, wave, time);
        }
    }

    private static void DrawClocks(DrawingHandleWorld handle, Vector2 center, float radius, float time)
    {
        var reach = (int) MathF.Ceiling(radius);
        var ox = (int) MathF.Floor(center.X);
        var oy = (int) MathF.Floor(center.Y);
        var gold = Color.FromHex("#f0d78a");
        var ink = Color.FromHex("#fff6d2");
        for (var x = -reach; x <= reach; x++)
        for (var y = -reach; y <= reach; y++)
        {
            var h = Hash(ox + x, oy + y);
            if (h % 5 == 0)
                continue;

            var jitter = new Vector2(((h >> 3) & 7) - 3, ((h >> 6) & 7) - 3) * 0.04f;
            var at = new Vector2(ox + x + 0.5f, oy + y + 0.5f) + jitter;
            if ((at - center).Length() > radius - 0.45f)
                continue;

            DrawClock(handle, at, 0.15f + (h % 8) * 0.028f, h, time, gold, ink);
        }
    }

    private static void DrawClock(DrawingHandleWorld handle, Vector2 at, float size, int seed, float time, Color gold, Color ink)
    {
        handle.DrawCircle(at, size * 1.35f, gold.WithAlpha(0.07f));
        var previous = at + Warped(0f, size, seed, time);
        const int steps = 28;
        for (var i = 1; i <= steps; i++)
        {
            var next = at + Warped(i * MathF.Tau / steps, size, seed, time);
            handle.DrawLine(previous, next, gold.WithAlpha(0.72f));
            previous = next;
        }

        var ticks = 8 + seed % 5;
        for (var i = 0; i < ticks; i++)
        {
            var angle = i * MathF.Tau / ticks;
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            handle.DrawLine(at + dir * size * 0.7f, at + dir * size * 0.92f, ink.WithAlpha(i % 3 == 0 ? 0.7f : 0.32f));
        }

        var hour = (seed % 360) * MathF.PI / 180f;
        var minute = ((seed / 13) % 360) * MathF.PI / 180f;
        handle.DrawLine(at, at + new Vector2(MathF.Cos(hour), MathF.Sin(hour)) * size * 0.42f, ink.WithAlpha(0.9f));
        handle.DrawLine(at, at + new Vector2(MathF.Cos(minute), MathF.Sin(minute)) * size * 0.68f, gold.WithAlpha(0.95f));
    }

    private static int Hash(int x, int y)
    {
        unchecked
        {
            var n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return n & 0x7fffffff;
        }
    }

    private static Vector2 Warped(float angle, float radius, int seed, float time)
    {
        var spin = seed * 0.017f;
        var scale = 1f
            + 0.08f * MathF.Sin(angle * 3f + spin + time * 1.4f)
            + 0.04f * MathF.Sin(angle * 7f - time * 0.9f + spin);
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius * scale;
    }
}

public sealed class RuneTimeStopDomeOverlay : Overlay
{
    private readonly IEntityManager _entities;
    private readonly IGameTiming _timing;
    private readonly SharedTransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public RuneTimeStopDomeOverlay(IEntityManager entities, IGameTiming timing)
    {
        _entities = entities;
        _timing = timing;
        _transform = entities.System<SharedTransformSystem>();
        ZIndex = (int) DrawDepth.FloorTiles;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var now = _timing.CurTime;
        var query = _entities.EntityQueryEnumerator<RuneTimeStopCircleComponent, TransformComponent>();
        while (query.MoveNext(out _, out var circle, out var xform))
        {
            var wave = circle.WaveRadius(now);
            if (xform.MapID != args.MapId || wave <= 0.05f)
                continue;

            var center = _transform.GetWorldPosition(xform);
            DrawDome(handle, center, wave, (float) now.TotalSeconds);
        }
    }

    private static void DrawDome(DrawingHandleWorld handle, Vector2 center, float radius, float time)
    {
        var glass = Color.FromHex("#fff4cf");
        handle.DrawCircle(center, radius * 0.98f, glass.WithAlpha(0.045f));
        handle.DrawCircle(center, radius * 0.72f, glass.WithAlpha(0.03f));
        Haze(handle, center, radius + 0.18f, 0.12f, time, glass.WithAlpha(0.1f));
        Haze(handle, center, radius + 0.04f, 0.08f, time * 1.3f, glass.WithAlpha(0.22f));
        Haze(handle, center, radius - 0.06f, 0.06f, time * 0.8f, Color.White.WithAlpha(0.55f));
        Haze(handle, center, radius - 0.16f, 0.045f, time * 1.7f, glass.WithAlpha(0.28f));
    }

    private static void Haze(DrawingHandleWorld handle, Vector2 center, float radius, float warp, float time, Color color)
    {
        const int steps = 96;
        var previous = center + HazePoint(0f, radius, warp, time);
        for (var i = 1; i <= steps; i++)
        {
            var next = center + HazePoint(i * MathF.Tau / steps, radius, warp, time);
            handle.DrawLine(previous, next, color);
            previous = next;
        }
    }

    private static Vector2 HazePoint(float angle, float radius, float warp, float time)
    {
        var scale = 1f
            + warp * MathF.Sin(angle * 4f + time * 1.6f)
            + warp * 0.45f * MathF.Sin(angle * 9f - time * 1.15f + 1.2f)
            + warp * 0.25f * MathF.Sin(angle * 2f + time * 0.7f);
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius * scale;
    }
}
