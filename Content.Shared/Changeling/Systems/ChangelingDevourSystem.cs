using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Armor;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Changeling.Components;
using Content.Shared.DeadSpace.Changeling; //DS-14
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Hands.Components; //DS-14
using Content.Shared.Hands.EntitySystems; //DS-14
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Mobs; //DS-14
using Content.Shared.Mobs.Components; //DS-14
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Store.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared.Changeling.Systems;

public sealed partial class ChangelingDevourSystem : EntitySystem
{
    // DS14-start: pre-v288 dependency injection uses readonly fields.
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedActionsSystem _actionsSystem = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChangelingIdentitySystem _changelingIdentity = default!;
    [Dependency] private SharedDoAfterSystem _doAfterSystem = default!;
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    // DS14-end

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ChangelingDevourComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ChangelingDevourComponent, ChangelingDevourActionEvent>(OnDevourAction);
        SubscribeLocalEvent<ChangelingDevourComponent, ChangelingDevourWindupDoAfterEvent>(OnDevourWindup);
        SubscribeLocalEvent<ChangelingDevourComponent, ChangelingDevourConsumeDoAfterEvent>(OnDevourConsume);
        SubscribeLocalEvent<ChangelingDevourComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnMapInit(Entity<ChangelingDevourComponent> ent, ref MapInitEvent args)
    {
        _actionsSystem.AddAction(ent, ref ent.Comp.ChangelingDevourActionEntity, ent.Comp.ChangelingDevourAction);
    }

    private void OnShutdown(Entity<ChangelingDevourComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.ChangelingDevourActionEntity != null)
        {
            _actionsSystem.RemoveAction(ent.Owner, ent.Comp.ChangelingDevourActionEntity);
        }
    }

    // The action was used.
    // Start the first doafter for the windup.
    private void OnDevourAction(Entity<ChangelingDevourComponent> ent, ref ChangelingDevourActionEvent args)
    {
        if (args.Handled
            || _whitelistSystem.IsWhitelistFailOrNull(ent.Comp.Whitelist, args.Target))
            return;

        var target = args.Target;
        if (!CanDevour(ent.AsNullable(), target))
            return;
        args.Handled = true; //DS-14

        if (_net.IsServer)
        {
            ent.Comp.CurrentDevourSound = _audio.Stop(ent.Comp.CurrentDevourSound);
            ent.Comp.CurrentDevourSound = _audio.PlayPvs(ent.Comp.DevourWindupNoise, ent)?.Entity;
        }

        _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ent:player} started changeling devour windup against {target:player}");

        //DS-14 start
        var living = !_mobState.IsDead(target);
        var windup = living ? ent.Comp.DevourWindupTime * 3 : ent.Comp.DevourWindupTime;
        _doAfterSystem.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, windup,
            new ChangelingDevourWindupDoAfterEvent { Living = living, Shadow = args.Shadow }, ent, target: target, used: ent)
        //DS-14 end
        {
            BreakOnMove = true,
            CancelDuplicate = false, //DS-14
            DuplicateCondition = DuplicateConditions.SameEvent, //DS-14
        });

        var selfMessage = Loc.GetString("changeling-devour-begin-windup-self", ("user", Identity.Entity(ent.Owner, EntityManager)));
        var othersMessage = Loc.GetString("changeling-devour-begin-windup-others", ("user", Identity.Entity(ent.Owner, EntityManager)));
        _popupSystem.PopupPredicted(
            selfMessage,
            othersMessage,
            args.Performer,
            args.Performer,
            PopupType.MediumCaution);
    }

    // First doafter finished.
    // Start the second doafter for the actual consumption and deal a small amount of damage.
    private void OnDevourWindup(Entity<ChangelingDevourComponent> ent, ref ChangelingDevourWindupDoAfterEvent args)
    {
        args.Handled = true;
        ent.Comp.CurrentDevourSound = _audio.Stop(ent.Comp.CurrentDevourSound);

        if (args.Cancelled)
            return;

        if (args.Target is not { } target)
            return;

        //DS-14 start
        if (!CanContinueDevour(ent, target, args.Living, args.Shadow)) //DS-14
            return;
        //DS-14 end
        if (!_mobState.IsDead(target)) //DS-14
            _damageable.ChangeDamage(target, ent.Comp.WindupDamage, true, true, ent.Owner);

        var selfMessage = Loc.GetString("changeling-devour-begin-consume-self", ("user", Identity.Entity(ent.Owner, EntityManager)));
        var othersMessage = Loc.GetString("changeling-devour-begin-consume-others", ("user", Identity.Entity(ent.Owner, EntityManager)));
        _popupSystem.PopupPredicted(
            selfMessage,
            othersMessage,
            ent.Owner,
            ent.Owner,
            PopupType.LargeCaution);

        if (_net.IsServer)
            ent.Comp.CurrentDevourSound = _audio.PlayPvs(ent.Comp.ConsumeNoise, ent)?.Entity;

        _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):player} began to devour {ToPrettyString(target):player}'s identity");

        _doAfterSystem.TryStartDoAfter(new DoAfterArgs(EntityManager,
            ent,
            args.Living ? ent.Comp.DevourConsumeTime * 3 : ent.Comp.DevourConsumeTime, //DS-14
            new ChangelingDevourConsumeDoAfterEvent { Living = args.Living, Shadow = args.Shadow }, //DS-14
            ent,
            target: target,
            used: ent)
        {
            BreakOnMove = true,
            CancelDuplicate = false, //DS-14
            DuplicateCondition = DuplicateConditions.SameEvent, //DS-14
        });
    }

    // Second doafter finished.
    // Save the identity and deal more damage.
    private void OnDevourConsume(Entity<ChangelingDevourComponent> ent, ref ChangelingDevourConsumeDoAfterEvent args)
    {
        args.Handled = true;
        ent.Comp.CurrentDevourSound = _audio.Stop(ent.Comp.CurrentDevourSound);

        if (args.Cancelled)
            return;

        if (args.Target is not { } target)
            return;

        //DS-14 start
        if (!CanContinueDevour(ent, target, args.Living, args.Shadow)) //DS-14
            return;

        var consumeBody = HasComp<ChangelingEvolutionComponent>(ent);
        if (!consumeBody)
            _damageable.ChangeDamage(target, ent.Comp.DevourDamage, true, true, ent.Owner);
        if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target))
            return;

        if (args.Living && _net.IsServer && !_mobState.IsDead(target))
            _mobState.ChangeMobState(target, MobState.Dead, origin: ent.Owner);
        if (_net.IsServer && !_mobState.IsDead(target))
            return;
        //DS-14 end

        var selfMessage = Loc.GetString("changeling-devour-consume-complete-self", ("user", Identity.Entity(ent.Owner, EntityManager)));
        var othersMessage = Loc.GetString("changeling-devour-consume-complete-others", ("user", Identity.Entity(ent.Owner, EntityManager)));
        _popupSystem.PopupPredicted(
            selfMessage,
            othersMessage,
            ent.Owner,
            ent.Owner,
            PopupType.LargeCaution);

        //DS-14 start
        CompleteDevour(ent, target, consumeBody);
    }

    public bool DevourByBeam(EntityUid user, EntityUid target)
    {
        if (!_net.IsServer || user == target || ChangelingSkills.IsIpc(EntityManager, target) ||
            !TryComp<ChangelingDevourComponent>(user, out var devour) ||
            !HasComp<ChangelingEvolutionComponent>(user) || !HasComp<HumanoidAppearanceComponent>(target) ||
            !HasComp<MobStateComponent>(target) || HasComp<RecentlyDevouredComponent>(target) ||
            TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target))
            return false;

        if (!_mobState.IsDead(target))
            _mobState.ChangeMobState(target, MobState.Dead, origin: user);
        if (!_mobState.IsDead(target) || TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target))
            return false;

        CompleteDevour((user, devour), target, true);
        return true;
    }

    private void CompleteDevour(Entity<ChangelingDevourComponent> ent, EntityUid target, bool consumeBody)
    {
        //DS-14 end
        _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):player} successfully devoured {ToPrettyString(target):player}'s identity");

        // A unique identity is separate from whether we have actually devoured this target before.
        var uniqueIdentity = IsUniqueDevour(ent.Owner, target);
        var willGrantDna = WillDevourGrantDna(ent.Owner, target);

        // Even if not unique, target is supposed to give us an identity if it is not currently in our identity list.
        var becomesIdentity = !_changelingIdentity.HasIdentity(ent.Owner, target) &&
            _changelingIdentity.HasFreeDisguiseSlot(ent.Owner); //DS-14

        var ev = new ChangelingDevouredEvent(ent.Owner, target, becomesIdentity, uniqueIdentity, willGrantDna);
        RaiseLocalEvent(ent, ref ev, true); // We broadcast the event to allow relevant objectives to update.

        var devouredEv = new ChangelingGotDevouredEvent(ent.Owner, target, becomesIdentity, uniqueIdentity, willGrantDna);
        RaiseLocalEvent(target, ref devouredEv); // Don't broadcast this one, all neccessary data is in the previous event already. Just use that one if a broadcast is needed.

        EnsureComp<RecentlyDevouredComponent>(target);
        if (consumeBody && _net.IsServer) //DS-14
        { //DS-14 start
            var inventory = EntityManager.System<InventorySystem>();
            var slots = inventory.GetSlotEnumerator(target);
            while (slots.NextItem(out _, out var slot))
                inventory.TryUnequip(target, slot.Name, silent: true, force: true);
            if (TryComp<HandsComponent>(target, out var hands))
            {
                var system = EntityManager.System<SharedHandsSystem>();
                foreach (var hand in system.EnumerateHands((target, hands)))
                    system.TryDrop((target, hands), hand, checkActionBlocker: false, doDropInteraction: false);
            }
            QueueDel(target);
        } //DS-14 end
    }

    //DS-14 start
    private bool CanContinueDevour(Entity<ChangelingDevourComponent> ent, EntityUid target, bool living, bool shadow)
    {
        if (shadow && _net.IsServer)
        {
            var check = new ShadowMealCheck(target);
            RaiseLocalEvent(ent.Owner, ref check);
            if (!check.Allowed)
                return false;
        }

        if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target) ||
            (living ? !ent.Comp.CanDevourLiving : !_mobState.IsDead(target)))
            return false;

        return CanDevour(ent.AsNullable(), target);
    }
    //DS-14 end

    /// <summary>
    /// Can the given changeling devour the given victim?
    /// </summary>
    public bool CanDevour(Entity<ChangelingDevourComponent?> changeling, EntityUid victim, bool checkDead = true, bool checkProtected = true, bool showPopup = true)
    {
        if ((checkDead || checkProtected) && !Resolve(changeling, ref changeling.Comp)) //DS-14
            return false;

        if (changeling.Owner == victim)
            return false; // Can't devour yourself.

        if (!HasComp<HumanoidAppearanceComponent>(victim) || ChangelingSkills.IsIpc(EntityManager, victim)) //DS-14
        {
            if (showPopup)
                _popupSystem.PopupPredicted(Loc.GetString("changeling-devour-attempt-failed-cannot-devour"), changeling.Owner, changeling.Owner, PopupType.Medium);
            return false;
        }

        if (HasComp<RecentlyDevouredComponent>(victim))
        {
            if (showPopup)
                _popupSystem.PopupPredicted(Loc.GetString("changeling-devour-attempt-failed-devoured-recently"), changeling.Owner, changeling.Owner, PopupType.Medium);
            return false;
        }

        if (checkDead && !_mobState.IsDead(victim) && //DS-14
            (!changeling.Comp!.CanDevourLiving || !HasComp<MobStateComponent>(victim))) //DS-14
        {
            if (showPopup)
                _popupSystem.PopupPredicted(Loc.GetString("changeling-devour-attempt-failed-not-dead"), changeling.Owner, changeling.Owner, PopupType.Medium);
            return false;
        }

        if (HasComp<RottingComponent>(victim))
        {
            if (showPopup)
                _popupSystem.PopupPredicted(Loc.GetString("changeling-devour-attempt-failed-rotting"), changeling.Owner, changeling.Owner, PopupType.Medium);
            return false;
        }

        if (checkProtected && IsTargetProtected(victim, changeling))
        {
            if (showPopup)
                _popupSystem.PopupPredicted(Loc.GetString("changeling-devour-attempt-failed-protected"), changeling.Owner, changeling.Owner, PopupType.Medium);
            return false;
        }

        if (!_changelingIdentity.HasIdentity(changeling.Owner, victim) && !_changelingIdentity.HasFreeDisguiseSlot(changeling.Owner) &&
            (!HasComp<ChangelingEvolutionComponent>(changeling.Owner) || !checkDead)) //DS-14
        {
            if (showPopup)
                _popupSystem.PopupPredicted(Loc.GetString("changeling-devour-attempt-failed-no-space"), changeling.Owner, changeling.Owner, PopupType.Medium);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Checks if the target's outerclothing is beyond a DamageCoefficientThreshold to protect them from being devoured.
    /// </summary>
    /// <param name="target">The Targeted entity</param>
    /// <param name="ent">Changelings Devour Component</param>
    /// <returns>Is the target Protected from the attack</returns>
    public bool IsTargetProtected(EntityUid target, Entity<ChangelingDevourComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        var ev = new CoefficientQueryEvent(SlotFlags.OUTERCLOTHING);

        RaiseLocalEvent(target, ev);

        foreach (var compProtectiveDamageType in ent.Comp.ProtectiveDamageTypes)
        {
            if (!ev.DamageModifiers.Coefficients.TryGetValue(compProtectiveDamageType, out var coefficient))
                continue;
            if (coefficient < 1f - ent.Comp.DevourPreventionPercentageThreshold)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether devouring this target has never been devoured by the changeling before.
    /// </summary>
    /// <param name="ent">The changeling.</param>
    /// <param name="devoured">The target entity.</param>
    /// <returns>True if the target was never devoured before, otherwise False.</returns>
    public bool IsUniqueDevour(Entity<ChangelingIdentityComponent?> ent, EntityUid devoured)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        return !_changelingIdentity.TryGetDataFromOriginal(ent, devoured, out _);
    }

    /// <summary>
    /// Checks whether devouring this entity will grant DNA to the changeling.
    /// </summary>
    /// <param name="ent">The changeling.</param>
    /// <param name="devoured">The target entity.</param>
    /// <returns>True if this target entity has granted the changeling DNA before, False otherwise.</returns>
    public bool WillDevourGrantDna(Entity<ChangelingIdentityComponent?> ent, EntityUid devoured)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        // This target was never devoured, so obviously it can grant us DNA.
        if (!_changelingIdentity.TryGetDataFromOriginal(ent, devoured, out var data))
            return true;

        // If the entity was Devoured, it means it already granted DNA, so we return False.
        return !data.GrantedDna;
    }
}
