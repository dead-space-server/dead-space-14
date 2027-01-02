// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Changeling.Components;
using Content.Shared.Changeling.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Damage;
using Content.Shared.Devour.Components;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Item;
using Content.Shared.Materials;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Roles.Jobs;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingDragonMealComponent : Component
{
    public EntityUid Dragon;
    public TimeSpan Next;
    public int Remaining = 2;
}

[RegisterComponent]
public sealed partial class ChangelingRunePowerComponent : Component;

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedItemSystem _items = default!;

    private static readonly TimeSpan DragonInterval = TimeSpan.FromSeconds(90);
    private static readonly SoundSpecifier EatSound = new SoundCollectionSpecifier("ChangelingDevourWindup");

    private void InitializeFeeding()
    {
        SubscribeLocalEvent<ChangelingDevouredEvent>(OnDevoured);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingDrainGenomeEvent>(OnDrainGenome);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingDrainGenomeDoAfterEvent>(OnDrainFinished);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingStingDnaEvent>(OnDnaSting, after: [typeof(ChangelingAbilitySystem)]);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingEatOrganicDoAfterEvent>(OnEatFinished);
        SubscribeLocalEvent<ChangelingEvolutionComponent, EntInsertedIntoContainerMessage>(OnStomachInserted);
        SubscribeLocalEvent<ChangelingEvolutionComponent, MobStateChangedEvent>(OnDragonStateChanged);
    }

    private static bool CanDrainGenome(ChangelingGenomeComponent genome)
        => genome.Primary != null && !genome.Forms.Contains(ChangelingForm.Hunger) &&
           !genome.Forms.Contains(ChangelingForm.Envy);

    private void RemoveGenomeDrain(Entity<ChangelingEvolutionComponent> ent)
    {
        if (ent.Comp.DrainAction is not { } action)
            return;

        _actions.RemoveAction(ent.Owner, action);
        QueueDel(action);
        ent.Comp.DrainAction = null;
    }

    private bool CanDrainTarget(Entity<ChangelingEvolutionComponent> ent, EntityUid target, ChangelingGenomeComponent genome)
        => ent.Comp.DrainAction != null && CanDrainGenome(genome) && _mobs.IsAlive(ent) &&
           !ent.Comp.Worm && !ent.Comp.Dragon && !HasComp<ChangelingMorphComponent>(ent) &&
           target != ent.Owner && !TerminatingOrDeleted(target) && (_mobs.IsCritical(target) || _mobs.IsDead(target)) &&
           HasComp<HumanoidAppearanceComponent>(target) &&
           !ChangelingSkills.IsIpc(EntityManager, target) && !HasComp<ChangelingEvolutionComponent>(target) &&
           !_containers.IsEntityOrParentInContainer(target) && !_containers.IsEntityOrParentInContainer(ent.Owner);

    private void OnDrainGenome(Entity<ChangelingEvolutionComponent> ent, ref ChangelingDrainGenomeEvent args)
    {
        if (args.Handled || !TryGenome(ent, out _, out var genome) || !CanDrainTarget(ent, args.Target, genome))
            return;

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent.Owner, TimeSpan.FromSeconds(5),
            new ChangelingDrainGenomeDoAfterEvent(), ent.Owner, target: args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        });
        if (args.Handled)
            _audio.PlayPvs(EatSound, ent.Owner);
    }

    private void OnDrainFinished(Entity<ChangelingEvolutionComponent> ent, ref ChangelingDrainGenomeDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target ||
            !TryGenome(ent, out var mind, out var genome) || !CanDrainTarget(ent, target, genome))
            return;

        args.Handled = true;
        AcceptDonor(ent, mind, genome, target);
        var damage = new DamageSpecifier { DamageDict = { ["Caustic"] = 50, ["Cellular"] = 25 } };
        _damage.TryChangeDamage(target, damage, ignoreResistances: true, origin: ent.Owner);
    }

    private void OnDnaSting(Entity<ChangelingEvolutionComponent> ent, ref ChangelingStingDnaEvent args)
    {
        if (!args.Handled || !TryGenome(ent, out var mind, out var genome) || !genome.Forms.Contains(ChangelingForm.Envy))
            return;

        AcceptDonor(ent, mind, genome, args.Target);
        _popup.PopupEntity(Loc.GetString("changeling-sting-pain"), args.Target, args.Target, Content.Shared.Popups.PopupType.LargeCaution);
        _genetics.StingMutations(args.Target);
    }

    private void OnDevoured(ref ChangelingDevouredEvent args)
    {
        if (!TryComp<ChangelingEvolutionComponent>(args.Changeling, out var evolution) ||
            !TryGenome(args.Changeling, out var mind, out var genome) || !genome.Forms.Contains(ChangelingForm.Hunger))
            return;

        var body = (args.Changeling, evolution);
        ReadAbsorbedIdentity(body, mind, genome, args.Devoured);
        EntityManager.System<AbsorbedVoiceSystem>().Remember(mind, genome, args.Devoured);
        var initial = Biomass(args.Changeling);
        AddBiomass(body, genome, 24);
        _popup.PopupEntity(Loc.GetString("changeling-genome-biomass-gained", ("amount", Biomass(args.Changeling) - initial)),
            args.Changeling, args.Changeling);
    }

    private void AcceptDonor(Entity<ChangelingEvolutionComponent> ent, EntityUid mind, ChangelingGenomeComponent genome, EntityUid donor)
    {
        if (!GetLoci(donor).TryGetValue(mind, out var form))
            return;
        genome.KnownDonors[form] = Name(donor);
        GrantSample(ent, genome, form);
    }

    private void ReadAbsorbedIdentity(Entity<ChangelingEvolutionComponent> ent, EntityUid mind,
        ChangelingGenomeComponent genome, EntityUid victim)
    {
        AcceptDonor(ent, mind, genome, victim);
        if (_mind.TryGetMind(victim, out var victimMind, out _) && _jobs.MindTryGetJobId(victimMind, out var job))
        {
            if (job?.Id is "Clown" or "ClownSponsor" && victimMind != genome.Mime)
                genome.Clown = victimMind;
            if (job?.Id == "Mime" && victimMind != genome.Clown)
                genome.Mime = victimMind;
            if (genome.Clown is { } clown && genome.Mime is { } mime && clown != mime &&
                genome.Forms.Add(ChangelingForm.Honk))
            {
                ExpressGenes(ent, genome);
                _popup.PopupEntity(Loc.GetString("changeling-genome-honk-found"), ent.Owner, ent.Owner);
            }
        }

        if (!HasComp<ChangelingRunePowerComponent>(victim) && TryComp<RuneCasterComponent>(victim, out var caster) &&
            caster.Known.Any(rune => !genome.Runes.Contains(rune)))
        {
            genome.Runes.UnionWith(caster.Known);
            ApplyMagic(ent, genome);
            SpawnAtPosition("ChangelingRuneVisual", Transform(ent).Coordinates);
            _popup.PopupEntity(Loc.GetString("changeling-genome-runes-found"), ent.Owner, ent.Owner);
        }
        Refresh(ent, genome);
    }

    private void ApplyMagic(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (genome.Runes.Count == 0 || !HasComp<HumanoidAppearanceComponent>(ent))
            return;
        if (TryComp<RuneCasterComponent>(ent, out var existing))
        {
            if (HasComp<ChangelingRunePowerComponent>(ent))
            {
                existing.Known.UnionWith(genome.Runes);
                Dirty(ent.Owner, existing);
            }
            return;
        }

        EnsureComp<ChangelingRunePowerComponent>(ent);
        var caster = EntityManager.ComponentFactory.GetComponent<RuneCasterComponent>();
        caster.Known = new HashSet<Robust.Shared.Prototypes.ProtoId<RunePrototype>>(genome.Runes);
        AddComp(ent, caster);
    }

    private int OrganicValue(EntityUid target)
    {
        if (HasComp<ChangelingEvolutionComponent>(target) || ChangelingSkills.IsIpc(EntityManager, target) ||
            _containers.IsEntityOrParentInContainer(target) || Transform(target).Anchored)
            return 0;
        if (HasComp<MobStateComponent>(target))
        {
            if (!_mobs.IsDead(target) || HasComp<HumanoidAppearanceComponent>(target) ||
                !HasComp<ButcherableComponent>(target) && _genetics.AnimalForm(target) == null)
                return 0;
            return 26;
        }

        var material = TryComp<PhysicalCompositionComponent>(target, out var composition) &&
            composition.MaterialComposition.Keys.Any(ChangelingSkills.OrganicMaterials.Contains);
        if (!HasComp<EdibleComponent>(target) && !HasComp<SeedComponent>(target) && !material)
            return 0;
        var weight = TryComp<ItemComponent>(target, out var item) ? _items.GetItemSizeWeight(item.Size) : 2;
        var count = TryComp<StackComponent>(target, out var stack) ? stack.Count : 1;
        return (int) Math.Min(ChangelingGenomeComponent.Capacity, (long) Math.Max(4, weight) * count);
    }

    private bool IsOriginalDragon(EntityUid target)
        => MetaData(target).EntityPrototype?.ID == DragonBody.Id && _mobs.IsDead(target) &&
            !HasComp<ChangelingEvolutionComponent>(target);

    private bool EatOrganic(Entity<ChangelingEvolutionComponent> ent, EntityUid target)
    {
        var dragon = !ent.Comp.Worm && IsOriginalDragon(target);
        if (ent.Owner == target || !dragon && OrganicValue(target) == 0)
            return false;

        var args = new DoAfterArgs(EntityManager, ent.Owner, TimeSpan.FromSeconds(dragon ? 12 : 1.5),
            new ChangelingEatOrganicDoAfterEvent(), ent.Owner, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
            RequireCanInteract = false,
        };
        if (!_doAfter.TryStartDoAfter(args))
            return false;
        _audio.PlayPvs(EatSound, ent.Owner);
        return true;
    }

    private void OnEatFinished(Entity<ChangelingEvolutionComponent> ent, ref ChangelingEatOrganicDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || TerminatingOrDeleted(target) ||
            _containers.IsEntityOrParentInContainer(ent.Owner) || !_mobs.IsAlive(ent) ||
            !TryGenome(ent, out var mind, out var genome) || !ent.Comp.Worm && !genome.Forms.Contains(ChangelingForm.Hunger))
            return;

        var dragon = !ent.Comp.Worm && IsOriginalDragon(target);
        var amount = dragon ? ChangelingGenomeComponent.Capacity : OrganicValue(target);
        if (amount <= 0)
            return;

        args.Handled = true;
        if (dragon)
        {
            genome.Dragon = true;
            ReadAbsorbedIdentity(ent, mind, genome, target);
            _popup.PopupEntity(Loc.GetString("changeling-genome-dragon-found"), ent.Owner, ent.Owner);
            ReleaseStomach(target);
        }
        amount = Math.Min(amount, ChangelingGenomeComponent.Capacity - Biomass(ent));
        if (amount <= 0 && !dragon)
            return;
        AddBiomass(ent, genome, amount);
        SpawnAtPosition("ChangelingDigestVisual", Transform(target).Coordinates);
        _popup.PopupEntity(Loc.GetString("changeling-genome-biomass-gained", ("amount", amount)), ent.Owner, ent.Owner);
        Del(target);
    }

    private void OnStomachInserted(Entity<ChangelingEvolutionComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!ent.Comp.Dragon || args.Container.ID != DevourerComponent.StomachContainerId ||
            !_mind.TryGetMind(args.Entity, out _, out _))
            return;

        var meal = EnsureComp<ChangelingDragonMealComponent>(args.Entity);
        if (meal.Remaining == 0)
            return;
        meal.Dragon = ent;
        meal.Next = _timing.CurTime + DragonInterval;
        meal.Remaining = 2;
        _popup.PopupEntity(Loc.GetString("changeling-genome-dragon-fed"), ent.Owner, ent.Owner);
    }

    private void OnDragonStateChanged(Entity<ChangelingEvolutionComponent> ent, ref MobStateChangedEvent args)
    {
        if (ent.Comp.Dragon && args.NewMobState != MobState.Alive)
            ReleaseStomach(ent);
    }

    private void ReleaseStomach(EntityUid dragon)
    {
        if (_containers.TryGetContainer(dragon, DevourerComponent.StomachContainerId, out var stomach))
            _containers.EmptyContainer(stomach);
    }

    private void UpdateDragonMeals()
    {
        var query = EntityQueryEnumerator<ChangelingDragonMealComponent>();
        while (query.MoveNext(out var victim, out var meal))
        {
            if (meal.Remaining == 0 || meal.Dragon == default || meal.Next > _timing.CurTime)
                continue;
            if (!_containers.TryGetContainingContainer(victim, out var stomach) ||
                stomach.Owner != meal.Dragon || stomach.ID != DevourerComponent.StomachContainerId ||
                !TryComp<ChangelingEvolutionComponent>(meal.Dragon, out var evolution) || !evolution.Dragon ||
                !TryGenome(meal.Dragon, out var mind, out var genome))
            {
                meal.Dragon = default;
                continue;
            }

            var dragon = (meal.Dragon, evolution);
            AddBiomass(dragon, genome, 12);
            meal.Next += DragonInterval;
            if (--meal.Remaining > 0)
                continue;
            ReadAbsorbedIdentity(dragon, mind, genome, victim);
            if (_mobs.IsDead(victim))
            {
                EntityManager.System<AbsorbedVoiceSystem>().Remember(mind, genome, victim);
                QueueDel(victim);
            }
            else
                _containers.Remove(victim, stomach);
        }
    }

    public bool PrintCarrierDose(EntityCoordinates at, NetEntity donor, NetEntity? carrier)
    {
        var body = TryGetEntity(donor, out var entity) ? entity : null;
        var loci = body is { } donorBody ? GetLoci(donorBody) : new Dictionary<EntityUid, ChangelingForm>();
        if (loci.Count == 0 && TryGetEntity(carrier, out var mind) && mind != null)
            loci = GetMindLoci(mind.Value);
        if (loci.Count == 0)
            return false;
        if (body is { } knownBody)
        {
            foreach (var (owner, form) in loci)
                if (TryComp<ChangelingGenomeComponent>(owner, out var genome))
                    genome.KnownDonors[form] = Name(knownBody);
        }
        SpawnDose(at, loci);
        return true;
    }

    public NetEntity? SampleCarrier(EntityUid donor)
        => _mind.TryGetMind(donor, out var mind, out _) && GetMindLoci(mind).Count > 0 ? GetNetEntity(mind) : null;
}
