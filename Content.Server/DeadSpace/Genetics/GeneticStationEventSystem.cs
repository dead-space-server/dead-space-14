// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.CentComm;
using Content.Server.StationEvents.Events;
using Content.Server.Station.Components;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public enum GeneticIncident : byte
{
    Rejuvenation,
    Inversion,
    Echo,
    PetEvolution,
    Degradation,
}

[RegisterComponent]
public sealed partial class GeneticStationEventComponent : Component
{
    [DataField(required: true)] public GeneticIncident Incident;
    public readonly HashSet<EntityUid> Subjects = new();
}

[RegisterComponent]
public sealed partial class GeneticExposureComponent : Component
{
    public EntityUid Source;
    public GeneticIncident Incident;
    public ProtoId<GeneticTraitPrototype>? Locus;
    public int? ActualAge;
    public int DisplayedAge;
    public bool AddedUnderstanding;
}

public sealed partial class GeneticStationEventSystem : StationEventSystem<GeneticStationEventComponent>
{
    [Dependency] private SharedTransformSystem _eventTransform = default!;
    [Dependency] private GeneticsSystem _genetics = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GeneticStationEventComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<GeneticStationEventComponent, StationEventTargetAttempt>(OnTargetAttempt);
        SubscribeLocalEvent<StationEventRollAttempt>(OnRollAttempt);
    }

    private void OnRollAttempt(ref StationEventRollAttempt args)
    {
        if (!args.Cancelled && args.Prototype.TryComp<GeneticStationEventComponent>(out var settings, EntityManager.ComponentFactory))
            args.Cancelled = !Available(settings.Incident);
    }

    private void OnTargetAttempt(Entity<GeneticStationEventComponent> rule, ref StationEventTargetAttempt args)
    {
        if (!args.Cancelled)
            args.Cancelled = !HasTarget(rule.Comp.Incident, args.Station);
    }

    private bool Occupied(EntityUid? except = null)
    {
        var query = QueryActiveRules();
        while (query.MoveNext(out var uid, out _, out _, out _))
        {
            if (uid != except)
                return true;
        }

        return false;
    }

    public bool Available(GeneticIncident incident)
    {
        var rules = EntityQueryEnumerator<GeneticStationEventComponent, GameRuleComponent>();
        while (rules.MoveNext(out var uid, out _, out var rule))
        {
            if (GameTicker.IsGameRuleAdded(uid, rule))
                return false;
        }

        return HasTarget(incident, null);
    }

    private bool HasTarget(GeneticIncident incident, EntityUid? required)
    {
        var query = EntityQueryEnumerator<MobStateComponent>();
        while (query.MoveNext(out var patient, out _))
        {
            if (_genetics.EligibleForIncident(patient, incident) &&
                StationSystem.GetOwningStation(patient) is { } station &&
                (required != null ? required == station : HasComp<StationEventEligibleComponent>(station)))
                return true;
        }

        return false;
    }

    protected override void Started(EntityUid uid, GeneticStationEventComponent component,
        GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);
        if (Occupied(uid))
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        var groups = new Dictionary<EntityUid, List<EntityUid>>();
        var query = EntityQueryEnumerator<MobStateComponent>();
        while (query.MoveNext(out var patient, out _))
        {
            if (!_genetics.EligibleForIncident(patient, component.Incident) ||
                StationSystem.GetOwningStation(patient) is not { } station)
                continue;

            if (!groups.TryGetValue(station, out var group))
                groups.Add(station, group = new());
            group.Add(patient);
        }

        if (!TryGetRandomStation(out var target, groups.ContainsKey, uid))
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        var subjects = groups[target.Value];
        RobustRandom.Shuffle(subjects);
        var first = subjects[0];
        var origin = Transform(first).Coordinates;
        var shared = _genetics.IncidentLocus(first, component.Incident);
        var population = subjects.Count(subject => HasComp<ActorComponent>(subject));
        var capacity = component.Incident switch
        {
            GeneticIncident.Rejuvenation => subjects.Count,
            GeneticIncident.PetEvolution => 3,
            _ => Math.Clamp((population + 3) / 4, 1, 6),
        };
        foreach (var patient in subjects)
        {
            if (component.Incident == GeneticIncident.Echo && !_eventTransform.InRange(origin, Transform(patient).Coordinates, 7f))
                continue;
            if (component.Incident == GeneticIncident.Degradation && shared != _genetics.IncidentLocus(patient, component.Incident))
                continue;

            _genetics.ApplyIncident(uid, patient, component.Incident);
            component.Subjects.Add(patient);
            if (component.Subjects.Count >= capacity)
                break;
        }
    }

    protected override void Ended(EntityUid uid, GeneticStationEventComponent component,
        GameRuleComponent gameRule, GameRuleEndedEvent args)
    {
        Release(uid, component);
        base.Ended(uid, component, gameRule, args);
    }

    private void OnShutdown(Entity<GeneticStationEventComponent> ent, ref ComponentShutdown args)
        => Release(ent.Owner, ent.Comp);

    private void Release(EntityUid uid, GeneticStationEventComponent component)
    {
        foreach (var patient in component.Subjects)
            _genetics.ClearIncident(patient, uid);
        component.Subjects.Clear();
    }
}

public sealed partial class GeneticsSystem
{
    internal ProtoId<GeneticTraitPrototype>? IncidentLocus(EntityUid patient, GeneticIncident incident)
    {
        if (incident is not (GeneticIncident.Inversion or GeneticIncident.Degradation) ||
            !TryComp<GenomeComponent>(patient, out var genome))
            return null;

        foreach (var id in genome.Phenotypes.OrderBy(id => id.Id))
        {
            var trait = _prototypes.Index(id);
            if (trait.NativeSpecies == null && !trait.Morphogenic && trait.Load > 0 &&
                (trait.Sprint != 1 || trait.Walk != 1 || trait.Stamina != 1 || trait.Heat != 1 || trait.Cold != 1))
                return id;
        }

        return null;
    }

    internal bool EligibleForIncident(EntityUid patient, GeneticIncident incident)
    {
        if (!_mobs.IsAlive(patient) || HasComp<GeneticExposureComponent>(patient))
            return false;

        if (incident == GeneticIncident.PetEvolution)
            return !HasComp<ActorComponent>(patient) &&
                MetaData(patient).EntityPrototype?.ID is ("MobCorgi" or "MobCorgiPuppy" or "MobCat" or "MobCatKitten" or "MobDog" or "MobFox") &&
                CompOrNull<LanguageComponent>(patient)?.KnownLanguages.Contains("GeneralLanguage") != true;

        if (!TryComp<HumanoidAppearanceComponent>(patient, out var look) || !IsSubject(patient))
            return false;

        return incident switch
        {
            GeneticIncident.Rejuvenation => _prototypes.TryIndex(look.Species, out var species) &&
                look.Age > Math.Max(18, (int) species.MinAge),
            GeneticIncident.Echo => true,
            _ => IncidentLocus(patient, incident) != null,
        };
    }

    internal void ApplyIncident(EntityUid rule, EntityUid patient, GeneticIncident incident)
    {
        var genome = GetGenome(patient);
        var exposure = AddComp<GeneticExposureComponent>(patient);
        exposure.Source = rule;
        exposure.Incident = incident;
        exposure.Locus = IncidentLocus(patient, incident);
        if (incident == GeneticIncident.Rejuvenation)
        {
            var look = Comp<HumanoidAppearanceComponent>(patient);
            exposure.ActualAge = look.Age;
            exposure.DisplayedAge = Math.Max(Math.Max(18, (int) _prototypes.Index(look.Species).MinAge), look.Age - 15);
            look.Age = exposure.DisplayedAge;
            Dirty(patient, look);
        }

        if (incident == GeneticIncident.PetEvolution)
        {
            var speech = EnsureComp<LanguageComponent>(patient);
            exposure.AddedUnderstanding = speech.KnownLanguages.Add("GeneralLanguage");
            if (exposure.AddedUnderstanding)
                speech.CantSpeakLanguages.Add("GeneralLanguage");
            Dirty(patient, speech);
        }

        Recompute(patient, genome);
        RefreshChamber(patient);
    }

    internal void ClearIncident(EntityUid patient, EntityUid? source = null)
    {
        if (TerminatingOrDeleted(patient) || !TryComp<GeneticExposureComponent>(patient, out var exposure) ||
            source != null && exposure.Source != source)
            return;

        if (exposure.ActualAge is { } age && TryComp<HumanoidAppearanceComponent>(patient, out var look) &&
            look.Age == exposure.DisplayedAge)
        {
            look.Age = age;
            Dirty(patient, look);
        }

        if (exposure.AddedUnderstanding && TryComp<LanguageComponent>(patient, out var speech) &&
            speech.CantSpeakLanguages.Remove("GeneralLanguage"))
        {
            speech.KnownLanguages.Remove("GeneralLanguage");
            Dirty(patient, speech);
        }

        RemComp<GeneticExposureComponent>(patient);
        if (TryComp<GenomeComponent>(patient, out var genome))
        {
            Recompute(patient, genome);
            RefreshChamber(patient);
        }
    }
}
