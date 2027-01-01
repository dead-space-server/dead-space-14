// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.TheCircle.Echo;
using Content.Shared.DeadSpace.ThermalVision;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.TheCircle.Echo;

/// <summary>Draws those moving behind walls as silhouettes for the wearer of the echo headphones.</summary>
public sealed class EchoHearingOverlay(
    IEntityManager entities,
    IPlayerManager player,
    IGameTiming timing,
    IPrototypeManager prototypes,
    EntityLookupSystem lookup,
    OccluderSystem occluder,
    SpriteSystem sprites,
    SharedTransformSystem transform) : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Silhouette = "EchoSilhouette";
    private static readonly TimeSpan WallCheckInterval = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan ForgetAfter = TimeSpan.FromSeconds(5);

    private readonly Dictionary<EntityUid, Echo> _echoes = new();
    private readonly HashSet<Entity<ThermalVisibleComponent>> _bodies = new();
    private readonly List<float> _hits = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public void Clear()
    {
        foreach (var echo in _echoes.Values)
        {
            echo.Shader.Dispose();
        }

        _echoes.Clear();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return player.LocalEntity is { } local &&
               entities.HasComponent<EchoHearingComponent>(local) &&
               entities.TryGetComponent<EyeComponent>(local, out var eye) &&
               args.Viewport.Eye == eye.Eye;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (player.LocalEntity is not { } local ||
            !entities.TryGetComponent<EchoHearingComponent>(local, out var hearing) ||
            !entities.TryGetComponent<EchoHeadphonesComponent>(hearing.Headphones, out var headphones))
            return;

        var now = timing.RealTime;
        var ears = transform.GetMapCoordinates(local);
        if (ears.MapId != args.MapId)
            return;

        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        _bodies.Clear();
        lookup.GetEntitiesIntersecting(args.MapId, args.WorldBounds.Enlarged(1f), _bodies);
        foreach (var (uid, _) in _bodies)
        {
            if (uid == local ||
                !entities.TryGetComponent<SpriteComponent>(uid, out var sprite) || !sprite.Visible ||
                !entities.TryGetComponent<TransformComponent>(uid, out var xform) || Carried(xform) ||
                entities.TryGetComponent<MobStateComponent>(uid, out var mob) && mob.CurrentState == MobState.Dead)
                continue;

            var position = transform.GetWorldPosition(xform);
            var distance = (position - ears.Position).Length();
            if (distance > headphones.Range)
                continue;

            if (!_echoes.TryGetValue(uid, out var echo))
                _echoes[uid] = echo = new Echo(prototypes.Index(Silhouette).InstanceUnique());

            echo.LastHeard = now;
            if (!Moves(echo, xform, position, headphones, now))
                continue;

            if (now >= echo.NextWallCheck)
            {
                echo.NextWallCheck = now + WallCheckInterval;
                echo.Walls = CountWalls(ears, position, distance);
            }

            // Without a wall in between they are seen anyway.
            if (echo.Walls == 0 || echo.Walls > headphones.MaxWalls)
                continue;

            var (period, shown, detail) = EchoRules.Pulse(headphones, distance, echo.Walls);
            if (echo.PulseStart is not { } start || (now - start).TotalSeconds >= period)
            {
                echo.PulseStart = start = now;
                echo.Position = position;
                echo.Rotation = transform.GetWorldRotation(xform);
            }

            if ((now - start).TotalSeconds > shown)
                continue;

            // A broken echo stays where the pulse caught it until the next one.
            var choppy = echo.Walls >= headphones.ChoppyWalls;
            echo.Shader.SetParameter("tint", hearing.Colors.GetValueOrDefault(entities.GetNetEntity(uid), headphones.DefaultColor));
            echo.Shader.SetParameter("detail", detail);
            sprites.RenderSprite(
                (uid, sprite),
                args.WorldHandle,
                eyeRotation,
                choppy ? echo.Rotation : transform.GetWorldRotation(xform),
                choppy ? echo.Position : position,
                echo.Shaders);
        }

        foreach (var (uid, echo) in _echoes)
        {
            if (now - echo.LastHeard < ForgetAfter)
                continue;

            echo.Shader.Dispose();
            _echoes.Remove(uid);
        }
    }

    /// <summary>Steps are counted against the floor, so that a flying shuttle does not give away those who sit in it.</summary>
    private bool Moves(Echo echo, TransformComponent xform, Vector2 position, EchoHeadphonesComponent headphones, TimeSpan now)
    {
        var floor = xform.GridUid ?? xform.ParentUid;
        var step = Vector2.Transform(position, transform.GetInvWorldMatrix(floor));
        if (echo.Floor != floor)
        {
            echo.Floor = floor;
            echo.Step = step;
        }
        else if ((step - echo.Step).Length() >= headphones.MinStep)
        {
            echo.Step = step;
            echo.LastStep = now;
        }

        return echo.LastStep is { } last && (now - last).TotalSeconds <= headphones.StepMemory;
    }

    private int CountWalls(MapCoordinates ears, Vector2 position, float distance)
    {
        if (distance < 0.1f)
            return 0;

        _hits.Clear();
        var ray = new Ray(ears.Position, (position - ears.Position) / distance);
        foreach (var hit in occluder.IntersectRayWithPredicate(ears.MapId, ray, distance, 0, static (_, _) => false, false))
        {
            _hits.Add(hit.Distance);
        }

        return EchoRules.CountWalls(_hits);
    }

    /// <summary>Bodies inside someone's inventory are not heard apart from them.</summary>
    private bool Carried(TransformComponent xform)
    {
        var parent = xform.ParentUid;
        while (parent.IsValid() && !entities.HasComponent<MapGridComponent>(parent))
        {
            if (entities.HasComponent<InventoryComponent>(parent))
                return true;

            parent = entities.GetComponent<TransformComponent>(parent).ParentUid;
        }

        return false;
    }

    private sealed class Echo(ShaderInstance shader)
    {
        public readonly ShaderInstance Shader = shader;
        public readonly SpriteComponent.PostShaderEntry[] Shaders = [new("echo", shader)];
        public TimeSpan LastHeard;
        public TimeSpan NextWallCheck;
        public TimeSpan? LastStep;
        public EntityUid Floor;
        public Vector2 Step;
        public TimeSpan? PulseStart;
        public int Walls;
        public Vector2 Position;
        public Angle Rotation;
    }
}
