// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Fluids.EntitySystems;
using Content.Shared.Body.Part;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Doors.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Surgery;

[RegisterComponent]
public sealed partial class SurgeryCrawlingHandComponent : Component
{
    public EntityUid? Original;
    public TimeSpan NextGesture;
}

public sealed partial class SurgeryCrawlingHandSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private static readonly FixedPoint2 Dose = FixedPoint2.New(5);
    private static readonly SoundSpecifier Knock = new SoundPathSpecifier("/Audio/Effects/glass_knock.ogg");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LimbFleshComponent, GetVerbsEvent<AlternativeVerb>>(OnSevered);
        SubscribeLocalEvent<SurgeryCrawlingHandComponent, GetVerbsEvent<AlternativeVerb>>(OnLiving);
        SubscribeLocalEvent<DoorComponent, GetVerbsEvent<Verb>>(OnDoor);
        SubscribeLocalEvent<SurgeryCrawlingHandComponent, PickupAttemptEvent>(OnPickup);
        SubscribeLocalEvent<BeforeSplashEvent>(OnSplash);
        SubscribeLocalEvent<SurgeryCrawlingHandComponent, ReactionEntityEvent>(OnReaction);
        SubscribeLocalEvent<SurgeryCrawlingHandComponent, MobStateChangedEvent>(OnState);
    }

    private bool Loose(EntityUid part)
    {
        return TryComp<BodyPartComponent>(part, out var limb) && limb is { PartType: BodyPartType.Hand, Body: null }
               && TryComp<LimbFleshComponent>(part, out var flesh) && flesh.Species != "IPC"
               && !_containers.IsEntityInContainer(part);
    }

    private void OnSevered(Entity<LimbFleshComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;
        if (!args.CanAccess || !args.CanInteract || !Loose(ent)
            || !_hands.TryGetActiveItem(user, out var held)
            || !_solutions.TryGetDrainableSolution(held.Value, out _, out var solution)
            || solution.GetTotalPrototypeQuantity("Cognizine") < Dose)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("ds-crawl-animate"),
            Act = () => Animate(ent, user, held.Value),
        });
    }

    public EntityUid? Animate(EntityUid part, EntityUid user, EntityUid vessel)
    {
        if (!Loose(part) || !_hands.TryGetActiveItem(user, out var held) || held != vessel
            || !_solutions.TryGetDrainableSolution(vessel, out var source, out var solution)
            || solution.GetTotalPrototypeQuantity("Cognizine") < Dose)
            return null;

        var mob = SpawnAtPosition("MobSurgeryCrawlingHand", Transform(part).Coordinates);
        var slot = _containers.EnsureContainer<ContainerSlot>(mob, "original-hand");
        if (!_containers.Insert(part, slot))
        {
            QueueDel(mob);
            return null;
        }

        Comp<SurgeryCrawlingHandComponent>(mob).Original = part;
        var donor = Comp<LimbFleshComponent>(part);
        var look = EnsureComp<SurgeryHandAppearanceComponent>(mob);
        look.Species = donor.Species;
        look.Skin = LimbSpeciesRules.Look(donor.Bare, donor.Skin);
        look.Left = Comp<BodyPartComponent>(part).Symmetry == BodyPartSymmetry.Left;
        if (!donor.Bare)
        {
            foreach (var mark in donor.Marks)
            {
                if (mark.MarkingColors.Count == 0)
                    continue;

                look.Marking = mark.MarkingColors[0];
                break;
            }
        }
        Dirty(mob, look);
        _hands.AddHand(mob, "fingers", HandLocation.Middle);
        _solutions.RemoveReagent(source.Value, "Cognizine", Dose);
        return mob;
    }

    private void OnLiving(Entity<SurgeryCrawlingHandComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Original == null)
            return;

        var user = args.User;
        if (user != ent.Owner)
        {
            if (HasComp<HandsComponent>(user) && !HasComp<SurgeryCrawlingHandComponent>(user))
                args.Verbs.Add(new AlternativeVerb { Text = Loc.GetString("ds-crawl-catch"), Act = () => _hands.TryPickupAnyHand(user, ent.Owner) });
            return;
        }

        foreach (var gesture in new[] { "wave", "thumb" })
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("ds-crawl-" + gesture),
                Act = () =>
                {
                    if (_timing.CurTime < ent.Comp.NextGesture)
                        return;
                    ent.Comp.NextGesture = _timing.CurTime + TimeSpan.FromSeconds(2);
                    _popup.PopupEntity(Loc.GetString("ds-crawl-" + gesture + "-message"), ent, Filter.Pvs(ent), true);
                },
            });
        }
    }

    private void OnDoor(Entity<DoorComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !TryComp<SurgeryCrawlingHandComponent>(args.User, out var hand))
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("ds-crawl-knock"),
            Act = () =>
            {
                if (_timing.CurTime < hand.NextGesture || hand.Original == null)
                    return;
                hand.NextGesture = _timing.CurTime + TimeSpan.FromSeconds(2);
                _audio.PlayPvs(Knock, ent);
                _popup.PopupEntity(Loc.GetString("ds-crawl-knock-message"), ent, Filter.Pvs(ent), true);
            },
        });
    }

    private void OnPickup(Entity<SurgeryCrawlingHandComponent> ent, ref PickupAttemptEvent args)
    {
        if (!TryComp<ItemComponent>(args.Item, out var item) || item.Size.Id is not ("Tiny" or "Small"))
            args.Cancel();
    }

    private void OnSplash(ref BeforeSplashEvent args)
    {
        var solution = args.Solution;
        if (solution.GetTotalPrototypeQuantity("ChloralHydrate") < Dose)
            return;

        foreach (var uid in _lookup.GetEntitiesInRange(args.Coordinates, args.Range))
        {
            if (!TryComp<SurgeryCrawlingHandComponent>(uid, out var hand) || hand.Original == null || TerminatingOrDeleted(uid))
                continue;

            if (_containers.TryGetContainingContainer(uid, out var container)
                && container.ID != StorageComponent.ContainerId && !_hands.IsHolding(container.Owner, uid))
                continue;

            solution.RemoveReagent("ChloralHydrate", Dose, ignoreReagentData: true);
            Release((uid, hand), null);
            if (solution.GetTotalPrototypeQuantity("ChloralHydrate") < Dose)
                break;
        }
    }

    private void OnReaction(Entity<SurgeryCrawlingHandComponent> ent, ref ReactionEntityEvent args)
    {
        if (args.Method == ReactionMethod.Touch && args.Reagent.ID == "ChloralHydrate" && args.ReagentQuantity.Quantity >= Dose)
            Release(ent, null);
    }

    private void OnState(Entity<SurgeryCrawlingHandComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            Release(ent, null);
    }

    public void Release(Entity<SurgeryCrawlingHandComponent> ent, EntityUid? user)
    {
        if (TerminatingOrDeleted(ent))
            return;

        EntityUid? holder = null;
        EntityUid? bag = null;
        if (_containers.TryGetContainingContainer(ent.Owner, out var container))
        {
            if (container.ID == StorageComponent.ContainerId && HasComp<StorageComponent>(container.Owner))
            {
                bag = container.Owner;
                _containers.Remove(ent.Owner, container, force: true);
            }
            else if (_hands.IsHolding(container.Owner, ent.Owner))
            {
                holder = container.Owner;
                _hands.TryDrop(container.Owner, ent.Owner, checkActionBlocker: false);
            }
        }

        var original = ent.Comp.Original;
        ent.Comp.Original = null;
        _hands.TryDrop(ent.Owner, checkActionBlocker: false);
        if (original is { } part && !TerminatingOrDeleted(part)
            && _containers.TryGetContainingContainer(part, out var slot)
            && slot.Owner == ent.Owner && slot.ID == "original-hand"
            && _containers.Remove(part, slot, force: true))
        {
            if ((holder ?? user) is { } catcher)
                _hands.TryPickupAnyHand(catcher, part);
            else if (bag is { } storage)
                _storage.Insert(storage, part, out _, playSound: false);
        }

        QueueDel(ent);
    }
}
