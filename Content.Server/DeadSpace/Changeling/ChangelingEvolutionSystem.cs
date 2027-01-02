// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Genetics;
using Content.Server.Popups;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Body.Components;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.Serialization.Manager;
using Content.Shared.Objectives.Components;
using Content.Shared.RetractableItemAction;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Changeling;

public sealed partial class ChangelingEvolutionSystem : EntitySystem
{
    private static readonly ChangelingForm[] MainForms =
    [
        ChangelingForm.Envy, ChangelingForm.Greed, ChangelingForm.Wrath, ChangelingForm.Lust,
        ChangelingForm.Sloth, ChangelingForm.Hunger, ChangelingForm.Pride,
    ];

    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private RetractableItemActionSystem _retractable = default!;

    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private ISerializationManager _serialization = default!;

    private static readonly EntProtoId DosePrototype = "ChangelingLocusDose";
    private static readonly EntProtoId GenomeAction = "ActionChangelingGenome";
    private static readonly EntProtoId WormGenomeAction = "ActionChangelingWormGenome";
    private static readonly EntProtoId EscapeActionProto = "ActionChangelingEscape";
    private static readonly EntProtoId DrainGenomeAction = "ActionChangelingDrainGenome";
    private static readonly EntProtoId QuickFormAction = "ActionChangelingQuickForm";
    private static readonly SoundSpecifier ShiftSound = new SoundCollectionSpecifier("ChangelingTransformAttempt");
    private TimeSpan _nextCarrierCheck;

    public override void Initialize()
    {
        SubscribeLocalEvent<ChangelingEvolutionComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ChangelingEvolutionComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingGenomeActionEvent>(OnGenomeAction);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingQuickFormActionEvent>(OnQuickForm);
        SubscribeLocalEvent<ChangelingEvolutionComponent, BoundUIOpenedEvent>(OnUiOpen);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingGenomeMessage>(OnGenomeCommand);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingGenomeDoAfterEvent>(OnGenomeFinished);
        SubscribeLocalEvent<ChangelingGenomeObjectiveComponent, ObjectiveGetProgressEvent>(OnObjective);
        SubscribeLocalEvent<ChangelingLocusDoseComponent, UseInHandEvent>(OnDoseUse);
        InitializeFeeding();
        InitializeMorphs();
        InitializePowers();
    }

    private void OnStartup(Entity<ChangelingEvolutionComponent> ent, ref ComponentStartup args)
    {
        if (ChangelingSkills.IsIpc(EntityManager, ent))
        {
            RemCompDeferred<ChangelingEvolutionComponent>(ent);
            return;
        }

        if (ent.Comp.Worm || !HasComp<ChangelingMorphComponent>(ent))
            _actions.AddAction(ent, ref ent.Comp.GenomeAction,
                ent.Comp.Worm ? WormGenomeAction : GenomeAction);
        var ui = EnsureComp<UserInterfaceComponent>(ent);
        _ui.SetUi((ent, ui), ChangelingEvolutionUi.Key, new InterfaceData("ChangelingGenomeBoundUserInterface"));
        _ui.SetUi((ent, ui), ChangelingEvolutionUi.Quick, new InterfaceData("ChangelingQuickFormBoundUserInterface"));
        if (!ent.Comp.Dragon && !ent.Comp.Worm)
            _actions.AddAction(ent, ref ent.Comp.EscapeAction, EscapeActionProto);
        if (!HasComp<ChangelingMorphComponent>(ent) && TryGenome(ent, out _, out var genome))
            BindBody(ent, genome);
    }

    private void OnGenomeAction(Entity<ChangelingEvolutionComponent> ent, ref ChangelingGenomeActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !TryGenome(ent, out _, out _))
            return;

        if (ent.Comp.Worm && !_mobs.IsAlive(ent) && !_mobs.IsCritical(ent))
            return;

        if (_ui.IsUiOpen(ent.Owner, ChangelingEvolutionUi.Key, ent.Owner))
        {
            _ui.CloseUi(ent.Owner, ChangelingEvolutionUi.Key, ent.Owner);
            args.Handled = true;
            return;
        }

        args.Handled = _ui.TryOpenUi(ent.Owner, ChangelingEvolutionUi.Key, ent.Owner);
    }

    private void OnUiOpen(Entity<ChangelingEvolutionComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey is ChangelingEvolutionUi && args.Actor == ent.Owner && TryGenome(ent, out _, out var genome))
            Refresh(ent, genome);
    }

    private void OnQuickForm(Entity<ChangelingEvolutionComponent> ent, ref ChangelingQuickFormActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !TryGenome(ent, out _, out var genome) ||
            genome.Primary == null || ent.Comp.Worm || HasComp<ChangelingMorphComponent>(ent) ||
            !_mobs.IsAlive(ent) && !genome.Forms.Contains(ChangelingForm.Greed))
            return;

        if (_ui.IsUiOpen(ent.Owner, ChangelingEvolutionUi.Quick, ent.Owner))
        {
            _ui.CloseUi(ent.Owner, ChangelingEvolutionUi.Quick, ent.Owner);
            args.Handled = true;
            return;
        }

        args.Handled = _ui.TryOpenUi(ent.Owner, ChangelingEvolutionUi.Quick, ent.Owner);
    }

    private bool TryGenome(EntityUid body, out EntityUid mindId, out ChangelingGenomeComponent genome)
    {
        genome = default!;
        if (!_mind.TryGetMind(body, out mindId, out var mind) || mind.OwnedEntity != body ||
            ChangelingSkills.IsIpc(EntityManager, body))
            return false;

        genome = EnsureComp<ChangelingGenomeComponent>(mindId);
        return true;
    }

    private void Refresh(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        var forms = genome.Forms.Contains(ChangelingForm.Honk) ? MainForms.Append(ChangelingForm.Honk) : MainForms.AsEnumerable();
        var genes = forms.Select(form => new ChangelingGeneEntry(form, genome.Forms.Contains(form),
            genome.Samples.Contains(form), genome.KnownDonors.GetValueOrDefault(form))).ToArray();
        var morphs = genome.Forms.Contains(ChangelingForm.Envy) && !ent.Comp.Dragon && !ent.Comp.Worm && !HasComp<ChangelingMorphComponent>(ent)
            ? ListMorphs(genome)
            : [];
        var vitals = EnsureComp<ChangelingVitalsComponent>(ent);
        vitals.BeamMeals = genome.BeamMeals;
        vitals.Animals = morphs;
        vitals.Masquerade = Paired(genome, ChangelingPair.Masquerade);
        vitals.Shell = HasComp<ChangelingCarapaceComponent>(ent);
        Dirty(ent, vitals);
        var state = new ChangelingGenomeState(genome.Primary, genes, morphs,
            MainForms.Count(genome.Forms.Contains), Biomass(ent), ent.Comp.Worm ? ChangelingGenomeComponent.RegrowCost : 0,
            !ent.Comp.Worm && HasComp<ChangelingMorphComponent>(ent),
            CompOrNull<ChangelingMonstrosityComponent>(ent)?.CurrentDrain ?? -1, genome.UltimateReady,
            genome.Profile.Pair, Faces(ent, genome), genome.Profile.Face is { } face ? GetNetEntity(face).ToString() : null,
            CompOrNull<ChangelingJobMaskComponent>(ent)?.Icon);
        _ui.SetUiState(ent.Owner, ChangelingEvolutionUi.Key, state);
        if (ent.Comp.QuickAction != null)
            _ui.SetUiState(ent.Owner, ChangelingEvolutionUi.Quick, state);
    }

    private void OnGenomeCommand(Entity<ChangelingEvolutionComponent> ent, ref ChangelingGenomeMessage args)
    {
        var fromDisguises = args.UiKey is Content.Shared.Changeling.Systems.ChangelingTransformUiKey.Key &&
            args.Command == ChangelingGenomeCommand.Morph;
        if (args.Morph is { Length: > 80 } ||
            args.Actor != ent.Owner || args.UiKey is not ChangelingEvolutionUi.Key && !fromDisguises ||
            !TryGenome(ent, out var mind, out var genome) || !CanOperate(ent, args.Command, args.Form, args.Morph, genome))
            return;

        if (args.Command == ChangelingGenomeCommand.JobIcon)
        {
            var selected = args.Morph;
            if (!TryComp<ChangelingJobMaskComponent>(ent, out var mask) ||
                selected != null && !_prototypes.EnumeratePrototypes<Content.Shared.Roles.JobPrototype>()
                    .Any(job => job.Icon.Id == selected))
                return;

            mask.Icon = selected;
            Dirty(ent.Owner, mask);
            Refresh(ent, genome);
            return;
        }

        if (args.Command is ChangelingGenomeCommand.Pair or ChangelingGenomeCommand.Face)
        {
            ConfigurePair(ent, genome, args.Command, args.Morph);
            Refresh(ent, genome);
            return;
        }

        if (args.Command == ChangelingGenomeCommand.Select && genome.Primary == null)
        {
            genome.Forms.Add(args.Form);
            AssignCarriers(ent, mind, genome, args.Form);
            genome.Primary = args.Form;
            ExpressGenes(ent, genome);
            return;
        }

        BeginGenomeChange(ent, args.Command, args.Form, args.Morph);
    }

    private bool BeginGenomeChange(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeCommand command,
        ChangelingForm form, string? morph)
    {
        var duration = ent.Comp.Worm
            ? (_mobs.IsCritical(ent) ? 10 : 5)
            : command == ChangelingGenomeCommand.Implant ? 1.25 : 0.8;
        var action = new DoAfterArgs(EntityManager, ent.Owner, TimeSpan.FromSeconds(duration),
            new ChangelingGenomeDoAfterEvent(command, form, morph), ent.Owner)
        {
            BreakOnMove = ent.Comp.Worm,
            BreakOnDamage = true,
            DamageThreshold = ent.Comp.Worm ? 0 : 1,
            DuplicateCondition = DuplicateConditions.SameEvent,
            RequireCanInteract = false,
        };
        if (!_doAfter.TryStartDoAfter(action))
            return false;
        _audio.PlayPvs(ShiftSound, ent.Owner);
        return true;
    }

    private bool CanOperate(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeCommand command,
        ChangelingForm form, string? morph, ChangelingGenomeComponent genome)
    {
        if ((!_mobs.IsAlive(ent) && !(ent.Comp.Worm && _mobs.IsCritical(ent))) ||
            _containers.IsEntityOrParentInContainer(ent.Owner))
            return false;

        if (ent.Comp.Worm)
            return command == ChangelingGenomeCommand.Select && genome.Forms.Contains(form) &&
                Biomass(ent) >= ChangelingGenomeComponent.RegrowCost;

        if (HasComp<ChangelingMorphComponent>(ent))
            return command == ChangelingGenomeCommand.Revert;

        return command switch
        {
            ChangelingGenomeCommand.JobIcon => genome.Forms.Contains(ChangelingForm.Envy),
            ChangelingGenomeCommand.Pair or ChangelingGenomeCommand.Face => !ent.Comp.Dragon && genome.Primary != null,
            ChangelingGenomeCommand.Select => genome.Primary == null && MainForms.Contains(form),
            ChangelingGenomeCommand.Implant => genome.Primary != null && genome.Samples.Contains(form) && !genome.Forms.Contains(form),
            ChangelingGenomeCommand.Morph => genome.Forms.Contains(ChangelingForm.Envy) && CanMorph(ent, morph, genome),
            _ => false,
        };
    }

    private void OnGenomeFinished(Entity<ChangelingEvolutionComponent> ent, ref ChangelingGenomeDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !TryGenome(ent, out _, out var genome) ||
            !CanOperate(ent, args.Command, args.Form, args.Morph, genome))
            return;

        args.Handled = true;
        switch (args.Command)
        {
            case ChangelingGenomeCommand.Select when ent.Comp.Worm:
                Regrow(ent, genome);
                break;
            case ChangelingGenomeCommand.Implant:
                genome.Samples.Remove(args.Form);
                genome.Forms.Add(args.Form);
                ChangeReserve(ent, 10);
                ExpressGenes(ent, genome);
                _popup.PopupEntity(Loc.GetString("changeling-implanted", ("form", FormName(args.Form))), ent.Owner, ent.Owner);
                break;
            case ChangelingGenomeCommand.Morph:
                EnterMorph(ent, genome, args.Morph!);
                break;
            case ChangelingGenomeCommand.Revert:
                RevertMorph(ent, genome);
                break;
        }
    }

    private void ExpressGenes(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (genome.Primary is not { } primary || ent.Comp.Worm || HasComp<ChangelingMorphComponent>(ent))
            return;

        if (ent.Comp.Expressed.Count == 0)
        {
            _genetics.AlignChangelingGenome(ent.Owner, primary.ToString());
            _actions.AddAction(ent, ref ent.Comp.QuickAction, QuickFormAction);
        }

        foreach (var form in genome.Forms)
        {
            if (ent.Comp.Expressed.Add(form))
                GrantGene(ent, genome, form);
        }

        if (CanDrainGenome(genome))
        {
            if (ent.Comp.DrainAction == null)
                _actions.AddAction(ent, ref ent.Comp.DrainAction, DrainGenomeAction);
        }
        else
            RemoveGenomeDrain(ent);

        ApplyMagic(ent, genome);
        Refresh(ent, genome);
    }

    private void GrantGene(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, ChangelingForm form)
    {
        if (form == ChangelingForm.Sloth)
        {
            EnsureComp<ChangelingHeavyHaulComponent>(ent);
            _movement.RefreshMovementSpeedModifiers(ent);
        }
        var loadout = _prototypes.EnumeratePrototypes<ChangelingFormPrototype>().Single(p => p.Form == form);
        foreach (var grant in loadout.Grants)
        {
            var prototype = _prototypes.Index(grant);
            var missing = prototype.Components
                .Where(entry => entry.Key is not ("MetaData" or "Transform") &&
                    !HasComp(ent, entry.Value.Component.GetType()))
                .Select(entry => entry.Value.Component.GetType()).ToArray();
            EntityManager.AddComponents(ent, prototype, removeExisting: false);
            foreach (var type in missing)
                if (TryComp(ent, type, out var granted))
                    ent.Comp.FormComponents.Add(granted);
        }

        foreach (var prototype in loadout.Actions)
        {
            EntityUid? action = null;
            if (_actions.AddAction(ent, ref action, prototype) && action is { } uid)
            {
                ent.Comp.FormActions.Add(uid);
                if (ChangelingSkills.UltimateCost(prototype.Id) > 0)
                    SetUltimateCooldown(uid, prototype.Id, genome);
                else if (genome.FormCooldowns.Remove(prototype, out var cooldown) && cooldown.End > _timing.CurTime)
                    _actions.SetCooldown(uid, cooldown.Start, cooldown.End);
            }
        }
    }

    private void ClearForm(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent? genome = null)
    {
        ent.Comp.Expressed.Clear();
        RemoveGenomeDrain(ent);
        if (ent.Comp.QuickAction is { } wheel)
        {
            _actions.RemoveAction(ent.Owner, wheel);
            QueueDel(wheel);
            ent.Comp.QuickAction = null;
        }
        ClearPowers(ent);
        foreach (var action in ent.Comp.FormActions)
        {
            if (genome != null && TryComp<ActionComponent>(action, out var previous) && previous.Cooldown is { } cooldown &&
                cooldown.End > _timing.CurTime && MetaData(action).EntityPrototype is { } prototype)
                genome.FormCooldowns[prototype.ID] = cooldown;
            if (TryComp<RetractableItemActionComponent>(action, out var retractable) &&
                retractable.ActionItemUid is { } item && _hands.IsHolding(ent.Owner, item))
                _retractable.RetractRetractableItem(ent.Owner, item, (action, retractable));
            _actions.RemoveAction(ent.Owner, action);
            QueueDel(action);
        }
        ent.Comp.FormActions.Clear();
        foreach (var component in ent.Comp.FormComponents)
            if (!component.Deleted)
                RemComp(ent, component);
        ent.Comp.FormComponents.Clear();
    }

    private void OnObjective(Entity<ChangelingGenomeObjectiveComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = TryComp<ChangelingGenomeComponent>(args.MindId, out var genome)
            ? MainForms.Count(genome.Forms.Contains) / (float) ChangelingGenomeComponent.GeneCount
            : 0;
    }

    private void AssignCarriers(EntityUid body, EntityUid mind, ChangelingGenomeComponent genome, ChangelingForm first)
    {
        var candidates = AvailableCarriers(body, genome);
        var forms = MainForms.Where(form => form != first && !genome.Forms.Contains(form)).ToList();
        _random.Shuffle(forms);
        var index = 0;
        foreach (var form in forms)
        {
            if (index < candidates.Count)
            {
                AssignCarrier(genome, candidates[index++], form);
                continue;
            }

            SpawnUnassignedLocus(body, mind, form);
        }
    }

    private List<(EntityUid Mind, EntityUid Body)> AvailableCarriers(EntityUid body, ChangelingGenomeComponent genome)
    {
        var candidates = new List<(EntityUid Mind, EntityUid Body)>();
        var standIns = new List<(EntityUid Mind, EntityUid Body)>();
        var query = EntityQueryEnumerator<HumanoidAppearanceComponent>();
        while (query.MoveNext(out var candidate, out var appearance))
        {
            if (appearance.Species == "IPC" || candidate == body || HasComp<ChangelingEvolutionComponent>(candidate) || !_mobs.IsAlive(candidate) ||
                !HasComp<BloodstreamComponent>(candidate) || EntityManager.IsQueuedForDeletion(candidate) ||
                Transform(candidate).MapID != Transform(body).MapID || genome.DonorBodies.ContainsValue(candidate) ||
                HasComp<Content.Shared.Changeling.Components.ChangelingStoredIdentityComponent>(candidate) ||
                HasComp<ChangelingHonkDoubleComponent>(candidate) || HasComp<CryostorageContainedComponent>(candidate) ||
                _containers.IsEntityOrParentInContainer(candidate))
                continue;

            if (_mind.TryGetMind(candidate, out var carrier, out var carrierMind) && carrierMind.UserId != null)
            {
                if (!genome.Donors.ContainsKey(carrier))
                    candidates.Add((carrier, candidate));
            }
            else
                standIns.Add((candidate, candidate));
        }
        _random.Shuffle(candidates);
        standIns.Sort((x, y) => Vector2.DistanceSquared(_transform.GetWorldPosition(x.Body), _transform.GetWorldPosition(body))
            .CompareTo(Vector2.DistanceSquared(_transform.GetWorldPosition(y.Body), _transform.GetWorldPosition(body))));
        candidates.AddRange(standIns);
        return candidates;
    }

    private static void AssignCarrier(ChangelingGenomeComponent genome, (EntityUid Mind, EntityUid Body) donor,
        ChangelingForm form)
    {
        genome.Donors.Add(donor.Mind, form);
        genome.DonorBodies.Add(donor.Mind, donor.Body);
    }

    private void SpawnUnassignedLocus(EntityUid body, EntityUid mind, ChangelingForm form)
    {
        var lab = EntityQueryEnumerator<GeneticsWorkbenchComponent>();
        var location = Transform(body).Coordinates;
        while (lab.MoveNext(out var machine, out _))
        {
            if (Transform(machine).MapID != Transform(body).MapID)
                continue;
            location = Transform(machine).Coordinates;
            break;
        }
        SpawnDose(location, new Dictionary<EntityUid, ChangelingForm> { [mind] = form });
    }

    private void UpdateCarriers(TimeSpan now)
    {
        if (now < _nextCarrierCheck)
            return;
        _nextCarrierCheck = now + TimeSpan.FromSeconds(2);

        var genomes = AllEntityQuery<ChangelingGenomeComponent, MindComponent>();
        while (genomes.MoveNext(out var mind, out var genome, out var owner))
        {
            if (genome.Donors.Count == 0 || owner.OwnedEntity is not { } body || TerminatingOrDeleted(body) ||
                !TryComp<ChangelingEvolutionComponent>(body, out var evolution))
                continue;

            var lost = genome.Donors.Where(entry => !HasCarrierBody(genome, entry.Key)).ToArray();
            foreach (var (carrier, form) in lost)
            {
                genome.Donors.Remove(carrier);
                genome.DonorBodies.Remove(carrier);
                if (genome.Forms.Contains(form) || genome.Samples.Contains(form))
                    continue;

                genome.KnownDonors.Remove(form);
                var candidates = AvailableCarriers(body, genome);
                if (candidates.Count > 0)
                    AssignCarrier(genome, candidates[0], form);
                else
                    SpawnUnassignedLocus(body, mind, form);
            }

            if (lost.Length > 0)
                Refresh((body, evolution), genome);
        }
    }

    private bool HasCarrierBody(ChangelingGenomeComponent genome, EntityUid carrier)
    {
        if (genome.DonorBodies.TryGetValue(carrier, out var original) && IsRecoverableCarrier(original) && !HasComp<ChangelingEvolutionComponent>(original))
            return true;

        if (!TryComp<MindComponent>(carrier, out var mind) || mind.OwnedEntity is not { } body || !IsRecoverableCarrier(body) || HasComp<ChangelingEvolutionComponent>(body))
            return false;

        genome.DonorBodies[carrier] = body;
        return true;
    }

    private bool IsRecoverableCarrier(EntityUid body) => !TerminatingOrDeleted(body) &&
        !EntityManager.IsQueuedForDeletion(body) && HasComp<BloodstreamComponent>(body) &&
        !HasComp<CryostorageContainedComponent>(body) && !ChangelingSkills.IsIpc(EntityManager, body) &&
        Transform(body).MapID != MapId.Nullspace;

    private void OnDoseUse(Entity<ChangelingLocusDoseComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !TryComp<ChangelingEvolutionComponent>(args.User, out var evolution) ||
            !TryGenome(args.User, out var mind, out var genome))
            return;

        if (ent.Comp.TestGenes is { Length: > 0 } genes)
        {
            if (!_mobs.IsAlive(args.User) || HasComp<ChangelingMorphComponent>(args.User))
                return;
            var count = genome.Forms.Count;
            genome.Forms.UnionWith(genes);
            if (count == genome.Forms.Count)
                return;
            genome.Primary ??= genes[0];
            genome.Samples.ExceptWith(genes);
            if (count == 0 && genome.Forms.Count == 1)
                AssignCarriers(args.User, mind, genome, genes[0]);
            ExpressGenes((args.User, evolution), genome);
            args.Handled = true;
            QueueDel(ent);
            return;
        }

        if (!ent.Comp.Loci.TryGetValue(mind, out var form) ||
            ent.Comp.Origins.TryGetValue(mind, out var origin) && origin != genome.Origin ||
            !GrantSample(args.User, genome, form))
            return;

        args.Handled = true;
        ent.Comp.Loci.Remove(mind);
        if (ent.Comp.Loci.Count == 0)
            QueueDel(ent);
    }

    private void OnMindAdded(Entity<ChangelingEvolutionComponent> ent, ref MindAddedMessage args)
    {
        if (!ent.Comp.Worm && !ent.Comp.Dragon && !HasComp<ChangelingMorphComponent>(ent) &&
            !ChangelingSkills.IsIpc(EntityManager, ent))
            BindBody(ent, EnsureComp<ChangelingGenomeComponent>(args.Mind));
    }

    private void BindBody(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        var bank = EnsureComp<ChangelingBodyGenomeComponent>(ent);
        bank.Stored ??= genome.Origin == null ? genome.Profile : new ChangelingProfile();
        genome.Profile = bank.Stored;
        genome.Origin = ent.Owner;
        if (genome.Primary != null)
            ExpressGenes(ent, genome);
        else
            Refresh(ent, genome);
    }

    private bool GrantSample(EntityUid body, ChangelingGenomeComponent genome, ChangelingForm form)
    {
        if (genome.Forms.Contains(form) || !genome.Samples.Add(form))
            return false;

        _popup.PopupEntity(Loc.GetString("changeling-genome-found", ("form", FormName(form))), body, body);
        if (TryComp<ChangelingEvolutionComponent>(body, out var evolution))
            Refresh((body, evolution), genome);
        return true;
    }

    public Dictionary<EntityUid, ChangelingForm> GetLoci(EntityUid donor)
    {
        if (ChangelingSkills.IsIpc(EntityManager, donor) || HasComp<CryostorageContainedComponent>(donor))
            return [];
        var loci = _mind.TryGetMind(donor, out var carrier, out _) ? GetMindLoci(carrier) : new();
        var genomes = AllEntityQuery<ChangelingGenomeComponent>();
        while (genomes.MoveNext(out var mind, out var genome))
        {
            foreach (var (registeredCarrier, body) in genome.DonorBodies)
            {
                if (body == donor && genome.Donors.TryGetValue(registeredCarrier, out var form))
                    loci.TryAdd(mind, form);
            }
        }
        return loci;
    }

    private Dictionary<EntityUid, ChangelingForm> GetMindLoci(EntityUid carrier)
    {
        var loci = new Dictionary<EntityUid, ChangelingForm>();
        var genomes = AllEntityQuery<ChangelingGenomeComponent>();
        while (genomes.MoveNext(out var mind, out var genome))
            if (genome.Donors.TryGetValue(carrier, out var form))
                loci.Add(mind, form);
        return loci;
    }

    public void SpawnDose(EntityCoordinates at, Dictionary<EntityUid, ChangelingForm> loci)
    {
        if (loci.Count == 0)
            return;

        var dose = SpawnAtPosition(DosePrototype, at);
        SpawnAtPosition("ChangelingSampleVisual", at);
        foreach (var (mind, form) in loci)
        {
            var sample = Comp<ChangelingLocusDoseComponent>(dose);
            sample.Loci.Add(mind, form);
            if (TryComp<ChangelingGenomeComponent>(mind, out var genome) && genome.Origin is { } origin)
                sample.Origins[mind] = origin;
        }
    }

    private string FormName(ChangelingForm form)
        => Loc.GetString($"changeling-form-{form.ToString().ToLowerInvariant()}");

    private int Biomass(EntityUid body) => (int) ChangelingSkills.Reserve(EntityManager, body);

    private void ChangeReserve(EntityUid body, int amount)
    {
        if (TryComp<SatiationComponent>(body, out var needs))
            _satiation.ModifyValue((body, needs), ChangelingSkills.BiomassType, amount);
    }

    private void CopyReserve(EntityUid source, EntityUid target)
    {
        var type = ChangelingSkills.BiomassType;
        if (!TryComp<SatiationComponent>(source, out var before) || before.GetOrNull(type) is not { } pool)
            return;

        if (TryComp<ChangelingVitalsComponent>(source, out var sourceVitals) && sourceVitals.BeamMeals > 0)
        {
            var targetVitals = EnsureComp<ChangelingVitalsComponent>(target);
            targetVitals.BeamMeals = sourceVitals.BeamMeals;
            Dirty(target, targetVitals);
        }
        var after = EnsureComp<SatiationComponent>(target);
        if (!after.Has(type))
            _satiation.AddSatiation((target, after), type, _serialization.CreateCopy(pool, notNullableOverride: true));
        _satiation.SetValue((target, after), type, ChangelingSkills.Reserve(EntityManager, source));
    }

    private EntityUid? RestoreBody(EntityUid morph)
    {
        var reserve = ChangelingSkills.Reserve(EntityManager, morph);
        var original = _polymorph.Revert(morph);
        if (original is { } body && TryComp<SatiationComponent>(body, out var needs))
            _satiation.SetValue((body, needs), ChangelingSkills.BiomassType, reserve);
        return original;
    }

    private void AddBiomass(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, int amount)
    {
        ChangeReserve(ent, amount);
        Refresh(ent, genome);
    }
}
