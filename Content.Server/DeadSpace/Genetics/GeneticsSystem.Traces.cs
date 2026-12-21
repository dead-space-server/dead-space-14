// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Random;
using Robust.Shared.Map;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Anomaly.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Xenoarchaeology.Artifact;
using Content.Shared.Xenoarchaeology.Artifact.Components;

namespace Content.Server.DeadSpace.Genetics;

public sealed class ThermalHistory
{
    public required string Gene;
    public MapCoordinates Origin;
    public TimeSpan Start;
    public TimeSpan Last;
    public TimeSpan? RecoveredSince;
    public bool Exposed;
}

public sealed partial class GeneticsSystem
{
    private void InitializeTraces()
    {
        SubscribeLocalEvent<AnomalyPulseEvent>(OnResearchPulse);
        SubscribeLocalEvent<HumanoidAppearanceComponent, AtmosExposedUpdateEvent>(OnClimate);
        SubscribeLocalEvent<XenoArtifactComponent, XenoArtifactActivatedEvent>(OnResearchArtifact);
    }

    private void OnClimate(Entity<HumanoidAppearanceComponent> ent, ref AtmosExposedUpdateEvent args)
    {
        var temperature = args.GasMixture.Temperature;
        if (temperature is > 278 and < 325 && CompOrNull<GenomeComponent>(ent.Owner)?.Climate == null)
            return;

        if (args.GasMixture.Pressure < 30 || !_mobs.IsAlive(ent.Owner) || !IsSubject(ent.Owner) ||
            _containers.IsEntityInContainer(ent.Owner))
            return;

        ObserveClimate(ent.Owner, _transform.GetMapCoordinates(ent.Owner, args.Transform), temperature, _timing.CurTime);
    }

    internal void ObserveClimate(EntityUid patient, MapCoordinates location, float temperature, TimeSpan now)
    {
        var genome = GetGenome(patient);
        if (genome.Traces.Count >= 2)
        {
            genome.Climate = null;
            return;
        }

        var history = genome.Climate;
        if (history != null && (now - history.Last > TimeSpan.FromSeconds(4) ||
            history.Origin.MapId != location.MapId))
            history = genome.Climate = null;

        var stress = temperature switch
        {
            <= 278 => "GeneticsColdStorage",
            >= 325 => "GeneticsPrismCuticle",
            _ => null,
        };
        if (stress != null)
        {
            if (genome.Traces.ContainsKey(stress))
            {
                genome.Climate = null;
                return;
            }

            if (history == null || history.Gene != stress)
            {
                genome.Climate = new ThermalHistory { Gene = stress, Origin = location, Start = now, Last = now };
                return;
            }

            history.Last = now;
            history.RecoveredSince = null;
            history.Exposed |= now - history.Start >= TimeSpan.FromSeconds(45);
            return;
        }

        if (history == null)
            return;
        if (!history.Exposed)
        {
            genome.Climate = null;
            return;
        }
        history.Last = now;
        if (temperature is < 288 or > 303 || history.Origin.InRange(location, 6f))
        {
            history.RecoveredSince = null;
            return;
        }

        history.RecoveredSince ??= now;
        if (now - history.RecoveredSince.Value < TimeSpan.FromSeconds(30))
            return;

        genome.Climate = null;
        RegisterTrace(patient, genome, history.Gene, patient);
    }

    private void OnResearchPulse(ref AnomalyPulseEvent args)
    {
        if (args.Severity > 0 && args.PowerModifier > 0)
            LeaveTrace(args.Anomaly, "GeneticsPhaseSkin");
    }

    private void OnResearchArtifact(Entity<XenoArtifactComponent> ent, ref XenoArtifactActivatedEvent args)
    {
        LeaveTrace(ent.Owner, "GeneticsResonantFibers");
    }

    internal void LeaveTrace(EntityUid source, string gene)
    {
        if (TerminatingOrDeleted(source))
            return;

        var origin = _transform.GetMapCoordinates(source);
        foreach (var nearby in _geneAuraLookup.GetEntitiesInRange<HumanoidAppearanceComponent>(origin, 4))
        {
            var patient = nearby.Owner;
            if (!IsSubject(patient) || !_mobs.IsAlive(patient) || _containers.IsEntityInContainer(patient) ||
                !_geneAuraInteraction.InRangeUnobstructed(source, patient, 4f))
                continue;
            RegisterTrace(patient, GetGenome(patient), gene, source);
        }
    }

    private void RegisterTrace(EntityUid patient, GenomeComponent genome, string gene, EntityUid source)
    {
        if (genome.Traces.Count >= 2 || !genome.Traces.TryAdd(gene, source))
            return;

        _popup.PopupEntity(Loc.GetString("genetics-trace-new"), patient, patient);
        RefreshChamber(patient);
    }

    internal void IdentifyTrace(Entity<GeneticsWorkbenchComponent> lab, GenomeComponent genome)
    {
        foreach (var id in genome.Traces.Keys)
        {
            if (!genome.Identified.Add(id))
                continue;
            AwardResearch(lab, id);
            break;
        }
    }

    internal void AwardResearch(Entity<GeneticsWorkbenchComponent> lab, string field)
    {
        if (_station.GetOwningStation(lab.Owner) is not { } station || !Archive(lab).Achievements.Add(field))
            return;

        SpawnAtPosition("ResearchDisk", Transform(lab).Coordinates);
        _logs.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(station)} received genetics research credit for {field} at {ToPrettyString(lab.Owner)}");
        RefreshOtherLabs(lab);
    }

    internal string PrintTrace(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, GeneticsMessage args)
    {
        if (args.Trait is not { } gene || !GetGenome(patient).Identified.Contains(gene) ||
            !_prototypes.TryIndex<GeneticTraitPrototype>(gene, out var trait) ||
            !trait.ExposureOnly && gene is not ("GeneticsColdStorage" or "GeneticsPrismCuticle"))
            return "genetics-record-unavailable";
        return PrepareDose(lab, args.Actor, gene, 5);
    }

    internal void InheritDrift(GenomeComponent original, GenomeComponent copy)
    {
        copy.Generation = original.Generation + 1;
        if (copy.Generation >= 2)
            copy.Drift = Math.Clamp(original.Drift + (_random.Prob(0.5f) ? 2 : -2), -8, 8);
    }
}
