// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Genetics;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.Changeling.Components;
using Content.Shared.Changeling.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Robust.Shared.Random;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Maps;
using Content.Shared.Polymorph;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingWormJarComponent : Component
{
    public ContainerSlot Slot = default!;
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private SharedAppearanceSystem _wormJarAppearance = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private GhostRoleSystem _ghostRoles = default!;
    [Dependency] private GeneticsSystem _genetics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private MetaDataSystem _meta = default!;

    private static readonly EntProtoId DragonBody = "MobDragon";
    private static readonly EntProtoId MonsterBody = "MobChangelingMonstrosity";
    private static readonly EntProtoId WormBody = "MobChangelingWorm";
    private static readonly EntProtoId EscapeCloud = "ChangelingEscapeCloud";
    private void InitializeMorphs()
    {
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingOccupyDoAfterEvent>(OnOccupation);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingEscapeActionEvent>(OnEscape);
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingReturnBodyEvent>(OnReturnBody);
        SubscribeLocalEvent<ChangelingEvolutionComponent, GetVerbsEvent<AlternativeVerb>>(OnWormVerbs);
        SubscribeLocalEvent<ChangelingWormJarComponent, GetVerbsEvent<AlternativeVerb>>(OnJarVerbs);
        SubscribeLocalEvent<ChangelingWormJarComponent, EntInsertedIntoContainerMessage>(OnWormJarInserted);
        SubscribeLocalEvent<ChangelingWormJarComponent, EntRemovedFromContainerMessage>(OnWormJarRemoved);
    }

    private ChangelingMorphEntry[] ListMorphs(ChangelingGenomeComponent genome)
    {
        var choices = genome.Fauna
            .Select(body => new ChangelingMorphEntry(body.Id, _prototypes.Index(body).Name, 8))
            .OrderBy(entry => entry.Name).ToList();
        if (genome.Dragon)
            choices.Add(new ChangelingMorphEntry(DragonBody.Id, Loc.GetString("changeling-genome-dragon-morph"), 35, genome.Profile.DragonReady));
        return choices.ToArray();
    }

    private bool CanMorph(EntityUid body, string? morph, ChangelingGenomeComponent genome)
    {
        if (morph == null || morph.Length > 80)
            return false;
        if (morph == DragonBody.Id)
            return genome.Dragon && genome.Profile.DragonReady <= _timing.CurTime && Biomass(body) >= 35;
        return Biomass(body) >= 8 && genome.Fauna.Contains(new EntProtoId(morph));
    }

    private bool RecordFauna(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, EntityUid target)
    {
        if (_genetics.AnimalForm(target) is not { } form || !ChangelingSkills.AllowedFauna.Contains(form.Animal) ||
            !genome.Fauna.Add(form.Animal))
            return false;
        _popup.PopupEntity(Loc.GetString("changeling-genome-found", ("form", Name(target))), ent.Owner, ent.Owner);
        Refresh(ent, genome);
        return true;
    }

    private void EnterMorph(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome, string id)
    {
        var dragon = id == DragonBody.Id;
        var cost = dragon ? 35 : 8;
        var morph = ChangeBody(ent, new EntProtoId(id), dragon: dragon);
        if (morph == null)
            return;

        AddBiomass(morph.Value, genome, -cost);
        _genetics.PlayFormAnimation(ent, morph.Value);
        SpawnAtPosition(dragon ? "ChangelingDragonVisual" : "ChangelingFaunaVisual", Transform(morph.Value).Coordinates);
    }

    private bool BecomeMonster(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (!CanUseUltimate(ent, genome, 32) || ChangeBody(ent, MonsterBody) is not { } changed)
            return false;
        var shell = EnsureComp<ChangelingMonstrosityComponent>(changed);
        shell.NextDrain = _timing.CurTime + ChangelingMonstrosityComponent.GracePeriod;
        GrantMorphAction(changed, "ActionChangelingMonsterBite");
        GrantMorphAction(changed, "ActionChangelingMonsterGrasp");
        GrantMorphAction(changed, "ActionChangelingMonsterSweep");
        SpendUltimate(changed, genome, 32);
        _genetics.PlayFormAnimation(ent, changed);
        SpawnAtPosition("ChangelingMonsterVisual", Transform(changed).Coordinates);
        return true;
    }

    private Entity<ChangelingEvolutionComponent>? ChangeBody(Entity<ChangelingEvolutionComponent> ent, EntProtoId prototype,
        bool worm = false, bool dragon = false)
    {
        var genome = TryGenome(ent, out _, out var currentGenome) ? currentGenome : null;
        var result = _polymorph.PolymorphEntity(ent, new PolymorphConfiguration
        {
            Entity = prototype,
            Forced = true,
            TransferDamage = !worm,
            Inventory = worm ? PolymorphInventoryChange.Drop : PolymorphInventoryChange.None,
            RevertOnCrit = false,
            RevertOnDeath = false,
            RevertOnDelete = false,
            PolymorphPopup = null,
            ExitPolymorphPopup = null,
        });
        if (result is not { } body)
            return null;

        if (TryComp<GhostRoleComponent>(body, out var role))
            _ghostRoles.UnregisterGhostRole((body, role));

        var evolution = EntityManager.ComponentFactory.GetComponent<ChangelingEvolutionComponent>();
        evolution.Worm = worm;
        evolution.Dragon = dragon;
        EnsureComp<ChangelingMorphComponent>(body);
        CopyReserve(ent, body);
        AddComp(body, evolution);
        _genetics.AlignChangelingGenome(body, prototype.Id);
        ClearForm(ent, genome);
        if (worm)
        {
            if (TryComp<Content.Shared.DeadSpace.Languages.Components.LanguageComponent>(ent, out var original))
            {
                var speech = EnsureComp<Content.Shared.DeadSpace.Languages.Components.LanguageComponent>(body);
                speech.KnownLanguages.UnionWith(original.KnownLanguages);
                speech.CantSpeakLanguages.UnionWith(original.CantSpeakLanguages);
                speech.CantSpeakLanguages.Remove("GeneralLanguage");
                speech.KnownLanguages.Add("GeneralLanguage");
                speech.SelectedLanguage = "GeneralLanguage";
                Dirty(body, speech);
            }
            var vitals = EnsureComp<ChangelingVitalsComponent>(body);
            vitals.DigestOnly = true;
            Dirty(body, vitals);
            _satiation.SetValue((body, Comp<SatiationComponent>(body)), ChangelingSkills.BiomassType, 0f);
            GrantMorphAction((body, evolution), "ActionChangelingOccupy");
            GrantMorphAction((body, evolution), "ActionChangelingStasisWeak");
            GrantMorphAction((body, evolution), "ActionChangelingEatOrganic");
            GrantMorphAction((body, evolution), "ActionChangelingWormBite");
        }

        else
            GrantMorphAction((body, evolution), "ActionChangelingReturnBody");

        return (body, evolution);
    }

    private void GrantMorphAction(Entity<ChangelingEvolutionComponent> ent, EntProtoId id)
    {
        EntityUid? action = null;
        if (_actions.AddAction(ent, ref action, id) && action is { } uid)
            ent.Comp.FormActions.Add(uid);
    }

    private void OnReturnBody(Entity<ChangelingEvolutionComponent> ent, ref ChangelingReturnBodyEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || ent.Comp.Worm ||
            !HasComp<ChangelingMorphComponent>(ent) || !TryGenome(ent, out _, out var genome) ||
            !CanOperate(ent, ChangelingGenomeCommand.Revert, default, null, genome))
            return;

        args.Handled = BeginGenomeChange(ent, ChangelingGenomeCommand.Revert, default, null);
    }

    private void OnEscape(Entity<ChangelingEvolutionComponent> ent, ref ChangelingEscapeActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || ent.Comp.Worm || ent.Comp.Dragon ||
            _containers.IsEntityOrParentInContainer(ent.Owner) ||
            !TryGenome(ent, out _, out var genome) || genome.Primary == null)
            return;

        var at = Transform(ent).Coordinates;
        var source = ent;
        if (HasComp<ChangelingMorphComponent>(ent))
        {
            if (RestoreBody(ent.Owner) is not { } reverted ||
                !TryComp<ChangelingEvolutionComponent>(reverted, out var previous))
                return;
            source = (reverted, previous);
        }
        if (ChangeBody(source, WormBody, worm: true) is not { } worm)
            return;

        args.Handled = true;
        for (var x = -1; x <= 1; x++)
            for (var y = -1; y <= 1; y++)
                if (Math.Abs(x) + Math.Abs(y) <= 1)
                {
                    var smoke = SpawnAtPosition(EscapeCloud, new EntityCoordinates(at.EntityId, at.Position + new Vector2(x, y) * 0.62f));
                    var concealment = EnsureComp<ChangelingEscapeSmokeComponent>(smoke);
                    concealment.Worm = worm.Owner;
                    Dirty(smoke, concealment);
                }
        Refresh(worm, genome);
    }

    private void Regrow(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        if (RestoreBody(ent.Owner) is not { } result || !TryComp<ChangelingEvolutionComponent>(result, out var evolution))
            return;

        EntityManager.System<RegenerativeStasisSystem>().RestoreBody(result);
        AddBiomass((result, evolution), genome, -ChangelingGenomeComponent.RegrowCost);
        ExpressGenes((result, evolution), genome);
        _genetics.PlayFormAnimation(ent, result);
        SpawnAtPosition("ChangelingRegrowVisual", Transform(result).Coordinates);
    }

    private bool CanOccupy(Entity<ChangelingEvolutionComponent> worm, EntityUid target)
    {
        return worm.Comp.Worm && _mobs.IsAlive(worm) && Biomass(worm) >= ChangelingGenomeComponent.OccupyCost &&
               !TerminatingOrDeleted(target) && _mobs.IsDead(target) &&
               (HasComp<HumanoidAppearanceComponent>(target) || _genetics.AnimalForm(target)?.Animal.Id == "MobMonkey") &&
               !ChangelingSkills.IsIpc(EntityManager, target) && !HasComp<ChangelingIdentityComponent>(target) &&
               !HasComp<ChangelingEvolutionComponent>(target) && !HasComp<ChangelingMorphComponent>(target) &&
               !_containers.IsEntityOrParentInContainer(worm.Owner) && !_containers.IsEntityOrParentInContainer(target) &&
               _interaction.InRangeUnobstructed(worm.Owner, target, 1.5f);
    }

    private bool BeginOccupation(Entity<ChangelingEvolutionComponent> worm, EntityUid target)
    {
        if (!CanOccupy(worm, target))
            return PowerHint(worm.Owner, "changeling-occupy-invalid");

        return _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, worm.Owner, TimeSpan.FromSeconds(5),
            new ChangelingOccupyDoAfterEvent(), worm.Owner, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = false,
            DuplicateCondition = DuplicateConditions.SameEvent,
        });
    }

    private void OnOccupation(Entity<ChangelingEvolutionComponent> worm, ref ChangelingOccupyDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target || !CanOccupy(worm, target) ||
            !TryGenome(worm, out var mind, out var genome))
            return;

        args.Handled = true;
        EnsureComp<ChangelingBodyGenomeComponent>(target).Stored = genome.Profile;
        CopyReserve(worm, target);
        ChangeReserve(target, -ChangelingGenomeComponent.OccupyCost);
        _mind.TransferTo(mind, target);
        EnsureComp<ChangelingIdentityComponent>(target);
        EnsureComp<DestructionResistanceComponent>(target);
        EnsureComp<Content.Shared.Revolutionary.Components.RevolutionaryImmuneComponent>(target);
        EnsureComp<Content.Shared.Zombies.ZombieImmuneComponent>(target);
        var metabolism = EnsureComp<AddMetabolismComponent>(target);
        metabolism.AddedMetabolizer = "Changeling";
        Dirty(target, metabolism);
        EnsureComp<ChangelingEvolutionComponent>(target);
        EntityManager.System<RegenerativeStasisSystem>().RestoreBody(target);
        SpawnAtPosition("ChangelingRegrowVisual", Transform(target).Coordinates);
        QueueDel(worm.Owner);
    }

    private void RevertMorph(Entity<ChangelingEvolutionComponent> ent, ChangelingGenomeComponent genome)
    {
        ReleaseStomach(ent);
        if (RestoreBody(ent.Owner) is not { } result || !TryComp<ChangelingEvolutionComponent>(result, out var evolution))
            return;

        if (ent.Comp.Dragon)
            genome.Profile.DragonReady = _timing.CurTime + ChangelingSkills.DragonRecovery;
        ExpressGenes((result, evolution), genome);
        _genetics.PlayFormAnimation(ent, result);
    }

    private void OnWormVerbs(Entity<ChangelingEvolutionComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!ent.Comp.Worm || !args.CanAccess || !args.CanInteract || args.Using is not { } jar ||
            MetaData(jar).EntityPrototype?.ID is not ("DrinkGlass" or "DrinkJar" or "DrinkJarWhat"))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("changeling-genome-worm-catch"),
            Act = () =>
            {
                var comp = EnsureComp<ChangelingWormJarComponent>(jar);
                comp.Slot = _containers.EnsureContainer<ContainerSlot>(jar, "changeling_worm");
                _containers.Insert(ent.Owner, comp.Slot);
            },
        });
    }

    private void OnWormJarInserted(EntityUid uid, ChangelingWormJarComponent comp, EntInsertedIntoContainerMessage args)
    {
        if (args.Container == comp.Slot)
            _wormJarAppearance.SetData(uid, ChangelingWormJarVisuals.ContainsWorm, true);
    }

    private void OnWormJarRemoved(EntityUid uid, ChangelingWormJarComponent comp, EntRemovedFromContainerMessage args)
    {
        if (args.Container == comp.Slot && !TerminatingOrDeleted(uid))
            _wormJarAppearance.SetData(uid, ChangelingWormJarVisuals.ContainsWorm, false);
    }

    private void OnJarVerbs(Entity<ChangelingWormJarComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Slot.ContainedEntity is not { } worm || args.User == worm)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("changeling-genome-worm-release"),
            Act = () => _containers.Remove(worm, ent.Comp.Slot),
        });
    }

    private bool BiteHolder(Entity<ChangelingEvolutionComponent> ent)
    {
        if (!ent.Comp.Worm || !_containers.TryGetContainingContainer(ent.Owner, out var container) ||
            !_hands.IsHolding(container.Owner, ent.Owner))
            return false;

        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Piercing", 4);
        _damage.TryChangeDamage(container.Owner, damage, origin: ent.Owner);
        _popup.PopupEntity(Loc.GetString("changeling-worm-bite-victim"), container.Owner, container.Owner, PopupType.LargeCaution);
        EntityManager.System<Content.Server.Chat.Systems.ChatSystem>().TryEmoteWithChat(container.Owner, "Scream", forceEmote: true);
        if (_random.Prob(0.5f))
            _hands.TryDrop(container.Owner, ent.Owner, checkActionBlocker: false);
        return true;
    }
}
