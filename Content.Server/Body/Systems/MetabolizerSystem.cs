using System.Collections.Generic;
using Content.Server.Body.Components;
using Content.Server.DeadSpace.Hooligan.Objectives; // DS14
using Content.Shared.DeadSpace.Lavaland.Components; // DS14
using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Prototypes;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityConditions;
using Content.Shared.EntityConditions.Conditions;
using Content.Shared.EntityConditions.Conditions.Body;
using Content.Shared.EntityEffects;
using Content.Shared.EntityEffects.Effects.Body;
using Content.Shared.EntityEffects.Effects.Solution;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Body.Systems;

/// <inheritdoc/>
public sealed partial class MetabolizerSystem : SharedMetabolizerSystem
{
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private SharedEntityConditionsSystem _entityConditions = default!;
    [Dependency] private SharedEntityEffectsSystem _entityEffects = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainerSystem = default!;
    [Dependency] private BodySystem _bodySystem = default!; // DS14 - #45152 metabolism lookup adaptation
    private EntityQuery<OrganComponent> _organQuery;
    private EntityQuery<LavalandFaunaComponent> _faunaQuery; // DS14
    private EntityQuery<BloodstreamComponent> _bloodstreamQuery; // DS14
    private EntityQuery<SolutionContainerManagerComponent> _solutionQuery;
    private static readonly ProtoId<MetabolismGroupPrototype> Gas = "Gas";
    private static readonly ProtoId<MetabolismGroupPrototype> Narcotic = "Narcotic"; // DS14

    // DS14-start
    private readonly PriorityQueue<ScheduledMetabolizer, TimeSpan> _scheduledMetabolizers = new();
    private readonly List<EntityUid> _rescheduleMetabolizers = [];
    private readonly List<ReagentQuantity> _reagentScratch = [];
    private readonly List<ReagentId> _excludedScratch = []; //DS-14
    // DS14-end

    public override void Initialize()
    {
        base.Initialize();

        _organQuery = GetEntityQuery<OrganComponent>();
        _bloodstreamQuery = GetEntityQuery<BloodstreamComponent>(); // DS14
        _faunaQuery = GetEntityQuery<LavalandFaunaComponent>(); // DS14
        _solutionQuery = GetEntityQuery<SolutionContainerManagerComponent>();

        SubscribeLocalEvent<MetabolizerComponent, ComponentInit>(OnMetabolizerInit);
        // DS14-start
        SubscribeLocalEvent<MetabolizerComponent, ComponentShutdown>(OnMetabolizerShutdown);
        SubscribeLocalEvent<MetabolizerComponent, EntityUnpausedEvent>(OnMetabolizerUnpaused);
        // DS14-end
        SubscribeLocalEvent<MetabolizerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MetabolizerComponent, ApplyMetabolicMultiplierEvent>(OnApplyMetabolicMultiplier);
    }

    private void OnMapInit(Entity<MetabolizerComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _gameTiming.CurTime + ent.Comp.AdjustedUpdateInterval * _random.NextDouble(); // DS14
        ScheduleMetabolizer(ent); // DS14
    }

    private void OnMetabolizerInit(Entity<MetabolizerComponent> entity, ref ComponentInit args)
    {
        if (!entity.Comp.SolutionOnBody)
        {
            _solutionContainerSystem.EnsureSolution(entity.Owner, entity.Comp.SolutionName, out _);
        }
        else if (_organQuery.CompOrNull(entity)?.Body is { } body)
        {
            _solutionContainerSystem.EnsureSolution(body, entity.Comp.SolutionName, out _);
        }
    }

    private void OnApplyMetabolicMultiplier(Entity<MetabolizerComponent> ent, ref ApplyMetabolicMultiplierEvent args)
    {
        ent.Comp.UpdateIntervalMultiplier = args.Multiplier;
        ScheduleMetabolizer(ent); // DS14
    }

    // DS14-start
    private void OnMetabolizerShutdown(Entity<MetabolizerComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.ScheduleToken++;
    }

    private void OnMetabolizerUnpaused(Entity<MetabolizerComponent> ent, ref EntityUnpausedEvent args)
    {
        ent.Comp.NextUpdate += args.PausedTime;
        ScheduleMetabolizer(ent);
    }
    // DS14-end

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // DS14-start
        var curTime = _gameTiming.CurTime;
        _rescheduleMetabolizers.Clear();

        while (_scheduledMetabolizers.TryPeek(out var scheduled, out var nextUpdate) && nextUpdate <= curTime)
        {
            _scheduledMetabolizers.Dequeue();

            if (!TryComp<MetabolizerComponent>(scheduled.Uid, out var metab)
                || metab.ScheduleToken != scheduled.Token
                || Paused(scheduled.Uid))
                continue;

            if (curTime < metab.NextUpdate)
            {
                _rescheduleMetabolizers.Add(scheduled.Uid);
                continue;
            }

            metab.NextUpdate += metab.AdjustedUpdateInterval;
            TryMetabolize((scheduled.Uid, metab)); //DS-14

            //DS-14 start
            if (metab.ScheduleToken != scheduled.Token)
                continue;

            if (metab.NextUpdate > curTime)
                ScheduleMetabolizer((scheduled.Uid, metab));
            else
                _rescheduleMetabolizers.Add(scheduled.Uid);
            //DS-14 end
        }

        foreach (var uid in _rescheduleMetabolizers)
        {
            if (TryComp<MetabolizerComponent>(uid, out var metab) && !Paused(uid))
                ScheduleMetabolizer((uid, metab));
        }
        // DS14-end
    }

    // DS14-start
    private void ScheduleMetabolizer(Entity<MetabolizerComponent> ent)
    {
        ent.Comp.ScheduleToken++;
        _scheduledMetabolizers.Enqueue(new ScheduledMetabolizer(ent.Owner, ent.Comp.ScheduleToken), ent.Comp.NextUpdate);
    }
    // DS14-end

    private void TryMetabolize(Entity<MetabolizerComponent, OrganComponent?, SolutionContainerManagerComponent?> ent)
    {
        _organQuery.Resolve(ent, ref ent.Comp2, logMissing: false);

        //DS-14 start
        if (ent.Comp2?.Body is { } owner)
        {
            if (_faunaQuery.HasComp(owner))
                return;

            if (ent.Comp1.SolutionOnBody && _bloodstreamQuery.TryComp(owner, out var blood) &&
                ent.Comp1.SolutionName == blood.BloodSolutionName &&
                blood.BloodSolution is { } cached && !cached.Comp.Deleted &&
                cached.Comp.Solution.Contents is [var only] &&
                blood.BloodReferenceSolution.Contents is [var reference] &&
                only.Reagent == reference.Reagent)
                return;
        }
        //DS-14 end

        // First step is get the solution we actually care about
        var solutionName = ent.Comp1.SolutionName;
        Solution? solution = null;
        Entity<SolutionComponent>? soln = default!;
        EntityUid? solutionEntityUid = null;

        if (ent.Comp1.SolutionOnBody)
        {
            if (ent.Comp2?.Body is { } body)
            {
                if (!_solutionQuery.Resolve(body, ref ent.Comp3, logMissing: false))
                    return;

                _solutionContainerSystem.TryGetSolution((body, ent.Comp3), solutionName, out soln, out solution);
                solutionEntityUid = body;
            }
        }
        else
        {
            if (!_solutionQuery.Resolve(ent, ref ent.Comp3, logMissing: false))
                return;

            _solutionContainerSystem.TryGetSolution((ent, ent), solutionName, out soln, out solution);
            solutionEntityUid = ent;
        }

        if (solutionEntityUid is null
            || soln is null
            || solution is null
            || solution.Contents.Count == 0)
        {
            return;
        }

        // DS14-start
        if (ent.Comp1.MetabolismGroups is null && !ent.Comp1.RemoveEmpty)
            return;

        //DS-14 start
        List<ReagentId>? excludedReagents = null;
        if (_bloodstreamQuery.HasComp(solutionEntityUid.Value))
        {
            _excludedScratch.Clear();
            var ev = new MetabolismExclusionEvent(_excludedScratch);
            RaiseLocalEvent(solutionEntityUid.Value, ref ev);
            excludedReagents = ev.Reagents;
            if (solution.Contents.Count == 1 && excludedReagents.Contains(solution.Contents[0].Reagent))
                return;
        }

        _reagentScratch.Clear();
        _reagentScratch.AddRange(solution.Contents);
        _random.Shuffle(_reagentScratch);
        //DS-14 end

        bool isDead = _mobStateSystem.IsDead(solutionEntityUid.Value);
        var actualEntity = ent.Comp2?.Body ?? solutionEntityUid.Value;
        var metabolismGroups = ent.Comp1.MetabolismGroups;
        var solutionChanged = false;
        // DS14-end

        int reagents = 0;
        foreach (var (reagent, quantity) in _reagentScratch) // DS14
        {
            //DS-14 start
            if (excludedReagents?.Contains(reagent) == true ||
                !_prototypeManager.TryIndex<ReagentPrototype>(reagent.Prototype, out var proto))
                continue;
            //DS-14 end

            var mostToRemove = FixedPoint2.Zero;
            if (proto.Metabolisms is null)
            {
                if (ent.Comp1.RemoveEmpty)
                {
                    // DS14-start
                    if (reagent.Prototype.StartsWith("GraftCells"))
                        continue;

                    var removed = solution.RemoveReagent(reagent, FixedPoint2.New(1));
                    solutionChanged |= removed > FixedPoint2.Zero;
                    // DS14-end
                }

                continue;
            }

            // we're done here entirely if this is true
            if (reagents >= ent.Comp1.MaxReagentsProcessable)
                break; // DS14

            // loop over all our groups and see which ones apply
            if (metabolismGroups is null) // DS14
                continue;

            // TODO: Kill MetabolismGroups!
            foreach (var group in metabolismGroups) // DS14
            {
                if (!proto.Metabolisms.TryGetValue(group.Id, out var entry))
                    continue;

                var rate = entry.MetabolismRate * group.MetabolismRateModifier;

                // Remove $rate, as long as there's enough reagent there to actually remove that much
                mostToRemove = FixedPoint2.Clamp(rate, 0, quantity);

                var scale = (float) mostToRemove;

                // TODO: This is a very stupid workaround to lungs heavily relying on scale = reagent quantity. Needs lung and metabolism refactors to remove.
                // TODO: Lungs just need to have their scale be equal to the mols consumed, scale needs to be not hardcoded either and configurable per metabolizer...
                if (group.Id != Gas)
                    scale /= (float) entry.MetabolismRate;

                // if it's possible for them to be dead, and they are,
                // then we shouldn't process any effects, but should probably
                // still remove reagents
                if (isDead && !proto.WorksOnTheDead)
                    continue;

                // do all effects, if conditions apply
                foreach (var effect in entry.Effects)
                {
                    if (scale < effect.MinScale)
                        continue;

                    if (effect.Probability < 1.0f && !_random.Prob(effect.Probability))
                        continue;

                    // See if conditions apply
                    if (effect.Conditions != null && !CanMetabolizeEffect(actualEntity, ent, soln.Value, effect.Conditions))
                        continue;

                    ApplyEffect(effect);

                }

                // TODO: We should have to do this with metabolism. ReagentEffect struct needs refactoring and so does metabolism!
                void ApplyEffect(EntityEffect effect)
                {
                    if (effect is Oxygenate && group.Id == Gas)
                        return; //DS-14

                    switch (effect)
                    {
                        case ModifyLungGas:
                            _entityEffects.ApplyEffect(ent, effect, scale);
                            break;
                        case AdjustReagent:
                            _entityEffects.ApplyEffect(soln.Value, effect, scale);
                            break;
                        default:
                            _entityEffects.ApplyEffect(actualEntity, effect, scale);
                            break;
                    }
                }
            }

            // remove a certain amount of reagent
            if (mostToRemove > FixedPoint2.Zero)
            {
                // DS14-start
                var removed = solution.RemoveReagent(reagent, mostToRemove);

                if (removed > FixedPoint2.Zero)
                {
                    solutionChanged = true;

                    // We have processed a reagant, so count it towards the cap
                    reagents += 1;

                    if (proto.Metabolisms.ContainsKey(Narcotic))
                    {
                        var drugEv = new HooliganDrugConsumedEvent(actualEntity, removed);
                        RaiseLocalEvent(ref drugEv);
                    }
                }
                // DS14-end
            }
        }

        // DS14-start
        _reagentScratch.Clear();

        if (solutionChanged)
            _solutionContainerSystem.UpdateChemicals(soln.Value);
        // DS14-end
    }

    private readonly record struct ScheduledMetabolizer(EntityUid Uid, uint Token); // DS14

    /// <summary>
    /// Public API to check if a certain metabolism effect can be applied to an entity.
    /// TODO: With metabolism refactor make this logic smarter and unhardcode the old hardcoding entity effects used to have for metabolism!
    /// </summary>
    /// <param name="body">The body metabolizing the effects</param>
    /// <param name="organ">The organ doing the metabolizing</param>
    /// <param name="solution">The solution we are metabolizing from</param>
    /// <param name="conditions">The conditions that need to be met to metabolize</param>
    /// <returns>True if we can metabolize! False if we cannot!</returns>
    public bool CanMetabolizeEffect(EntityUid body, EntityUid organ, Entity<SolutionComponent> solution, EntityCondition[] conditions)
    {
        foreach (var condition in conditions)
        {
            switch (condition)
            {
                // Need specific handling of specific conditions since Metabolism is funny like that.
                // TODO: MetabolizerTypes should be handled well before this stage by metabolism itself.
                case MetabolizerTypeCondition:
                    if (_entityConditions.TryCondition(organ, condition))
                        continue;
                    break;
                case ReagentCondition:
                    if (_entityConditions.TryCondition(solution, condition))
                        continue;
                    break;
                default:
                    if (_entityConditions.TryCondition(body, condition))
                        continue;
                    break;
            }

            return false;
        }

        return true;
    }

    // DS14-Start - #45152 adaptation for the server-side metabolism architecture
    public bool HasMetabolizer(
        Entity<MetabolizerComponent?> targetOrgan,
        ProtoId<MetabolizerTypePrototype> targetMetabolizer)
    {
        if (!Resolve(targetOrgan.Owner, ref targetOrgan.Comp, false))
            return false;

        return targetOrgan.Comp.MetabolizerTypes?.Contains(targetMetabolizer) == true;
    }

    public bool BodyHasMetabolizer(EntityUid targetBody, ProtoId<MetabolizerTypePrototype> targetMetabolizer)
    {
        foreach (var organ in _bodySystem.GetBodyOrgans(targetBody))
        {
            if (TryComp<MetabolizerComponent>(organ.Id, out var metabolizer) &&
                HasMetabolizer((organ.Id, metabolizer), targetMetabolizer))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Adds a metabolizer type to every metabolizing organ in a body.
    /// </summary>
    public void AddMetabolizerToBody(EntityUid targetBody, ProtoId<MetabolizerTypePrototype> metabolizerType)
    {
        foreach (var organ in _bodySystem.GetBodyOrgans(targetBody))
        {
            if (!TryComp<MetabolizerComponent>(organ.Id, out var metabolizer))
                continue;

            metabolizer.MetabolizerTypes ??= [];
            metabolizer.MetabolizerTypes.Add(metabolizerType);
        }
    }
    // DS14-End
}
