// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Mobs.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Containers;
using Robust.Shared.Map;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireAuraSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private PointLightSystem _lights = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    private const float AuraRadius = 2.6f;
    private static readonly Color AuraColor = Color.FromHex("#f08491");
    private readonly Dictionary<EntityUid, EntityUid> _auras = new();
    private readonly HashSet<Entity<VampireCombatComponent>> _nearbyVampires = new();
    private readonly HashSet<EntityUid> _visibleSources = new();
    private readonly List<EntityUid> _expiredSources = new();

    public override void FrameUpdate(float frameTime)
    {
        _visibleSources.Clear();
        if (_player.LocalEntity is { } viewer && !_mobs.IsDead(viewer))
        {
            if (HasComp<VampireCombatComponent>(viewer))
            {
                AddAura(viewer);
            }
            else if (TryComp<VampireThrallIconComponent>(viewer, out var thrall))
            {
                AddThrallAuras(viewer, thrall);
            }
        }

        _expiredSources.Clear();
        foreach (var (source, light) in _auras)
        {
            if (_visibleSources.Contains(source))
                continue;

            if (Exists(light))
                Del(light);
            _expiredSources.Add(source);
        }

        foreach (var source in _expiredSources)
            _auras.Remove(source);
    }

    private void AddThrallAuras(EntityUid viewer, VampireThrallIconComponent thrall)
    {
        var map = _eye.CurrentEye.Position.MapId;
        if (map == MapId.Nullspace || map != Transform(viewer).MapID)
            return;

        _nearbyVampires.Clear();
        var bounds = _eye.GetWorldViewport().Enlarged(AuraRadius);
        _lookup.GetEntitiesIntersecting(map, bounds, _nearbyVampires);
        foreach (var (source, vampire) in _nearbyVampires)
        {
            if (vampire.Elder == thrall.Elder)
                AddAura(source);
        }
    }

    private void AddAura(EntityUid source)
    {
        if (Transform(source).MapID == MapId.Nullspace || _mobs.IsDead(source) || _containers.IsEntityInContainer(source))
            return;

        _visibleSources.Add(source);
        if (_auras.TryGetValue(source, out var light) && Exists(light))
        {
            if (Transform(light).ParentUid == source)
                return;

            Del(light);
        }

        light = SpawnAttachedTo(null, new EntityCoordinates(source, Vector2.Zero));
        var pointLight = EnsureComp<PointLightComponent>(light);
        _lights.SetColor(light, AuraColor, pointLight);
        _lights.SetRadius(light, AuraRadius, pointLight);
        _lights.SetEnergy(light, 2f, pointLight);
        _auras[source] = light;
    }

    public override void Shutdown()
    {
        foreach (var light in _auras.Values)
        {
            if (Exists(light))
                Del(light);
        }
        _auras.Clear();
        base.Shutdown();
    }
}
