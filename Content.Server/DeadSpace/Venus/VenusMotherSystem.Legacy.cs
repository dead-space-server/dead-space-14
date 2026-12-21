// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Shuttles.Systems;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Venus;

public enum VenusGoal : byte { Seeds, Meals, Hybrid, Bank, Escape }
public enum VenusWeakness : byte { Herbicide, Cold, Salt, Light, Dry }

[RegisterComponent]
public sealed partial class VenusMissionComponent : Component
{
    [DataField(required: true)] public VenusGoal Goal;
}

[RegisterComponent]
public sealed partial class VenusSeedComponent : Component;

[RegisterComponent]
public sealed partial class VenusSpecimenComponent : Component;

public sealed partial class VenusMotherSystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EmergencyShuttleSystem _evac = default!;
    [Dependency] private BotanySystem _botany = default!;

    private EntityUid? _mother;
    private EntityUid? _founder;
    private readonly HashSet<EntityUid> _meals = [];
    private readonly HashSet<EntityUid> _former = [];
    private bool _hybrid;
    private bool _banked;
    internal VenusWeakness Weakness;
    internal string WeaknessKey => $"venus-weak-{Weakness}";

    private void StartFamily(EntityUid? uid)
    {
        _mother = uid;
        _founder = null;
        _meals.Clear();
        _former.Clear();
        _hybrid = _banked = false;
        if (uid != null)
            Weakness = _random.Pick(Enum.GetValues<VenusWeakness>());
    }

    private void InitializeEcology()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => StartFamily(null));
        SubscribeLocalEvent<VenusHybridEvent>(OnHybrid);
        SubscribeLocalEvent<VenusMissionComponent, ObjectiveGetProgressEvent>(OnProgress);
        SubscribeLocalEvent<VenusSeedComponent, MapInitEvent>(OnSeed);
        InitializeGarden();
        InitializeGifts();
        InitializeSenses();
    }

    private void OnSeed(Entity<VenusSeedComponent> ent, ref MapInitEvent args)
    {
        if (TryComp<SeedComponent>(ent, out var seed))
            _botany.ImprintVenusSeed((ent.Owner, seed));
    }

    private void Sow(EntityUid ent) => SpawnAtPosition("VenusHeirloom", Transform(ent).Coordinates);

    private void OnHybrid(ref VenusHybridEvent ev) => _hybrid = _mother != null;

    private void AssignLegacy(Entity<MindComponent> mind, EntityUid owner)
    {
        if (_founder != null || _mother != owner)
            return;

        _founder = mind.Owner;
        var goals = Enum.GetValues<VenusGoal>().ToList();
        _random.Shuffle(goals);
        foreach (var goal in goals.Take(2))
            _minds.TryAddObjective(mind.Owner, mind.Comp, "VenusObjective" + goal);
    }

    private void RememberGardeners(VenusLifeComponent life) => _former.UnionWith(life.Gardeners.Keys);

    private void OnProgress(Entity<VenusMissionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (args.MindId == _founder)
            args.Progress = Progress(ent.Comp.Goal);
    }

    internal float Progress(VenusGoal goal)
    {
        switch (goal)
        {
            case VenusGoal.Meals:
                return Math.Min(1, _meals.Count / 3f);
            case VenusGoal.Hybrid:
                return _hybrid ? 1 : 0;
            case VenusGoal.Bank:
                return _banked ? 1 : 0;
            case VenusGoal.Seeds:
                var count = 0;
                var seeds = EntityQueryEnumerator<SeedComponent>();
                while (seeds.MoveNext(out var uid, out var seed))
                {
                    if (CompOrNull<GeneticCropComponent>(seed.PlantData)?.Venus == true &&
                        _evac.IsTargetEscaping(uid) && !EntityManager.IsQueuedForDeletion(uid))
                        count++;
                }
                return Math.Min(1, count / 3f);
            case VenusGoal.Escape:
                IEnumerable<EntityUid> minds = TryComp<VenusLifeComponent>(_mother, out var life) && !life.Dead
                    ? life.Gardeners.Keys : _former;
                foreach (var id in minds)
                {
                    if (TryComp<MindComponent>(id, out var mind) && mind.OwnedEntity is { } body &&
                        _mobs.IsAlive(body) && _evac.IsTargetEscaping(body))
                        return 1f;
                }
                return 0f;
            default:
                return 0f;
        }
    }

    private bool IsFamilySample(EntityUid sample) =>
        HasComp<VenusSpecimenComponent>(sample) ||
        TryComp<SeedComponent>(sample, out var seed) && CompOrNull<GeneticCropComponent>(seed.PlantData)?.Venus == true;

    internal string? Analyze(EntityUid sample)
    {
        if (_mother == null || EntityManager.IsQueuedForDeletion(sample) ||
            !IsFamilySample(sample) && !ContainsPulp(sample))
            return null;

        _banked = true;
        return WeaknessKey;
    }
}
