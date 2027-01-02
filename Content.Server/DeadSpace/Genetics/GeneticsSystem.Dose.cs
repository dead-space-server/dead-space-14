// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Popups;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private void InitializeDoses()
    {
        SubscribeLocalEvent<GeneticDoseComponent, AfterInteractEvent>(OnDoseInteract);
        SubscribeLocalEvent<GeneticDoseComponent, GeneticDoseDoAfterEvent>(OnDoseFinished);
        SubscribeLocalEvent<GeneticsTransmitterComponent, UseInHandEvent>(OnTransmit);
        SubscribeLocalEvent<GeneticFormEffectComponent, ComponentShutdown>(OnFormAnimationEnd);
    }

    private void OnDoseInteract(Entity<GeneticDoseComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !IsSubject(target) ||
            ent.Comp.Form?.Body.Id == SyndicatBody || ent.Comp.Used)
            return;

        var covert = false;
        if (ent.Comp.GuideSequence)
        {
            if (!CanEditSequence(target))
                return;
        }
        else if (ent.Comp.Form == null && ent.Comp.GenomeGraft == null)
        {
            if (ent.Comp.Traits.Length == 0 || !_prototypes.TryIndex(ent.Comp.Traits[0], out var trait))
                return;

            covert = trait.Trigger != GeneticTrigger.Immediate || ent.Comp.Circuits.GetValueOrDefault(trait.ID).Hidden;
        }
        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, covert ? 2 : 3,
            new GeneticDoseDoAfterEvent(), ent.Owner, target, ent.Owner)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            Hidden = covert,
        });
    }

    private void OnDoseFinished(Entity<GeneticDoseComponent> ent, ref GeneticDoseDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target || !IsSubject(target) ||
            !_hands.IsHolding(args.User, ent.Owner) || ent.Comp.Used || TerminatingOrDeleted(target) ||
            EntityManager.IsQueuedForDeletion(target))
            return;

        if (ent.Comp.GenomeGraft is { } graft)
        {
            if (RewriteRecipient(null, args.User, target, graft.Record, graft.Transfer, graft.Covert) != "genetics-record-rewritten")
                return;

            args.Handled = true;
            ent.Comp.Used = true;
            QueueDel(ent);
            return;
        }

        if (ent.Comp.GuideSequence)
        {
            if (!CanEditSequence(target))
                return;

            var reference = GetGenome(target);
            SetSequenceIdentity(reference, GuideBarcode, Guid.Empty);
            reference.SequenceVariants.Clear();
            args.Handled = true;
            ent.Comp.Used = true;
            _logs.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(args.User)} applied the guide genome layout to {ToPrettyString(target)}");
            _popup.PopupEntity(Loc.GetString("genetics-guide-sequence-applied"), args.User, args.User);
            RefreshChamber(target);
            QueueDel(ent);
            return;
        }

        if (ent.Comp.Form is { } form)
        {
            args.Handled = true;
            var species = form.Species is { } speciesId ? _prototypes.Index(speciesId) : null;
            var sameForm = species != null
                ? CompOrNull<HumanoidAppearanceComponent>(target)?.Species.Id == species.ID
                : MetaData(target).EntityPrototype?.ID == form.Body.Id;
            var result = sameForm ? target : ChangeForm(target, form.Body, species);
            if (result is not { } transformed)
            {
                _popup.PopupEntity(Loc.GetString("genetics-form-failed"), args.User, args.User);
                return;
            }

            ent.Comp.Used = true;
            _logs.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(args.User)} injected a genetic form dose into {ToPrettyString(transformed)}");
            QueueDel(ent);
            return;
        }

        if (ent.Comp.Traits.Length == 0)
            return;

        var traits = new List<GeneticTraitPrototype>(ent.Comp.Traits.Length);
        foreach (var id in ent.Comp.Traits)
        {
            if (!_prototypes.TryIndex(id, out var trait))
                return;
            traits.Add(trait);
        }

        args.Handled = true;
        var genome = GetGenome(target);
        var trial = ent.Comp.TemporaryMinutes > 0;
        var renewal = trial && traits.Count == 1 && genome.Temporary.ContainsKey(traits[0].ID);
        if (!renewal && !CanIntroduce(target, genome, traits, ent.Comp.Transmitter))
        {
            var status = traits.Any(trait => !SupportsGene(target, trait))
                ? "genetics-dose-incompatible"
                : "genetics-dose-duplicate";
            _popup.PopupEntity(Loc.GetString(status), args.User, args.User);
            return;
        }

        if (!trial && InjectionMorph(target, genome, traits) is { } morph)
        {
            if (ChangeForm(target, morph, species: null) is not { } transformed)
            {
                _popup.PopupEntity(Loc.GetString("genetics-form-failed"), args.User, args.User);
                return;
            }

            target = transformed;
        }

        if (!renewal && !Introduce(target, traits, ent.Comp.Transmitter,
                ent.Comp.Traits.Select(id => ent.Comp.Circuits.GetValueOrDefault(id, GeneCircuit.Default)).ToArray()))
        {
            _popup.PopupEntity(Loc.GetString("genetics-dose-duplicate"), args.User, args.User);
            return;
        }

        if (trial)
        {
            foreach (var id in ent.Comp.Traits)
                ApplyTrial(target, genome, id, ent.Comp.TemporaryMinutes);
        }
        ent.Comp.Used = true;
        if (TryComp<GeneticsTransmitterComponent>(ent.Comp.Transmitter, out var controller))
            controller.Target = target;

        _logs.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.User)} introduced genetic traits {string.Join(", ", ent.Comp.Traits)} into {ToPrettyString(target)}");

        if (traits[0].Trigger == GeneticTrigger.Immediate)
            _popup.PopupEntity(Loc.GetString("genetics-dose-applied"), target);

        RefreshChamber(target);
        QueueDel(ent);
    }

    internal static (float Permanent, float Negative) TrialRisk(int doses, int distinct, int minutes)
    {
        var excess = Math.Max(0, doses - 1);
        var mix = Math.Max(0, distinct - 1);
        var prolonged = minutes >= 20 ? 1 : 0;
        return (Math.Min(1f, 0.25f * excess + 0.4f * prolonged),
            Math.Min(1f, 0.1f * excess + 0.2f * mix + 0.15f * prolonged));
    }

    internal void ApplyTrial(EntityUid patient, GenomeComponent genome, ProtoId<GeneticTraitPrototype> id, int minutes)
    {
        var now = _timing.CurTime;
        genome.Trials.RemoveAll(entry => now - entry.Time >= TimeSpan.FromMinutes(20));
        genome.Trials.Add((now, id));
        var end = genome.Temporary.GetValueOrDefault(id, now);
        var duration = TrialDuration(genome, id, minutes);
        var expiry = (end > now ? end : now) + duration;
        var risk = TrialRisk(genome.Trials.Count, genome.Trials.Select(entry => entry.Gene).Distinct().Count(),
            Math.Max(minutes, (int) (expiry - now).TotalMinutes));
        if (_random.Prob(risk.Permanent))
        {
            genome.Temporary.Remove(id);
            _popup.PopupEntity(Loc.GetString("genetics-trial-permanent", ("gene", Loc.GetString(_prototypes.Index(id).Name))), patient, patient);
        }
        else
            genome.Temporary[id] = expiry;

        if (!_random.Prob(risk.Negative))
            return;

        string[] penalties = ["GeneticsSlowFibers", "GeneticsMonochromacy", "GeneticsParacusia", "GeneticsVessels", "GeneticsHunger"];
        var candidates = penalties.Select(name => _prototypes.Index<GeneticTraitPrototype>(name))
            .Where(gene => gene.Load < 0 && !genome.GraftTraits.Contains(gene.ID) &&
                CanIntroduce(patient, genome, [gene], null)).ToArray();
        if (candidates.Length == 0)
            return;
        var mutation = _random.Pick(candidates);
        if (Introduce(patient, [mutation]))
            _popup.PopupEntity(Loc.GetString("genetics-trial-mutation", ("gene", Loc.GetString(mutation.Name))), patient, patient);
    }

    internal void StingMutations(EntityUid patient)
    {
        string[] penalties = ["GeneticsSlowFibers", "GeneticsMonochromacy", "GeneticsParacusia", "GeneticsVessels", "GeneticsHunger"];
        _random.Shuffle(penalties);
        var count = 0;
        foreach (var id in penalties)
        {
            var gene = _prototypes.Index<GeneticTraitPrototype>(id);
            if (gene.Load >= 0 || !Introduce(patient, [gene]))
                continue;

            _popup.PopupEntity(Loc.GetString("genetics-trial-mutation", ("gene", Loc.GetString(gene.Name))), patient, patient);
            if (++count == 2)
                break;
        }
    }

    private EntProtoId? InjectionMorph(EntityUid patient, GenomeComponent genome, IReadOnlyList<GeneticTraitPrototype> traits)
    {
        if (AnimalForm(patient) is not { } form)
            return null;

        var injected = traits.Where(trait => trait.Trigger == GeneticTrigger.Immediate).Select(trait => trait.ID).ToHashSet();
        foreach (var reaction in _prototypes.EnumeratePrototypes<GeneticInjectionMorphPrototype>())
        {
            if (reaction.Forms.Any(source => source.Id == form.ID) &&
                reaction.Genes.Any(gene => injected.Contains(gene.Id)) &&
                reaction.Genes.All(gene => injected.Contains(gene.Id) || genome.Phenotypes.Contains(gene)))
                return _prototypes.Index(reaction.Result).Animal;
        }

        return null;
    }

    private void OnTransmit(Entity<GeneticsTransmitterComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || ent.Comp.Used)
            return;

        args.Handled = true;
        if (ent.Comp.Target is not { } target || TerminatingOrDeleted(target) || !IsSubject(target) ||
            !TryComp<GenomeComponent>(target, out var genome))
        {
            _popup.PopupEntity(Loc.GetString("genetics-signal-missing"), args.User, args.User);
            return;
        }

        var source = _transform.GetMapCoordinates(args.User);
        var destination = _transform.GetMapCoordinates(target);
        if (source.MapId != destination.MapId || Vector2.DistanceSquared(source.Position, destination.Position) > 324 ||
            !ExpressLatent((target, genome), GeneticTrigger.Signal, ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("genetics-signal-failed"), args.User, args.User);
            return;
        }

        ent.Comp.Used = true;
        _popup.PopupEntity(Loc.GetString("genetics-signal-sent"), args.User, args.User);
        RefreshChamber(target);
        QueueDel(ent);
    }
}
