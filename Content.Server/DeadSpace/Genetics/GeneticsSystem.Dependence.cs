// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Eye.Blinding.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed record GeneticExposureHistory
{
    public float Points;
    public TimeSpan Start;
    public TimeSpan? Stopped;
    public TimeSpan Decay;
    public TimeSpan CorrectionEnds;
    public EntityUid? Console;
    public int Stage => Math.Clamp((int) Points - 1, 0, 4);
}

public sealed partial class GeneticsSystem
{
    [Dependency] private BlurryVisionSystem _blur = default!;

    private void OnWithdrawalBlur(EntityUid uid, GenomeComponent genome, GetBlurEvent args)
        => args.Blur += genome.WithdrawalBlur;

    private static string WithdrawalKind(GeneticTraitPrototype gene) => gene.ID switch
    {
        "GeneticsSharpEye" or "GeneticsDarksight" or "GeneticsDistanceVision" or "GeneticsFlashShield" => "eyes",
        "GeneticsCollective" => "voices",
        "GeneticsChameleon" or "GeneticsBasaltSkin" => "pigment",
        "GeneticsOxygenReserve" or "GeneticsOxygenSink" or "GeneticsVacuumAdaptation" => "air",
        "GeneticsColdStorage" or "GeneticsPrismCuticle" or "GeneticsThermalGraft" or
            "GeneticsThermalAura" or "GeneticsCryoAura" => "climate",
        _ when gene.Morphogenic => "spasm",
        _ when gene.Regrowth > 0 || gene.OrganRegrowth > 0 || gene.BurnRegrowth > 0 || gene.Clotting != 1 || gene.Bleed != 1 => "healing",
        _ when gene.Lineage == GeneticLineage.Motor || gene.Sprint > 1 => "muscle",
        _ when gene.Lineage == GeneticLineage.Dermal || gene.Brute < 1 => "skin",
        _ => "fatigue",
    };

    private void BeginBoost(GenomeComponent genome, GeneticTraitPrototype gene)
    {
        if (gene.Load <= 0 || gene.NativeSpecies != null || genome.InheritedConditions.Contains(gene.ID) ||
            gene.ID is ScaffoldTrait or "GeneticsStopwatch" || genome.GraftTraits.Contains(gene.ID))
            return;

        var now = _timing.CurTime;
        if (!genome.Boosts.TryGetValue(gene.ID, out var history))
            genome.Boosts[gene.ID] = history = new();
        else if (history.Stopped == null)
            return;

        var gain = gene.Lineage == genome.Sensitivity && gene.Lineage != GeneticLineage.None ? 1.25f : 1f;
        if (history.Stopped is { } stop)
        {
            if (now - stop < TimeSpan.FromMinutes(2))
                gain += 0.2f;
            if (stop - history.Start >= TimeSpan.FromMinutes(10))
                gain += 0.25f;
        }
        history.Points = Math.Min(5, history.Points + gain);
        history.Start = now;
        history.Stopped = null;
        history.Console = null;
    }

    internal static TimeSpan TrialDuration(GenomeComponent genome, ProtoId<GeneticTraitPrototype> id, int minutes)
    {
        var stage = genome.Boosts.GetValueOrDefault(id)?.Stage ?? 0;
        return TimeSpan.FromSeconds(minutes * (60 - 6 * stage));
    }

    private static TimeSpan Relief(GenomeComponent genome, string kind)
        => kind == "voices" && genome.ClarityUntil > genome.ReliefUntil ? genome.ClarityUntil : genome.ReliefUntil;

    private void ApplyWithdrawal(EntityUid patient, GenomeComponent genome, GeneticPhenotypeComponent phenotype)
    {
        var now = _timing.CurTime;
        var blur = 0f;
        foreach (var (id, history) in genome.Boosts)
        {
            if (genome.Active.Contains(id))
                continue;
            if (history.Stopped == null)
            {
                history.Stopped = now;
                history.Decay = now + TimeSpan.FromMinutes(history.Stage == 0 ? 15 : 4);
                if (history.Stage >= 2)
                    _popup.PopupEntity(Loc.GetString("genetics-dep-alert", ("gene", Loc.GetString(_prototypes.Index(id).Name))), patient, patient);
            }
            if (history.Stage < 2)
                continue;
            var kind = WithdrawalKind(_prototypes.Index(id));
            if (Relief(genome, kind) > now)
                continue;

            var severity = history.Stage - 1;
            var penalty = severity * 0.09f;
            switch (kind)
            {
                case "eyes":
                    blur = Math.Max(blur, 0.7f * severity);
                    break;
                case "air":
                    phenotype.Asphyxiation *= 1 + penalty;
                    phenotype.Stamina *= 1 + penalty;
                    break;
                case "climate":
                    phenotype.Heat *= 1 + penalty;
                    phenotype.Cold *= 1 + penalty;
                    break;
                case "healing":
                    phenotype.Clotting *= 1 - penalty;
                    phenotype.Bleed *= 1 + penalty;
                    genome.Regrowth *= 1 - penalty;
                    genome.OrganRegrowth *= 1 - penalty;
                    genome.BurnRegrowth *= 1 - penalty;
                    break;
                case "skin":
                    phenotype.Brute *= 1 + penalty;
                    phenotype.Burn *= 1 + penalty;
                    break;
                case "muscle":
                    phenotype.Walk *= 1 - penalty / 2;
                    phenotype.Sprint *= 1 - penalty;
                    phenotype.Stamina *= 1 + penalty;
                    break;
                default:
                    phenotype.Stamina *= 1 + penalty;
                    break;
            }
        }
        if (genome.WithdrawalBlur != blur)
        {
            genome.WithdrawalBlur = blur;
            _blur.UpdateBlurMagnitude(patient);
        }
    }

    internal void EaseWithdrawal(EntityUid patient, bool clarity)
    {
        if (!TryComp<GenomeComponent>(patient, out var genome) || genome.Boosts.Count == 0)
            return;

        var now = _timing.CurTime;
        var active = (clarity ? genome.ClarityUntil : genome.ReliefUntil) > now;
        if (clarity)
            genome.ClarityUntil = now + TimeSpan.FromSeconds(90);
        else
            genome.ReliefUntil = now + TimeSpan.FromSeconds(60);
        if (!active)
        {
            Recompute(patient, genome);
            RefreshChamber(patient);
        }
    }

    private void InterruptCorrection(EntityUid? patient)
    {
        if (!TryComp<GenomeComponent>(patient, out var genome))
            return;

        foreach (var history in genome.Boosts.Values)
            history.Console = null;
    }

    internal string StartCorrection(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, string? id)
    {
        if (string.IsNullOrEmpty(id) || !IsSubject(patient) || Subject(lab) != patient ||
            ChamberStatus(lab) != null || !_power.IsPowered(lab.Owner) || !Transform(lab).Anchored ||
            !TryComp<GenomeComponent>(patient, out var genome) ||
            !genome.Boosts.TryGetValue(id, out var history) || history.Stage == 0 ||
            history.Stopped == null || genome.Boosts.Values.Any(item => item.Console != null))
            return "genetics-dep-unavailable";

        history.Console = lab.Owner;
        history.CorrectionEnds = _timing.CurTime + TimeSpan.FromSeconds(45);
        _logs.Add(LogType.Action, LogImpact.Medium,
            $"Started withdrawal treatment for {id} on {ToPrettyString(patient)} at {ToPrettyString(lab.Owner)}");
        return "genetics-dep-start";
    }

    internal void TickDependence(EntityUid patient, GenomeComponent genome, TimeSpan now)
    {
        var changed = false;
        if (genome.ReliefUntil != default && now >= genome.ReliefUntil)
        {
            genome.ReliefUntil = default;
            changed = true;
        }
        if (genome.ClarityUntil != default && now >= genome.ClarityUntil)
        {
            genome.ClarityUntil = default;
            changed = true;
        }
        var episode = now >= genome.NextWithdrawal && IsSubject(patient);
        if (episode)
            genome.NextWithdrawal = now + TimeSpan.FromSeconds(25);

        foreach (var (id, history) in genome.Boosts)
        {
            if (history.Stopped == null)
                continue;

            if (history.Console is { } console)
            {
                if (!TryComp<GeneticsWorkbenchComponent>(console, out var lab) || !IsSubject(patient) ||
                    !_power.IsPowered(console) || !Transform(console).Anchored ||
                    ChamberStatus((console, lab)) != null || Subject((console, lab)) != patient)
                {
                    history.Console = null;
                    changed = true;
                }
                else if (now >= history.CorrectionEnds)
                {
                    history.Points -= 1;
                    history.CorrectionEnds = now + TimeSpan.FromSeconds(45);
                    history.Decay = now + TimeSpan.FromMinutes(4);
                    changed = true;
                    if (history.Stage == 0)
                    {
                        genome.Boosts.Remove(id);
                        lab.Public.Status = "genetics-dep-cured";
                    }
                    continue;
                }
            }

            if (history.Console == null && now >= history.Decay)
            {
                history.Points -= 1;
                history.Decay = now + TimeSpan.FromMinutes(4);
                if (history.Stage == 0)
                    genome.Boosts.Remove(id);
                changed = true;
                continue;
            }

            if (!episode || history.Stage < 2)
                continue;

            var kind = WithdrawalKind(_prototypes.Index(id));
            if (Relief(genome, kind) > now)
                continue;

            switch (kind)
            {
                case "voices":
                    _popup.PopupEntity(Loc.GetString("genetics-dep-whispers"), patient, patient);
                    break;
                case "spasm":
                    _overloadJitter.DoJitter(patient, TimeSpan.FromSeconds(history.Stage - 1), false, 8, 4);
                    break;
                case "pigment":
                    genome.Expression = Color.FromHex(_random.Prob(0.5f) ? "#78D0DA" : "#D27AA5");
                    genome.ExpressionEnds = now + TimeSpan.FromSeconds(4);
                    changed = true;
                    break;
            }
        }

        if (changed)
        {
            Recompute(patient, genome);
            RefreshChamber(patient);
        }
    }

    private GeneticDependenceInfo[] ReadDependence(GenomeComponent genome)
    {
        var result = new List<GeneticDependenceInfo>();
        foreach (var (id, history) in genome.Boosts)
        {
            if (history.Stage == 0)
                continue;
            var kind = WithdrawalKind(_prototypes.Index(id));
            result.Add(new(id.Id, history.Stage, kind, history.Stopped == null,
                RemainingSeconds(Relief(genome, kind)), history.Console != null ? RemainingSeconds(history.CorrectionEnds) : 0,
                genome.Temporary.TryGetValue(id, out var expiry) ? RemainingSeconds(expiry) : 0));
        }

        return result.ToArray();
    }
}
