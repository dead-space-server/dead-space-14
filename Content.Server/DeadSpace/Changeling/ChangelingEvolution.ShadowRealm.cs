// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Mobs.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingShadowExposureComponent : Component
{
    public Dictionary<Vector2i, float> OriginalLight = [];
}

public sealed partial class ChangelingEvolutionSystem
{
    private const int RealmRadius = SharedChangelingShadowSystem.RealmRadius;

    private bool SummonShadowRealm(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        var transform = Transform(ent);
        var at = transform.Coordinates;
        var sources = _shade.Lights<PointLightComponent>(_transform.GetMapCoordinates(ent), RealmRadius);
        if ((transform.GridUid ?? transform.MapUid) is not { } anchor ||
            !_shade.RealmLight(at, sources).Shadow)
            return PowerHint(ent, "changeling-need-dark");
        if (!CanUseUltimate(ent, genome, 30))
            return false;

        var center = _transform.WithEntityId(at, anchor).Position;
        var origin = center.Floored();
        var light = new Dictionary<Vector2i, float>();
        for (var x = -RealmRadius; x <= RealmRadius; x++)
        for (var y = -RealmRadius; y <= RealmRadius; y++)
        {
            var tile = origin + new Vector2i(x, y);
            var point = TileCenter(anchor, tile);
            if (Vector2.DistanceSquared(center, point.Position) > RealmRadius * RealmRadius ||
                !_interaction.InRangeUnobstructed(ent.Owner, point, RealmRadius))
                continue;

            var reading = _shade.RealmLight(point, sources);
            if (reading.Shadow)
                light.Add(tile, reading.Intensity);
        }

        ClearShadow(ent);
        SpawnAtPosition("ChangelingShadowRealmVisual", at);
        var caught = new HashSet<EntityUid>();
        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(_transform.GetMapCoordinates(ent), RealmRadius))
        {
            var uid = target.Owner;
            if (uid == ent.Owner || _mobs.IsDead(uid) || HasComp<ChangelingShadowBoundComponent>(uid) ||
                _containers.IsEntityInContainer(uid) || !_interaction.InRangeUnobstructed(ent.Owner, uid, RealmRadius))
                continue;

            var position = Transform(uid).Coordinates;
            if (!_shade.RealmLight(position, sources).Shadow)
                continue;

            // At the rim a character can stand inside the shadow while the tile centre lies just outside.
            var cell = _transform.WithEntityId(position, anchor).Position.Floored();
            if (!light.ContainsKey(cell))
                light.Add(cell, _shade.RealmLight(TileCenter(anchor, cell), sources).Intensity);
            caught.Add(uid);
        }

        if (caught.Count > 0)
        {
            var shadow = EnsureComp<ChangelingShadowComponent>(ent);
            shadow.RealmTargets = caught;
            foreach (var victim in caught)
            {
                var bound = EnsureComp<ChangelingShadowBoundComponent>(victim);
                bound.Anchor = anchor;
                bound.Tiles = new HashSet<Vector2i>(light.Keys);
                Dirty(victim, bound);
                EnsureComp<ChangelingShadowExposureComponent>(victim).OriginalLight = light;
                SpawnAtPosition(ShadowTell, Transform(victim).Coordinates);
                _popup.PopupEntity(Loc.GetString("changeling-realm-trapped"), victim, victim);
            }
        }

        SpendUltimate(ent, genome, 30);
        return true;
    }

    private static EntityCoordinates TileCenter(EntityUid anchor, Vector2i tile) =>
        new(anchor, tile.X + 0.5f, tile.Y + 0.5f);

    private (bool Shadow, float Intensity) RealmLight(EntityCoordinates at)
        => _shade.RealmLight<PointLightComponent>(at);

    private void UpdateShadowBindings()
    {
        var trapped = EntityQueryEnumerator<ChangelingShadowBoundComponent, ChangelingShadowExposureComponent>();
        while (trapped.MoveNext(out var victim, out var bound, out var exposure))
        {
            if (Exists(bound.Anchor) && !_mobs.IsDead(victim))
            {
                // Compare the same spot before and after the cast. Walking closer to an existing lamp
                // or switching the original lights off does not count as additional illumination.
                var cell = _transform.WithEntityId(Transform(victim).Coordinates, bound.Anchor).Position.Floored();
                if (exposure.OriginalLight.TryGetValue(cell, out var initial) &&
                    RealmLight(TileCenter(bound.Anchor, cell)).Intensity <= initial + 0.01f)
                    continue;

                _popup.PopupEntity(Loc.GetString("changeling-realm-released"), victim, victim);
            }
            RemComp<ChangelingShadowBoundComponent>(victim);
            RemComp<ChangelingShadowExposureComponent>(victim);
        }
    }
}
