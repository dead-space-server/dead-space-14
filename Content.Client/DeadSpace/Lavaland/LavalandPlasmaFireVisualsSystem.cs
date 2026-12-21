// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Atmos.Components;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.DeadSpace.Lavaland.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Lavaland;

/// <summary>
/// Draws the plasma fire over whoever burns: the ordinary fire sprite of the mob, recoloured by the shader of its
/// <see cref="LavalandPlasmaFirePrototype"/>, with a glow.
/// </summary>
public sealed partial class LavalandPlasmaFireVisualsSystem : EntitySystem
{
    [Dependency] private PointLightSystem _lights = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IPrototypeManager _proto = default!;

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

        var proto = _proto.Index(ent.Comp.Fire);
        var layer = _sprite.LayerMapReserve((ent, sprite), LavalandPlasmaFireLayers.Fire);
        sprite.LayerSetShader(layer, proto.Shader ?? "unshaded");
        _sprite.LayerSetRsi((ent, sprite), layer, TryComp<FireVisualsComponent>(ent, out var visuals) && visuals.Sprite != null
            ? new(visuals.Sprite)
            : proto.Rsi);
        _sprite.LayerSetColor((ent, sprite), layer, proto.Color);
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

        var proto = _proto.Index(ent.Comp.Fire);

        // Big fires take the alternate (standing) flame of the mob, like the ordinary fire does.
        var state = proto.State;
        if (TryComp<FireVisualsComponent>(ent, out var visuals))
        {
            state = visuals.NormalState ?? proto.State;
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
        _lights.SetColor(lightUid, proto.LightColor, light);
        _lights.SetRadius(lightUid, Math.Clamp(proto.LightRadius + proto.LightRadiusPerStack * ent.Comp.Stacks, 0f, proto.LightMaxRadius), light);
        _lights.SetEnergy(lightUid, Math.Clamp(proto.LightEnergy + proto.LightEnergyPerStack * ent.Comp.Stacks, 0f, proto.LightMaxEnergy), light);
    }
}

public enum LavalandPlasmaFireLayers : byte
{
    Fire,
}
