// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Inventory.Events;
using Content.Server.Chat.Systems;
using Content.Shared.Inventory;
using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Timer = Robust.Shared.Timing.Timer;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics;
using Content.Server.Popups;
using Content.Shared.Actions;
using Content.Shared.DeadSpace.HardsuitIdentification;
using Content.Shared.Interaction.Components;
using Content.Server.Speech.EntitySystems;
using Content.Shared.Chat;
using Content.Shared.Emag.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Content.Shared.Speech.Components;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Zombies;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead;

namespace Content.Server.DeadSpace.HardsuitIdentification;

public sealed partial class HardsuitIdentificationSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private PopupSystem _popupSystem = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private VocalSystem _vocal = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private EmagSystem _emag = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<HardsuitIdentificationComponent, GotEquippedEvent>(OnEquip);
        SubscribeLocalEvent<HardsuitIdentificationComponent, GotUnequippedEvent>(OnUnequip);
        SubscribeLocalEvent<HardsuitIdentificationComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<HardsuitIdentificationComponent, StoreDNAActionEvent>(OnDNAStore);
        SubscribeLocalEvent<HardsuitIdentificationComponent, GotEmaggedEvent>(OnEmagged);
        SubscribeLocalEvent<HardsuitIdentificationComponent, GetVerbsEvent<UtilityVerb>>(OnGetEmagVerb);
        SubscribeLocalEvent<DnaComponent, GenerateDnaEvent>(OnDnaChanged);
        SubscribeLocalEvent<ZombieComponent, ComponentStartup>(OnZombieStartup);
        SubscribeLocalEvent<DnaComponent, NecroficationStartedEvent>(OnNecroficationStarted);
    }

    public void OnEquip(EntityUid uid, HardsuitIdentificationComponent comp, GotEquippedEvent args)
    {
        if (comp.Activated == true || comp.DNAWasStored == false)
            return;

        if (TryComp(args.Equipee, out DnaComponent? dna) && comp.DNA == dna.DNA)
            return;

        ActivateProtection((uid, comp), args.Equipee, args.Slot);
    }

    private void OnUnequip(EntityUid uid, HardsuitIdentificationComponent comp, GotUnequippedEvent args)
    {
        if (!comp.Activated)
            return;

        TriggerPunishment(args.Equipee, comp);
    }

    private void OnDnaChanged(Entity<DnaComponent> ent, ref GenerateDnaEvent args)
    {
        TryActivateEquippedItems(ent.Owner, DissolveTrigger.DnaChange);
    }

    private void OnZombieStartup(Entity<ZombieComponent> ent, ref ComponentStartup args)
    {
        TryActivateEquippedItems(ent.Owner, DissolveTrigger.Undead);
    }

    private void OnNecroficationStarted(Entity<DnaComponent> ent, ref NecroficationStartedEvent args)
    {
        TryActivateEquippedItems(ent.Owner, DissolveTrigger.Undead);
    }

    private void TryActivateEquippedItems(EntityUid wearer, DissolveTrigger trigger)
    {
        var slots = _inventory.GetSlotEnumerator(wearer);
        while (slots.NextItem(out var equipment, out var slot))
        {
            if (!TryComp<HardsuitIdentificationComponent>(equipment, out var comp) ||
                !comp.DNAWasStored ||
                comp.Activated)
            {
                continue;
            }

            if (!ShouldDissolve(wearer, comp, trigger))
                continue;

            ActivateProtection((equipment, comp), wearer, slot.Name);

            // One acidifier is sufficient, but every nonlethal protected item should be removed.
            if (!comp.Nonlethal)
                return;
        }
    }

    private bool ShouldDissolve(EntityUid wearer, HardsuitIdentificationComponent comp, DissolveTrigger trigger)
    {
        return trigger switch
        {
            DissolveTrigger.DnaChange => comp.DissolveOnDnaChange
                && (!TryComp<DnaComponent>(wearer, out var dna) || comp.DNA != dna.DNA),
            DissolveTrigger.Undead => comp.DissolveOnUndead,
            _ => false,
        };
    }

    private enum DissolveTrigger
    {
        DnaChange,

        Undead,
    }

    private void ActivateProtection(Entity<HardsuitIdentificationComponent> equipment, EntityUid wearer, string slot)
    {
        if (!Exists(wearer))
            return;

        var (uid, comp) = equipment;
        _audio.PlayPvs(comp.WrongOwnerSound, uid);

        if (comp.Nonlethal)
        {
            Timer.Spawn(0,
                () =>
                {
                    _popupSystem.PopupEntity(
                        Loc.GetString("hardsuit-identification-error"),
                        wearer,
                        wearer);
                    _inventory.TryUnequip(wearer, slot, true, true);
                });
            return;
        }

        comp.Activated = true;

        _adminLogger.Add(LogType.Trigger, LogImpact.Medium,
            $"{ToPrettyString(wearer):user} activated hardsuit acidification system of {ToPrettyString(uid):target}");

        EnsureComp<UnremoveableComponent>(uid);

        comp.PunishmentImplantEntity = _implants.AddImplant(wearer, comp.PunishmentImplant);
        // The implant is the item's, not the wearer's: no button for them to press.
        if (TryComp<SubdermalImplantComponent>(comp.PunishmentImplantEntity, out var implant) && implant.Action is { } action)
            _actions.RemoveAction(wearer, action);

        _popupSystem.PopupEntity(
            Loc.GetString("hardsuit-identification-error-spikes"),
            wearer,
            wearer,
            Shared.Popups.PopupType.Large);

        // The item counts down itself, whether it has a voice or not (a backpack has none).
        Timer.Spawn(1000,
            () => _chat.TrySendInGameICMessage(uid,
                Loc.GetString("hardsuit-identification-error"),
                InGameICChatType.Speak, true, ignoreActionBlocker: true));

        Timer.Spawn(1500,
            () => { if (TryComp(wearer, out VocalComponent? v)) _vocal.TryPlayScreamSound(wearer, v); });

        Timer.Spawn(2000,
            () => _chat.TrySendInGameICMessage(uid, "3", InGameICChatType.Speak, true, ignoreActionBlocker: true));

        Timer.Spawn(2500,
            () => { if (TryComp(wearer, out VocalComponent? v)) _vocal.TryPlayScreamSound(wearer, v); });

        Timer.Spawn(3000,
            () => _chat.TrySendInGameICMessage(uid, "2", InGameICChatType.Speak, true, ignoreActionBlocker: true));

        Timer.Spawn(3500,
            () => { if (TryComp(wearer, out VocalComponent? v)) _vocal.TryPlayScreamSound(wearer, v); });

        Timer.Spawn(4000,
            () =>
            {
                _chat.TrySendInGameICMessage(uid, "1", InGameICChatType.Speak, true, ignoreActionBlocker: true);
                if (TryComp(wearer, out VocalComponent? v)) _vocal.TryPlayScreamSound(wearer, v);
            });

        Timer.Spawn(5000,
            () => TriggerPunishment(wearer, comp));
    }

    private void TriggerPunishment(EntityUid wearer, HardsuitIdentificationComponent comp)
    {
        if (comp.PunishmentTriggered ||
            comp.PunishmentImplantEntity is not { } implant ||
            !Exists(implant) ||
            !Exists(wearer))
        {
            return;
        }

        comp.PunishmentTriggered = true;
        var ev = new ActivateImplantEvent { Performer = wearer };
        RaiseLocalEvent(implant, ev);
    }

    private void OnGetActions(EntityUid uid, HardsuitIdentificationComponent comp, GetItemActionsEvent args)
    {
        if (comp.DNAWasStored == false)
        {
            args.AddAction(ref comp.ActionEntity, comp.Action);
        }
    }

    public void OnDNAStore(EntityUid uid, HardsuitIdentificationComponent comp, StoreDNAActionEvent args)
    {
        if (args.Handled)
            return;

        if (comp.DNAWasStored == true)
        {
            _popupSystem.PopupEntity(Loc.GetString("hardsuit-identification-dna-already-stored"), args.Performer, args.Performer);
        }
        else
        {
            if (TryComp(args.Performer, out DnaComponent? dna) && dna.DNA != null)
            {
                comp.DNA = dna.DNA;
                comp.DNAWasStored = true;

                _popupSystem.PopupEntity(Loc.GetString("hardsuit-identification-dna-was-stored"), args.Performer, args.Performer);
            }
            else
            {
                _popupSystem.PopupEntity(Loc.GetString("hardsuit-identification-dna-not-presented"), args.Performer, args.Performer);
            }
        }

        args.Handled = true;
    }

    /// <summary>
    /// A bag with protection takes the emag in as an item on a plain click, so the emag is also offered from the menu.
    /// </summary>
    private void OnGetEmagVerb(Entity<HardsuitIdentificationComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (!ent.Comp.CanEmag || !args.CanAccess || !args.CanInteract ||
            args.Using is not { } emag || !HasComp<EmagComponent>(emag))
            return;

        var user = args.User;
        var target = args.Target;
        args.Verbs.Add(new UtilityVerb
        {
            Text = Loc.GetString("hardsuit-identification-emag-verb"),
            Act = () => _emag.TryEmagEffect(emag, user, target),
        });
    }

    public void OnEmagged(EntityUid uid, HardsuitIdentificationComponent comp, GotEmaggedEvent args)
    {
        if (!comp.CanEmag)
            return;

        _audio.PlayPvs(comp.SparkSound, uid);

        if (comp.Activated)
        {
            _popupSystem.PopupEntity(Loc.GetString("hardsuit-identification-on-emagged-late"), uid);
        }
        else
        {
            _popupSystem.PopupEntity(Loc.GetString("hardsuit-identification-on-emagged"), uid);
        }

        RemComp<HardsuitIdentificationComponent>(uid);

        args.Handled = true;
    }
}
