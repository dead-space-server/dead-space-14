// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Atmos.Components;
using Content.Shared.DeadSpace.Lavaland.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Lavaland;

/// <summary>
/// Draws the violet plasma fire over whoever burns: the ordinary fire sprite of the mob, tinted, with a violet glow.
/// </summary>
public sealed partial class LavalandPlasmaFireVisualsSystem : EntitySystem
{
    [Dependency] private PointLightSystem _lights = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly Color FireColor = Color.FromHex("#c070ff");
    private const string DefaultRsi = "Mobs/Effects/onfire.rsi";
    private const string DefaultState = "Generic_mob_burning";

    private readonly Dictionary<EntityUid, EntityUid> _lightEntities = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandPlasmaFireComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<LavalandPlasmaFireComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<LavalandPlasmaFireComponent, AfterAutoHandleStateEvent>(OnState);
    }

    private void OnStartup(Entity<LavalandPlasmaFireComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var layer = _sprite.LayerMapReserve((ent, sprite), LavalandPlasmaFireLayers.Fire);
        sprite.LayerSetShader(layer, "unshaded");
        _sprite.LayerSetRsi((ent, sprite), layer, new ResPath(TryComp<FireVisualsComponent>(ent, out var visuals) && visuals.Sprite != null
            ? visuals.Sprite
            : DefaultRsi));
        _sprite.LayerSetColor((ent, sprite), layer, FireColor);
        Update(ent, sprite);
    }

    private void OnState(Entity<LavalandPlasmaFireComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            Update(ent, sprite);
    }

    private void OnShutdown(Entity<LavalandPlasmaFireComponent> ent, ref ComponentShutdown args)
    {
        if (_lightEntities.Remove(ent, out var light))
            QueueDel(light);

        if (TryComp<SpriteComponent>(ent, out var sprite) &&
            _sprite.LayerMapTryGet((ent, sprite), LavalandPlasmaFireLayers.Fire, out var layer, false))
        {
            _sprite.RemoveLayer((ent, sprite), layer);
        }
    }

    private void Update(Entity<LavalandPlasmaFireComponent> ent, SpriteComponent sprite)
    {
        if (!_sprite.LayerMapTryGet((ent, sprite), LavalandPlasmaFireLayers.Fire, out var layer, false))
            return;

        // Big fires take the alternate (standing) flame of the mob, like the ordinary fire does.
        var state = DefaultState;
        if (TryComp<FireVisualsComponent>(ent, out var visuals))
        {
            state = visuals.NormalState ?? DefaultState;
            if (ent.Comp.Stacks > visuals.FireStackAlternateState && !string.IsNullOrEmpty(visuals.AlternateState))
                state = visuals.AlternateState;
        }

        _sprite.LayerSetRsiState((ent, sprite), layer, state);
        _sprite.LayerSetVisible((ent, sprite), layer, ent.Comp.Stacks > 0f);

        if (!_lightEntities.TryGetValue(ent, out var lightUid) || TerminatingOrDeleted(lightUid))
        {
            lightUid = Spawn(null, new EntityCoordinates(ent, default));
            _lightEntities[ent] = lightUid;
        }

        var light = EnsureComp<PointLightComponent>(lightUid);
        _lights.SetColor(lightUid, FireColor, light);
        _lights.SetRadius(lightUid, Math.Clamp(1.5f + 0.3f * ent.Comp.Stacks, 0f, 4f), light);
        _lights.SetEnergy(lightUid, Math.Clamp(1f + 0.5f * ent.Comp.Stacks, 0f, 5f), light);
    }
}

public enum LavalandPlasmaFireLayers : byte
{
    Fire,
}
