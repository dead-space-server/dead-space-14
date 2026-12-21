// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Mobs;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticSampleSourceComponent : Component
{
    [DataField(required: true)] public EntProtoId Product;
    public bool Harvested;
}

public sealed partial class GeneticsSystem
{
    [Dependency] private SharedMapSystem _terrain = default!;
    [Dependency] private ITileDefinitionManager _floors = default!;

    private void InitializeAdaptations()
        => SubscribeLocalEvent<GeneticSampleSourceComponent, MobStateChangedEvent>(OnSampleDeath);

    private void OnSampleDeath(Entity<GeneticSampleSourceComponent> ent, ref MobStateChangedEvent args)
    {
        if (ent.Comp.Harvested || args.NewMobState != MobState.Dead || HasComp<ActorComponent>(ent) ||
            _cranialMind.TryGetMind(ent.Owner, out _, out _))
            return;

        ent.Comp.Harvested = true;
        SpawnAtPosition(ent.Comp.Product, Transform(ent).Coordinates);
    }

    private void UpdateTerrain(EntityUid patient, GenomeComponent genome, TimeSpan now)
    {
        var camouflage = genome.Phenotypes.Contains("GeneticsChameleon");
        var mimic = genome.Phenotypes.Contains("GeneticsBasaltSkin");
        var dash = genome.Phenotypes.Contains("GeneticsHiveSprint");
        if (!camouflage && !mimic && !dash && genome.LastPosition == null)
            return;

        var here = _transform.GetMapCoordinates(patient);
        var moving = genome.LastPosition is { } last &&
            (last.MapId != here.MapId || (last.Position - here.Position).LengthSquared() > 0.02f);
        if (dash && moving && !genome.WasMoving && now >= genome.DashReady)
        {
            genome.DashUntil = now + TimeSpan.FromSeconds(2);
            genome.DashReady = now + TimeSpan.FromSeconds(12);
        }
        genome.WasMoving = moving;
        genome.LastPosition = camouflage || mimic || dash ? here : null;
        var dashing = dash && moving && genome.DashUntil > now;
        var stone = false;
        Color? tone = null;
        if ((camouflage || mimic) && !moving && _terrain.TryFindGridAt(here, out var gridUid, out var grid) &&
            _terrain.TryGetTileRef(gridUid, grid, _terrain.TileIndicesFor(gridUid, grid, here), out var tile) && !tile.Tile.IsEmpty)
        {
            var id = _floors[tile.Tile.TypeId].ID;
            bool Is(string term) => id.Contains(term, StringComparison.OrdinalIgnoreCase);
            stone = Is("rock") || Is("basalt") || Is("asteroid") || Is("stone") || Is("chromite");
            if (camouflage || stone)
                tone = Color.FromHex(stone ? "#71656088" : Is("grass") ? "#6B874E88" :
                    Is("wood") ? "#A5846988" : Is("snow") ? "#C7D3D688" : "#74788388");
        }

        if (genome.Dashing == dashing && genome.OnStone == stone && genome.TerrainColor == tone)
            return;

        genome.Dashing = dashing;
        genome.OnStone = stone;
        genome.TerrainColor = tone;
        Recompute(patient, genome);
    }
}
