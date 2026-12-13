// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Construction.Components;
using Content.Shared.Eye;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared.Player;
using Content.Shared.Atmos;
using Content.Shared.Bed.Sleep;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Examine;
using Content.Shared.Gravity;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Slippery;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private SleepingSystem _vampireSleep = default!;
    [Dependency] private BarotraumaSystem _barotrauma = default!;

    [Dependency] private SharedAppearanceSystem _havenAppearance = default!;
    [Dependency] private PvsOverrideSystem _havenPvs = default!;
    [Dependency] private VisibilitySystem _havenVisibility = default!;
    [Dependency] private FixtureSystem _havenFixtures = default!;
    [Dependency] private SlipperySystem _havenSlippery = default!;
    [Dependency] private SharedGravitySystem _havenGravity = default!;

    private const string HavenTripFixture = "havenTrip";

    private void InitializeHavens()
    {
        SubscribeLocalEvent<VampireHavenComponent, StorageBeforeOpenEvent>(OnHavenOpened);
        SubscribeLocalEvent<VampireHavenComponent, EntInsertedIntoContainerMessage>(OnHavenContentsInserted);
        SubscribeLocalEvent<VampireHavenComponent, StorageOpenAttemptEvent>(OnHavenOpenAttempt);
        SubscribeLocalEvent<VampireHavenComponent, SlipEvent>(OnHavenSlip);
        SubscribeLocalEvent<VampireHavenComponent, StartCollideEvent>(OnHavenTripContact);
        SubscribeLocalEvent<VampireHavenComponent, MapInitEvent>(OnHavenMapInit);
        SubscribeLocalEvent<VampireHavenComponent, ComponentShutdown>(OnHavenShutdown);
        SubscribeLocalEvent<VampireComponent, PlayerAttachedEvent>(OnHavenOwnerAttached);
        SubscribeLocalEvent<VampireComponent, PlayerDetachedEvent>(OnHavenOwnerDetached);
        SubscribeLocalEvent<EntityStorageComponent, GetVerbsEvent<Verb>>(OnOrdinaryCoffinVerbs);
        SubscribeLocalEvent<VampireHavenComponent, GetVerbsEvent<Verb>>(OnHavenVerbs);
        SubscribeLocalEvent<VampireHavenComponent, ExaminedEvent>(OnHavenExamined);
        SubscribeLocalEvent<VampireComponent, RefreshPressureImmunityEvent>(OnRefreshHavenPressure);
        SubscribeLocalEvent<VampireComponent, EntGotInsertedIntoContainerMessage>(OnEnteredHaven);
        SubscribeLocalEvent<VampireComponent, EntGotRemovedFromContainerMessage>(OnLeftHaven);
    }

    internal void RefreshHavenPressure(EntityUid vampire) => _barotrauma.RefreshPressureImmunity(vampire);

    private void OnRefreshHavenPressure(Entity<VampireComponent> vampire, ref RefreshPressureImmunityEvent args)
    {
        if (vampire.Comp.LifeStage < ComponentLifeStage.Stopping && vampire.Comp.Coffin is { } coffin &&
            TryComp<VampireHavenComponent>(coffin, out var haven) && haven.Master == vampire.Owner &&
            TryComp<EntityStorageComponent>(coffin, out var storage) && storage.Contents.Contains(vampire.Owner))
            args.IsImmune = true;
    }

    private void OnEnteredHaven(Entity<VampireComponent> vampire, ref EntGotInsertedIntoContainerMessage args)
    {
        if (args.Container.Owner == vampire.Comp.Coffin)
            RefreshHavenPressure(vampire);
    }

    private void OnLeftHaven(Entity<VampireComponent> vampire, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Container.Owner == vampire.Comp.Coffin)
            RefreshHavenPressure(vampire);
    }

    private void OnHavenVerbs(Entity<VampireHavenComponent> haven, ref GetVerbsEvent<Verb> args)
    {
        if (haven.Comp.Master != args.User || !args.CanAccess || !args.CanInteract ||
            !TryComp<VampireComponent>(args.User, out var vampire) ||
            vampire.RestAvailable > _timing.CurTime || vampire.RestEnds is not null)
            return;

        var owner = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("vampire-haven-rest"),
            Act = () => BeginRest((owner, vampire), haven),
        });
    }

    private void OnHavenExamined(Entity<VampireHavenComponent> haven, ref ExaminedEvent args)
    {
        if (haven.Comp.Master == args.Examiner)
            args.PushText(Loc.GetString("vampire-haven-owned"));
    }

    private void OnHavenMapInit(EntityUid uid, VampireHavenComponent haven, MapInitEvent args) =>
        RemComp<ConstructionComponent>(uid);

    private void OnHavenShutdown(Entity<VampireHavenComponent> haven, ref ComponentShutdown args)
    {
        if (haven.Comp.Master is not { } master ||
            !TryComp<VampireComponent>(master, out var vampire) ||
            vampire.Coffin != haven.Owner || TerminatingOrDeleted(master))
            return;

        vampire.Coffin = null;
        RefreshCodex((master, vampire));
    }

    private void OnHavenOpenAttempt(Entity<VampireHavenComponent> haven, ref StorageOpenAttemptEvent args)
    {
        if (haven.Comp.Master is not { } owner ||
            !TryComp<VampireComponent>(owner, out var vampire) ||
            Transform(owner).ParentUid != haven.Owner ||
            vampire.Profile != null && vampire.EmergeAt == null)
            return;

        args.Cancelled = true;
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("vampire-haven-awaiting-clan"), haven, args.User);
    }

    private void OnHavenOwnerAttached(EntityUid uid, VampireComponent vampire, PlayerAttachedEvent args)
    {
        if (vampire.Coffin is { } coffin && TryComp<VampireHavenComponent>(coffin, out var haven) && haven.Disguised)
            _havenPvs.AddForceSend(coffin, args.Player);
    }

    private void OnHavenOwnerDetached(EntityUid uid, VampireComponent vampire, PlayerDetachedEvent args)
    {
        if (vampire.Coffin is { } coffin && TryComp<VampireHavenComponent>(coffin, out var haven) && haven.Disguised)
            _havenPvs.RemoveForceSend(coffin, args.Player);
    }

    private bool ToggleHavenDisguise(Entity<VampireComponent> caster)
    {
        if (caster.Comp.Coffin is not { } coffin || !TryComp<VampireHavenComponent>(coffin, out var haven) ||
            !TryComp<EntityStorageComponent>(coffin, out var storage) || storage.Open ||
            !_interaction.InRangeUnobstructed(caster.Owner, coffin, range: 2f))
            return false;

        if (!haven.Disguised && storage.Contents.ContainedEntities.Any(uid => HasComp<MobStateComponent>(uid)))
        {
            _popup.PopupEntity(Loc.GetString("vampire-haven-occupied"), caster, caster);
            return false;
        }

        SetHavenDisguise((coffin, haven), !haven.Disguised);
        return true;
    }

    private void OnHavenContentsInserted(Entity<VampireHavenComponent> haven, ref EntInsertedIntoContainerMessage args)
    {
        if (haven.Comp.Disguised && HasComp<MobStateComponent>(args.Entity) &&
            TryComp<EntityStorageComponent>(haven, out var storage) && args.Container == storage.Contents)
            SetHavenDisguise(haven, false);
    }

    private void OnHavenOpened(Entity<VampireHavenComponent> haven, ref StorageBeforeOpenEvent args)
    {
        if (TryComp<EntityStorageComponent>(haven, out var storage))
            storage.OpenOnMove = true;

        if (haven.Comp.Disguised)
            SetHavenDisguise(haven, false);
    }

    private void OnHavenSlip(Entity<VampireHavenComponent> haven, ref SlipEvent args)
    {
        if (haven.Comp.Disguised)
            _storage.OpenStorage(haven);
    }

    private void OnHavenTripContact(Entity<VampireHavenComponent> haven, ref StartCollideEvent args)
    {
        if (!haven.Comp.Disguised || args.OurFixtureId != HavenTripFixture || args.OtherEntity == haven.Comp.Master ||
            !args.OtherFixture.Hard || args.OtherBody.BodyStatus != BodyStatus.OnGround ||
            !_mobs.IsAlive(args.OtherEntity) || _havenGravity.IsWeightless(args.OtherEntity) ||
            !TryComp<SlipperyComponent>(haven, out var slippery))
            return;

        _havenSlippery.TrySlip(haven, slippery, args.OtherEntity, requiresContact: false);
    }

    private void SetHavenDisguise(Entity<VampireHavenComponent> haven, bool disguised)
    {
        haven.Comp.Disguised = disguised;
        if (TryComp<FixturesComponent>(haven, out var fixtures) && fixtures.Fixtures.TryGetValue("fix1", out var collider))
        {
            _disciplinePhysics.SetHard(haven, collider, !disguised, fixtures);
            if (disguised)
            {
                var footprint = new PolygonShape();
                footprint.SetAsBox(Box2.UnitCentered);
                _havenFixtures.TryCreateFixture(haven, footprint, HavenTripFixture, density: 0f, hard: false,
                    collisionLayer: (int) CollisionGroup.SlipLayer, manager: fixtures);
            }
            else
                _havenFixtures.DestroyFixture(haven, HavenTripFixture, manager: fixtures);
        }

        if (disguised)
            EnsureComp<SlipperyComponent>(haven);
        else
            RemComp<SlipperyComponent>(haven);

        _havenVisibility.SetLayer(haven.Owner, (ushort) (disguised ? VisibilityFlags.VampireHaven : VisibilityFlags.Normal));
        if (TryComp<ActorComponent>(haven.Comp.Master, out var actor))
        {
            if (disguised)
                _havenPvs.AddForceSend(haven.Owner, actor.PlayerSession);
            else
                _havenPvs.RemoveForceSend(haven.Owner, actor.PlayerSession);
        }
    }

    private bool BeginRest(Entity<VampireComponent> vampire, Entity<VampireHavenComponent> haven, bool empowered = false) =>
        haven.Comp.Master == vampire.Owner && BeginCoffinRest(vampire, haven.Owner, empowered);

    private void OnOrdinaryCoffinVerbs(Entity<EntityStorageComponent> coffin, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || MetaData(coffin).EntityPrototype?.ID != "CrateCoffin" ||
            !TryComp<VampireComponent>(args.User, out var vampire) || vampire.Profile == null)
            return;

        var owner = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("vampire-haven-rest"),
            Act = () => BeginCoffinRest((owner, vampire), coffin.Owner, empowered: false),
        });
    }

    private bool BeginCoffinRest(Entity<VampireComponent> vampire, EntityUid coffin, bool empowered)
    {
        if (vampire.Comp.RestEnds != null ||
            vampire.Comp.RestAvailable > _timing.CurTime || !_mobs.IsAlive(vampire) ||
            !_interaction.InRangeUnobstructed(vampire.Owner, coffin, range: 1.5f) ||
            !TryComp<EntityStorageComponent>(coffin, out var storage) ||
            (storage.Contents.ContainedEntities.Count != 0 && Transform(vampire).ParentUid != coffin))
            return false;

        if (storage.Open)
            _storage.CloseStorage(coffin, storage);

        if (Transform(vampire).ParentUid != coffin)
        {
            if (storage.Contents.ContainedEntities.Count != 0 || !_storage.Insert(vampire, coffin, storage))
                return false;
        }

        if (!_vampireSleep.TrySleeping(vampire.Owner))
            return false;

        Reveal(vampire);
        vampire.Comp.EmpoweredRest = empowered;
        vampire.Comp.RestCoffin = coffin;
        vampire.Comp.RestEnds = _timing.CurTime + TimeSpan.FromSeconds(16);
        vampire.Comp.RestPulse = _timing.CurTime + TimeSpan.FromSeconds(2);
        vampire.Comp.RestAvailable = _timing.CurTime + TimeSpan.FromSeconds(75);
        _popup.PopupEntity(Loc.GetString("vampire-haven-resting"), vampire, vampire);
        return true;
    }

    private void UpdateBloodAndRest(Entity<VampireComponent> vampire)
    {
        var now = _timing.CurTime;
        if (now >= vampire.Comp.BloodDue)
        {
            vampire.Comp.BloodDue = now + TimeSpan.FromSeconds(45);
            ChangeBlood(vampire, -vampire.Comp.Profile.Metabolism);
        }

        if (vampire.Comp.FrenzyUntil is { } frenzy && frenzy <= now)
        {
            vampire.Comp.FrenzyUntil = null;
            _speed.RefreshMovementSpeedModifiers(vampire);
        }

        if (vampire.Comp.HasteUntil is { } haste && haste <= now)
        {
            vampire.Comp.HasteUntil = null;
            _speed.RefreshMovementSpeedModifiers(vampire);
        }

        if (vampire.Comp.RestEnds is not { } restEnds)
            return;

        if (vampire.Comp.RestCoffin is not { } coffin ||
            !TryComp<EntityStorageComponent>(coffin, out var storage) ||
            storage.Open || Transform(vampire).ParentUid != coffin ||
            !HasComp<SleepingComponent>(vampire))
        {
            EndRest(vampire);
            _popup.PopupEntity(Loc.GetString("vampire-haven-interrupted"), vampire, vampire);
            return;
        }

        if (now >= vampire.Comp.RestPulse)
        {
            vampire.Comp.RestPulse = now + TimeSpan.FromSeconds(2);
            RestoreAfterFeeding(vampire, vampire.Comp.EmpoweredRest ? 18 : coffin == vampire.Comp.Coffin ? 6 : 2);
            if (vampire.Comp.EmpoweredRest)
                _bloodstream.TryModifyBloodLevel(vampire.Owner, vampire.Comp.ScaleWhole(12));
        }

        if (now < restEnds)
            return;

        EndRest(vampire);
        if (coffin == vampire.Comp.Coffin)
            ChangeBlood(vampire, Math.Max(0, vampire.Comp.ScaleWhole(10) - vampire.Comp.Blood));
        _popup.PopupEntity(Loc.GetString("vampire-haven-rested"), vampire, vampire);
    }

    private void EndRest(Entity<VampireComponent> vampire)
    {
        if (vampire.Comp.RestEnds == null)
            return;

        vampire.Comp.RestEnds = null;
        vampire.Comp.EmpoweredRest = false;
        vampire.Comp.RestCoffin = null;
        _vampireSleep.TryWaking(vampire.Owner);
    }

    private void RestoreAfterFeeding(Entity<VampireComponent> vampire, int consumed)
    {
        var amount = -consumed * 0.5f * vampire.Comp.PowerMultiplier;
        _damage.TryChangeDamage(vampire.Owner, new DamageSpecifier
        {
            DamageDict = { ["Slash"] = amount, ["Piercing"] = amount, ["Blunt"] = amount, ["Heat"] = amount },
        }, interruptsDoAfters: false);
    }
}
