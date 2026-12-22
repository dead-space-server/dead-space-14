// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Lavaland;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Lavaland;

/// <summary>
/// Draws <see cref="LavalandSnowEmergeComponent"/>: the sprite starts all under the snow and comes up out of it,
/// shaking, everything below the ground line cut away (the geist hole's shader). The layers' own shaders come back after.
/// </summary>
public sealed partial class LavalandSnowEmergeSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SpriteTreeSystem _spriteTree = default!;

    private static readonly ProtoId<ShaderPrototype> CutShader = "LavalandGeistHoleCut";

    /// <summary>The ground line, relative to the entity's origin (tiles): its feet, the sprite being a tile tall.</summary>
    private const float Ground = -0.5f;

    private readonly Dictionary<EntityUid, (ShaderInstance Shader, Dictionary<int, ShaderInstance?> Original)> _cuts = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandSnowEmergeComponent, ComponentShutdown>(OnShutdown);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<LavalandSnowEmergeComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var emerge, out var sprite))
        {
            var progress = emerge.Duration <= 0f
                ? 1f
                : Math.Clamp((float) (now - emerge.Start).TotalSeconds / emerge.Duration, 0f, 1f);

            // Fast at first, then the last heave out slows down.
            var depth = (1f - progress) * (1f - progress);
            var offset = new Vector2(MathF.Sin((float) now.TotalSeconds * 40f) * 0.03f * (1f - progress), -depth);
            _sprite.SetOffset((uid, sprite), offset);

            // What part of the one-tile sprite (its bottom at offset.Y - 0.5) is under the ground line.
            ApplyCut(uid, sprite, Math.Clamp(Ground - (offset.Y - 0.5f), 0f, 1f));
            _spriteTree.QueueTreeUpdate((uid, sprite));
        }
    }

    private void ApplyCut(EntityUid uid, SpriteComponent sprite, float cut)
    {
        if (!_cuts.TryGetValue(uid, out var entry))
        {
            entry = (_prototype.Index(CutShader).InstanceUnique(), new Dictionary<int, ShaderInstance?>());
            _cuts[uid] = entry;
        }

        entry.Shader.SetParameter("cut", cut);

        var index = 0;
        foreach (var layer in sprite.AllLayers)
        {
            // Displacement maps only feed another layer's shader and are never drawn themselves.
            if (layer is SpriteComponent.Layer { CopyToShaderParameters: null } drawn && drawn.Shader != entry.Shader)
            {
                entry.Original.TryAdd(index, drawn.Shader);
                sprite.LayerSetShader(index, entry.Shader);
            }

            index++;
        }
    }

    private void OnShutdown(Entity<LavalandSnowEmergeComponent> ent, ref ComponentShutdown args)
    {
        if (!_cuts.Remove(ent.Owner, out var entry) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var index = 0;
        foreach (var layer in sprite.AllLayers)
        {
            if (layer is SpriteComponent.Layer drawn && drawn.Shader == entry.Shader)
                sprite.LayerSetShader(index, entry.Original.GetValueOrDefault(index));

            index++;
        }

        _sprite.SetOffset((ent.Owner, sprite), Vector2.Zero);
    }
}
