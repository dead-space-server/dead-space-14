// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Power.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Power.Components;
using Robust.Shared.Timing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class CultivarScannerComponent : Component;

[RegisterComponent]
public sealed partial class CultivarSamplerComponent : Component
{
    public int Sample;
}

[RegisterComponent]
public sealed partial class CropDonorUsedComponent : Component;

[RegisterComponent]
public sealed partial class CropAlarmComponent : Component
{
    public EntityUid? Light;
}

public sealed partial class GeneticHarvestSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BotanySystem _botany = default!;
    [Dependency] private PlantTraySystem _trays = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private BatterySystem _battery = default!;
    [Dependency] private SharedRottingSystem _rot = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultivarScannerComponent, AfterInteractEvent>(Scan, before: [typeof(Content.Shared.Botany.Items.Systems.BotanyProduceSystem)]);
        SubscribeLocalEvent<CultivarSamplerComponent, AfterInteractEvent>(Sample, before: [typeof(Content.Shared.Botany.Items.Systems.BotanyProduceSystem)]);
        SubscribeLocalEvent<CultivarSamplerComponent, ExaminedEvent>(Inspect);
        SubscribeLocalEvent<GeneticCropComponent, PlantGrowEvent>(Grow);
        SubscribeLocalEvent<GeneticCropComponent, CheckDormancyEvent>(Dormancy);
        SubscribeLocalEvent<RottingComponent, AfterInteractEvent>(Compost, before: [typeof(Content.Shared.Botany.Items.Systems.BotanyProduceSystem)]);
        SubscribeLocalEvent<CropAlarmComponent, ComponentShutdown>(ClearAlarm);
        SubscribeLocalEvent<CultivarFruitComponent, AfterInteractEvent>(UseFruit, before: [typeof(Content.Shared.Botany.Items.Systems.BotanyProduceSystem)]);
        SubscribeLocalEvent<EdibleComponent, ExaminedEvent>(ShowIngredients);
        SubscribeLocalEvent<Content.Shared.Mobs.Components.MobStateComponent, IngestingEvent>(Eat);
    }

    private void Eat(Entity<Content.Shared.Mobs.Components.MobStateComponent> consumer, ref IngestingEvent args)
    {
        if (args.Split.Volume <= 0 || !args.Split.Contents.Any(part => CropCuisine.IsPulp(part.Reagent.Prototype)))
            return;
        var rotten = _rot.IsRotten(args.Food);
        if (args.Split.Contents.Any(part => part.Reagent.Prototype.StartsWith("VenusPulp", StringComparison.Ordinal)))
            EntityManager.System<Content.Server.DeadSpace.Venus.VenusMotherSystem>().DigestPulp(consumer, args.Food, args.Split, rotten);
        if (!rotten && args.Split.GetTotalPrototypeQuantity("CropPulp24") > 0)
            _audio.PlayPvs(new Robust.Shared.Audio.SoundPathSpecifier("/Audio/Items/bikehorn.ogg"), consumer.Owner);
        var seconds = CropCuisine.Digest(args.Split, rotten);
        if (seconds <= 0 || !TryComp<GenomeComponent>(consumer, out var genome) ||
            !genome.Phenotypes.Contains("GeneticsLanternGland"))
            return;

        var now = _timing.CurTime;
        var left = Math.Max(0, ((genome.LumenUntil ?? now) - now).TotalSeconds);
        genome.LumenUntil = now + TimeSpan.FromSeconds(Math.Min(720, left + seconds));
        genome.LowLumen = false;
        _popup.PopupEntity(Loc.GetString("genetics-lumen-full"), consumer.Owner, consumer.Owner);
    }

    private void ShowIngredients(Entity<EdibleComponent> food, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || HasComp<ProduceComponent>(food) ||
            !_solutions.TryGetSolution(food.Owner, food.Comp.Solution, out _, out var solution))
            return;

        foreach (var part in solution.Contents)
        {
            if (CropCuisine.Identify(part.Reagent.Prototype, out var line))
                args.PushText(Loc.GetString("crop-ingredient", ("name", Loc.GetString($"genetics-crop-{line}")),
                    ("amount", part.Quantity.Float())));
        }
    }

    private void Scan(Entity<CultivarScannerComponent> device, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (HasComp<PlantTrayComponent>(target) && _trays.TryGetPlant(target, out var linked))
            target = linked.Value;

        var venus = EntityManager.System<Content.Server.DeadSpace.Venus.VenusMotherSystem>();
        if (venus.Survey(target) is { } special)
        {
            _popup.PopupEntity(special, device.Owner, args.User, PopupType.Large);
            args.Handled = true;
            return;
        }

        CropSurvey survey;
        if (TryComp<SeedComponent>(target, out var seed))
            survey = _botany.InspectSeed(target, seed);
        else if (TryComp<ProduceComponent>(target, out var product))
            survey = _botany.Survey(product.PlantData, product.PlantProtoId);
        else if (HasComp<PlantComponent>(target))
            survey = _botany.Survey(target, MetaData(target).EntityPrototype?.ID);
        else
            return;

        var summary = Loc.GetString("crop-scan", ("n", survey.Generation)) + "\n" + survey.Report();
        _popup.PopupEntity(summary, device.Owner, args.User, PopupType.Large);
        args.Handled = true;
    }

    private void Inspect(Entity<CultivarSamplerComponent> device, ref ExaminedEvent args)
    {
        if (device.Comp.Sample != 0)
            args.PushText(Loc.GetString($"crop-source-{device.Comp.Sample}"));
    }

    private void Sample(Entity<CultivarSamplerComponent> device, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || TerminatingOrDeleted(target) ||
            EntityManager.IsQueuedForDeletion(target))
            return;

        if (device.Comp.Sample == 0 && MetaData(target).EntityPrototype?.ID == "FoodSnackSemki")
        {
            SpawnAtPosition("VenusSunflowerSeeds", Transform(args.User).Coordinates);
            QueueDel(target);
            args.Handled = true;
            return;
        }
        if (device.Comp.Sample != 0)
        {
            if (!TryComp<SeedComponent>(target, out var seed) || !_botany.CanEditSeed(seed) ||
                HasComp<PlantDonorComponent>(target))
            {
                _popup.PopupEntity(Loc.GetString("crop-sample-first"), device.Owner, args.User);
                return;
            }
            EnsureComp<PlantDonorComponent>(target).Line = device.Comp.Sample;
            EntityManager.System<GeneticsSystem>().RefreshDonorProbe(target, seed);
            _popup.PopupEntity(Loc.GetString($"crop-source-{device.Comp.Sample}"), device.Owner, args.User);
            device.Comp.Sample = 0;
            args.Handled = true;
            return;
        }

        var source = MetaData(target).EntityPrototype?.ID;
        var line = source switch
        {
            "FoodLavalandPolypore" => 15,
            "FoodLavalandPorcini" => 16,
            "FoodLavalandInocybe" => 17,
            "FoodLavalandEmber" => 18,
            "FoodLavalandCactus" => 19,
            "MobLavalandGoliath" or "FoodMeatGoliath" => 20,
            "MobLavalandGoldgrub" or "MobLavalandRockMimic" => 21,
            "MobLavalandBasilisk" or "MobWatcherIcewing" => 22,
            "MobWatcherLavaland" or "MobWatcherMagmawing" or "LavalandWatcherWing" => 23,
            "MobLavalandLegion" or "MobLavalandHivelord" or "LavalandLegionSoulInert" => 24,
            _ => 0,
        };
        if (line == 0 || HasComp<CropDonorUsedComponent>(target) || _rot.IsRotten(target))
            return;

        if (source!.StartsWith("Mob", StringComparison.Ordinal))
        {
            if (!_mobs.IsDead(target))
                return;
            EnsureComp<CropDonorUsedComponent>(target);
        }
        else
            QueueDel(target);

        device.Comp.Sample = line;
        args.Handled = true;
        _popup.PopupEntity(Loc.GetString($"crop-source-{line}"), device.Owner, args.User);
    }

    private void Dormancy(Entity<GeneticCropComponent> crop, ref CheckDormancyEvent args)
    {
        if (crop.Comp.Has(5) && _atmos.GetContainingMixture(crop.Owner, true, true) is { Temperature: < 273.15f, Pressure: > 10 })
            args.Dormant = true;
    }

    private void Compost(Entity<RottingComponent> food, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target ||
            !HasComp<PlantTrayComponent>(target) || !_trays.TryGetPlant(target, out var host) ||
            !TryComp<GeneticCropComponent>(host, out var crop) || !crop.Has(11) ||
            !HasComp<EdibleComponent>(food) || !_rot.IsRotten(food.Owner) ||
            EntityManager.IsQueuedForDeletion(food.Owner))
            return;

        _trays.AdjustNutrient(target, 3);
        args.Handled = true;
        QueueDel(food.Owner);
    }

    private void ClearAlarm(Entity<CropAlarmComponent> plant, ref ComponentShutdown args)
    {
        if (plant.Comp.Light is { } light && !TerminatingOrDeleted(light))
            QueueDel(light);
    }

    private void Grow(Entity<GeneticCropComponent> crop, ref PlantGrowEvent args)
    {
        var tray = GetEntity(args.Tray);
        if (!TryComp<PlantTrayComponent>(tray, out var holder))
            return;

        var traits = crop.Comp;
        _trays.AdjustNutrient((tray, holder), traits.Secondary > 0 ? -0.5f : -0.2f);
        if (traits.Has(9))
        {
            var mix = _atmos.GetContainingMixture(crop.Owner, true, true);
            if (mix != null && !mix.Immutable)
                mix.AdjustMoles(Gas.CarbonDioxide, -MathF.Min(0.35f, mix.GetMoles(Gas.CarbonDioxide)));
        }
        if (traits.Has(14))
        {
            _trays.AdjustToxin((tray, holder), -0.5f);
            var mix = _atmos.GetContainingMixture(tray, true, true);
            if (mix != null && (mix.GetMoles(Gas.Plasma) > 0.01f || mix.GetMoles(Gas.CarbonDioxide) > 2))
            {
                var alarm = EnsureComp<CropAlarmComponent>(crop.Owner);
                if (!Exists(alarm.Light))
                    alarm.Light = SpawnAttachedTo("CultivarAlarmLight", new EntityCoordinates(tray, System.Numerics.Vector2.Zero));
            }
            else
                RemComp<CropAlarmComponent>(crop.Owner);
        }
        if (traits.Has(15))
            _trays.AdjustWeed((tray, holder), -0.5f);
        if (traits.Has(19))
            _trays.AdjustWater((tray, holder), 0.4f);
        if (traits.Has(20))
            _trays.AdjustPest((tray, holder), -0.5f);
        if (traits.Has(13) && holder.NutritionLevel < 5)
        {
            foreach (var neighbor in _lookup.GetEntitiesInRange<PlantTrayComponent>(Transform(tray).Coordinates, 1.15f))
            {
                if (neighbor.Owner == tray || neighbor.Comp.NutritionLevel < 1)
                    continue;
                _trays.AdjustNutrient((neighbor.Owner, neighbor.Comp), -1);
                _trays.AdjustNutrient((tray, holder), 1);
                break;
            }
        }
    }

    private void UseFruit(Entity<CultivarFruitComponent> fruit, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target ||
            !TryComp<ProduceComponent>(fruit, out var produce) ||
            !TryComp<GeneticCropComponent>(produce.PlantData, out var crop) ||
            EntityManager.IsQueuedForDeletion(fruit.Owner) || _rot.IsRotten(fruit.Owner))
            return;

        if (!TryComp<EdibleComponent>(fruit.Owner, out var edible) ||
            !_solutions.TryGetSolution(fruit.Owner, edible.Solution, out _, out var pulp))
            return;
        if (crop.Has(10) && pulp.GetTotalPrototypeQuantity("CropPulp10") >= 1 &&
            TryComp<BatteryComponent>(target, out var battery) && !_battery.IsFull((target, battery)))
            _battery.ChangeCharge((target, battery), 150);
        else if (HasComp<GeneticsIncubatorLinkComponent>(target))
        {
            if (crop.Has(12) && !HasComp<GeneticCatalystComponent>(target) && pulp.GetTotalPrototypeQuantity("CropPulp12") >= 1)
            {
                AddComp<GeneticCatalystComponent>(target);
                _popup.PopupEntity(Loc.GetString("genetics-incubator-catalyst"), target, args.User);
            }
            else if (crop.Has(2) && pulp.GetTotalPrototypeQuantity("CropPulp2") >= 1)
                SpawnAtPosition("MaterialBiomass1", Transform(target).Coordinates);
            else
                return;
        }
        else
            return;
        args.Handled = true;
        QueueDel(fruit.Owner);
    }
}
