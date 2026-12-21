// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Botany.Components;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Traits.Components;
using Content.Shared.DeadSpace.Genetics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.Botany.Systems;

public sealed partial class BotanySystem
{
    [Dependency] private SharedPointLightSystem _fruitLights = default!;

    private void ApplyFruitLight(EntityUid fruit, GeneticCropComponent crop)
    {
        Color? tint = crop.Has(21) && crop.Generation >= 3 ? new Color(255, 207, 86) :
            crop.Has(23) ? new Color(158, 130, 255) :
            crop.Has(7) ? new Color(145, 229, 190) : null;
        if (tint == null || _fruitLights.TryGetLight(fruit, out _))
            return;

        var light = _fruitLights.EnsureLight(fruit);
        _fruitLights.SetCastShadows(fruit, false, light);
        _fruitLights.SetRadius(fruit, 2f, light);
        _fruitLights.SetEnergy(fruit, 0.75f, light);
        _fruitLights.SetColor(fruit, tint.Value, light);
    }

    private void ShowLine(EntityUid? snapshot, ref Content.Shared.Examine.ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !TryComp<GeneticCropComponent>(snapshot, out var crop))
            return;

        args.PushText(Loc.GetString("crop-generation", ("number", crop.Generation)));
        args.PushText(Loc.GetString("genetics-crop-label", ("line", Loc.GetString($"genetics-crop-{crop.Line}"))));
        if (crop.Secondary > 0)
            args.PushText(Loc.GetString($"genetics-crop-{crop.Secondary}"));
    }

    public const int GeneticLineCount = CropSurvey.Count;

    public CropSurvey InspectSeed(EntityUid packet, SeedComponent seed)
    {
        var donor = CompOrNull<PlantDonorComponent>(packet)?.Line ?? CropSurvey.Native(seed.PlantProtoId.Id);
        return Survey(seed.PlantData, seed.PlantProtoId, donor);
    }

    public CropSurvey Survey(EntityUid? snapshot, EntProtoId? id, int donor = 0)
    {
        var crop = CompOrNull<GeneticCropComponent>(snapshot);
        return new CropSurvey(Measure(snapshot, id), Measure(null, id), donor, crop?.Generation ?? 0, crop?.Secondary ?? 0);
    }

    private float[] Measure(EntityUid? snapshot, EntProtoId? id)
    {
        TryGetPlantComponent<PlantComponent>(snapshot, id, out var p);
        TryGetPlantComponent<PlantGrowthComponent>(snapshot, id, out var growth);
        TryGetPlantComponent<PlantAtmosphericComponent>(snapshot, id, out var air);
        TryGetPlantComponent<PlantToxinsComponent>(snapshot, id, out var tox);
        TryGetPlantComponent<PlantWeedPestComponent>(snapshot, id, out var pest);
        return [p?.Yield ?? 0, p?.Potency ?? 0, p?.Endurance ?? 0, p?.Lifespan ?? 0,
            p?.Maturation ?? 0, p?.Production ?? 0, growth?.WaterConsumption ?? 0, growth?.NutrientConsumption ?? 0,
            tox?.ToxinsTolerance ?? 0, air?.LowHeatTolerance ?? 0, air?.HighHeatTolerance ?? 0,
            air?.LowPressureTolerance ?? 0, air?.HighPressureTolerance ?? 0, pest?.WeedTolerance ?? 0,
            pest?.PestTolerance ?? 0];
    }

    public bool MeetsContract(ProduceComponent product, GeneticCropComponent crop)
    {
        var survey = Survey(product.PlantData, product.PlantProtoId);
        return crop.Line switch
        {
            1 => survey.Improved(4),
            5 => survey.Improved(9),
            7 => true,
            _ => false,
        };
    }

    internal void CrossLines(Entity<PlantComponent> plant, ref PlantCrossPollinateEvent args)
    {
        if (HasComp<CropCrossedComponent>(plant) ||
            !TryComp<GeneticCropComponent>(args.PollenData, out var donor))
            return;

        var crop = CompOrNull<GeneticCropComponent>(plant);
        if (crop == null)
        {
            crop = EnsureComp<GeneticCropComponent>(plant);
            crop.Line = donor.Line;
            crop.Secondary = donor.Secondary;
        }
        else if (crop.Line != donor.Line && crop.Secondary == 0)
            crop.Secondary = donor.Line;
        else if (crop.Secondary == 0 && donor.Secondary > 0 && donor.Secondary != crop.Line)
            crop.Secondary = donor.Secondary;
        else if (crop.Generation >= 3 || !crop.Has(donor.Line))
            return;

        crop.Venus |= donor.Venus;
        crop.Generation = Math.Min(3, Math.Max(crop.Generation, donor.Generation) + 1);
        if (crop.Venus && crop.Secondary > 0 && (crop.Line >= 15 || crop.Secondary >= 15))
        {
            var hybrid = new VenusHybridEvent();
            RaiseLocalEvent(plant.Owner, ref hybrid, broadcast: true);
        }
        EnsureComp<CropCrossedComponent>(plant);
        Dirty(plant, crop);
    }

    public void ImprintVenusSeed(Entity<SeedComponent> seed)
    {
        var source = Spawn(seed.Comp.PlantProtoId, MapCoordinates.Nullspace);
        var snapshot = ClonePlantSnapshotData(source, seed.Owner);
        QueueDel(source);
        if (snapshot == null)
            return;

        DeletePlantSnapshot(seed.Comp.PlantData);
        seed.Comp.PlantData = snapshot;
        var line = EnsureComp<GeneticCropComponent>(snapshot.Value);
        line.Line = 11;
        line.Generation = 3;
        line.Venus = true;
        Dirty(snapshot.Value, line);
        Dirty(seed);
    }

    public bool CanEditSeed(SeedComponent seed) =>
        !HasComp<GeneticCropComponent>(seed.PlantData) &&
        TryGetPlantComponent<PlantComponent>(seed.PlantData, seed.PlantProtoId, out _) &&
        !TryGetPlantComponent<PlantTraitSeedlessComponent>(seed.PlantData, seed.PlantProtoId, out _);

    public bool EditSeed(Entity<SeedComponent> seed, int line)
    {
        if (!CanEditSeed(seed.Comp) || !InspectSeed(seed.Owner, seed.Comp).Qualifies(line))
            return false;

        var original = seed.Comp.PlantData;
        var source = original ?? Spawn(seed.Comp.PlantProtoId, MapCoordinates.Nullspace);
        var clone = ClonePlantSnapshotData(source, seed.Owner);
        if (original == null)
            QueueDel(source);
        if (clone is not { } target)
            return false;

        if (!TryComp<PlantComponent>(target, out var plant) ||
            !TryComp<PlantGrowthComponent>(target, out var growth) ||
            !TryComp<PlantAtmosphericComponent>(target, out var air) ||
            !TryComp<PlantToxinsComponent>(target, out var toxins))
        {
            DeletePlantSnapshot(target);
            return false;
        }

        _plant.ApplyGeneticLine((target, plant), line);
        EntityManager.System<PlantGrowthSystem>().ApplyGeneticLine((target, growth), line);
        EntityManager.System<SharedPlantAtmosphericSystem>().ApplyGeneticLine((target, air), line);
        EntityManager.System<PlantToxinsSystem>().ApplyGeneticLine((target, toxins), line);

        var marker = EnsureComp<GeneticCropComponent>(target);
        marker.Line = line;
        Dirty(target, marker);
        seed.Comp.PlantData = target;
        Dirty(seed);
        DeletePlantSnapshot(original);
        return true;
    }

}

public sealed partial class PlantSystem
{
    internal void ApplyGeneticLine(Entity<PlantComponent> ent, int line)
    {
        switch (line)
        {
            case 1:
                ent.Comp.Maturation *= 0.72f;
                ent.Comp.Production *= 0.85f;
                ent.Comp.Lifespan *= 0.75f;
                break;
            case 7:
                ent.Comp.Potency *= 0.85f;
                break;
            case 8:
                ent.Comp.Maturation *= 1.15f;
                break;
            default:
                ent.Comp.Production *= 1.15f;
                break;
        }
        Dirty(ent);
    }
}

public sealed partial class PlantGrowthSystem
{
    internal void ApplyGeneticLine(Entity<PlantGrowthComponent> ent, int line)
    {
        switch (line)
        {
            case 2:
                ent.Comp.NutrientConsumption *= 1.25f;
                ent.Comp.WaterConsumption *= 1.2f;
                break;
            case 4:
                ent.Comp.WaterConsumption *= 0.55f;
                ent.Comp.NutrientConsumption *= 1.5f;
                break;
            case 7:
                ent.Comp.NutrientConsumption *= 1.45f;
                break;
        }
        Dirty(ent);
    }
}

public abstract partial class SharedPlantAtmosphericSystem
{
    internal void ApplyGeneticLine(Entity<PlantAtmosphericComponent> ent, int line)
    {
        switch (line)
        {
            case 5:
                ent.Comp.LowHeatTolerance -= 18;
                ent.Comp.HighHeatTolerance -= 6;
                break;
            case 6:
                ent.Comp.HighHeatTolerance += 18;
                ent.Comp.LowHeatTolerance += 6;
                break;
        }
        Dirty(ent);
    }
}

public sealed partial class PlantToxinsSystem
{
    internal void ApplyGeneticLine(Entity<PlantToxinsComponent> ent, int line)
    {
        if (line is 9 or 14)
            ent.Comp.ToxinsTolerance *= 1.2f;
        Dirty(ent);
    }
}
