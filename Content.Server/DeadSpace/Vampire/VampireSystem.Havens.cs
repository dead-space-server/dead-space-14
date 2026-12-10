// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Bed.Sleep;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Examine;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private SleepingSystem _vampireSleep = default!;
    [Dependency] private BarotraumaSystem _barotrauma = default!;

    [Dependency] private SharedAppearanceSystem _havenAppearance = default!;
    [Dependency] private MetaDataSystem _havenMetadata = default!;

    private void InitializeHavens()
    {
        SubscribeLocalEvent<VampireHavenComponent, StorageBeforeOpenEvent>(OnHavenOpened);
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

    private bool ToggleHavenDisguise(Entity<VampireComponent> caster)
    {
        if (caster.Comp.Coffin is not { } coffin || !TryComp<VampireHavenComponent>(coffin, out var haven) ||
            !TryComp<EntityStorageComponent>(coffin, out var storage) || storage.Open ||
            !_interaction.InRangeUnobstructed(caster.Owner, coffin, range: 2f))
            return false;

        SetHavenDisguise((coffin, haven), !haven.Disguised);
        return true;
    }

    private void OnHavenOpened(Entity<VampireHavenComponent> haven, ref StorageBeforeOpenEvent args)
    {
        if (haven.Comp.Disguised)
            SetHavenDisguise(haven, false);
    }

    private void SetHavenDisguise(Entity<VampireHavenComponent> haven, bool disguised)
    {
        haven.Comp.Disguised = disguised;
        _havenAppearance.SetData(haven, VampireHavenVisuals.Disguised, disguised);
        _havenMetadata.SetEntityName(haven, Loc.GetString(disguised ? "vampire-haven-disguise-name" : "vampire-haven-real-name"));
        _havenMetadata.SetEntityDescription(haven, Loc.GetString(disguised ? "vampire-haven-disguise-desc" : "vampire-haven-real-desc"));
    }

    private bool BeginRest(Entity<VampireComponent> vampire, Entity<VampireHavenComponent> haven, bool empowered = false)
    {
        if (haven.Comp.Master != vampire.Owner || vampire.Comp.RestEnds != null ||
            vampire.Comp.RestAvailable > _timing.CurTime || !_mobs.IsAlive(vampire) ||
            !_interaction.InRangeUnobstructed(vampire.Owner, haven.Owner, range: 1.5f) ||
            !TryComp<EntityStorageComponent>(haven, out var storage) ||
            (storage.Contents.ContainedEntities.Count != 0 && Transform(vampire).ParentUid != haven.Owner))
            return false;

        if (storage.Open)
            _storage.CloseStorage(haven, storage);

        if (Transform(vampire).ParentUid != haven.Owner)
        {
            if (storage.Contents.ContainedEntities.Count != 0 || !_storage.Insert(vampire, haven, storage))
                return false;
        }

        if (!_vampireSleep.TrySleeping(vampire.Owner))
            return false;

        Reveal(vampire);
        vampire.Comp.EmpoweredRest = empowered;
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

        if (vampire.Comp.Coffin is not { } coffin ||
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
            RestoreAfterFeeding(vampire, vampire.Comp.EmpoweredRest ? 18 : 6);
            if (vampire.Comp.EmpoweredRest)
                _bloodstream.TryModifyBloodLevel(vampire.Owner, vampire.Comp.ScaleWhole(12));
        }

        if (now < restEnds)
            return;

        EndRest(vampire);
        ChangeBlood(vampire, Math.Max(0, vampire.Comp.ScaleWhole(10) - vampire.Comp.Blood));
        _popup.PopupEntity(Loc.GetString("vampire-haven-rested"), vampire, vampire);
    }

    private void EndRest(Entity<VampireComponent> vampire)
    {
        if (vampire.Comp.RestEnds == null)
            return;

        vampire.Comp.RestEnds = null;
        vampire.Comp.EmpoweredRest = false;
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
