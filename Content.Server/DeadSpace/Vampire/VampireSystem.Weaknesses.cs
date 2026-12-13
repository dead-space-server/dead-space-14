// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Atmos.EntitySystems;
using Content.Server.Bible.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Hands;
using Content.Shared.Mind;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Speech.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private BlurryVisionSystem _blur = default!;
    [Dependency] private FlammableSystem _vampireFire = default!;

    private static readonly EntProtoId Starvation = "VampireStarvationStatus";
    private static readonly EntProtoId HolySlow = "VampireHolyWaterSlowStatus";
    private static readonly EntProtoId BrokenMasquerade = "VampireBrokenMasqueradeStatus";
    private static readonly EntProtoId Garlic = "FoodGarlic";
    internal const int MasqueradeWitnessLimit = 3;

    private void InitializeWeaknesses()
    {
        SubscribeLocalEvent<VampireComponent, VampireHolyWaterExposureEvent>(OnHolyWater);
        SubscribeLocalEvent<VampireComponent, GetBlurEvent>(OnHolyWaterBlur);
        SubscribeLocalEvent<VampireComponent, BeforeEquippingHandEvent>(OnVampirePickup);
        SubscribeLocalEvent<VampireComponent, IngestingEvent>(OnVampireIngesting);
    }

    private void OnVampirePickup(Entity<VampireComponent> vampire, ref BeforeEquippingHandEvent args)
    {
        if (args.Cancelled)
            return;

        if (MetaData(args.Item).EntityPrototype?.ID == Garlic.Id)
        {
            args.Cancelled = true;
            _popup.PopupEntity(Loc.GetString("vampire-garlic-pickup"), vampire, vampire);
            return;
        }

        if (!HasComp<BibleComponent>(args.Item))
            return;

        args.Cancelled = true;
        _transform.DropNextTo(args.Item, vampire.Owner);
        _popup.PopupEntity(Loc.GetString("vampire-bible-pickup"), vampire, vampire, PopupType.MediumCaution);
        if (TryComp<FlammableComponent>(vampire, out var flammable))
        {
            _vampireFire.AdjustFireStacks(vampire, 2f, flammable);
            _vampireFire.Ignite(vampire, args.Item, flammable);
        }

        _damage.TryChangeDamage(vampire.Owner, new DamageSpecifier { DamageDict = { ["Holy"] = 10 } },
            ignoreResistances: true, origin: args.Item);
    }

    private void OnVampireIngesting(Entity<VampireComponent> vampire, ref IngestingEvent args)
    {
        if (args.Split.Volume <= 0 || !TryComp<FlavorProfileComponent>(args.Food, out var flavor) || !flavor.Flavors.Contains("garlic"))
            return;

        _damage.TryChangeDamage(vampire.Owner, new DamageSpecifier { DamageDict = { ["Poison"] = 5 } },
            ignoreResistances: true, origin: args.Food);
    }

    private void OnHolyWater(Entity<VampireComponent> vampire, ref VampireHolyWaterExposureEvent args)
    {
        if (!_mobs.IsAlive(vampire))
            return;

        var now = _timing.CurTime;
        if (vampire.Comp.HolyWaterUntil <= now)
            _popup.PopupEntity(Loc.GetString("vampire-holy-water-exposure"), vampire, vampire, PopupType.LargeCaution);

        vampire.Comp.HolyWaterUntil = now + TimeSpan.FromSeconds(40);
        vampire.Comp.HolyBlurUntil = now + TimeSpan.FromSeconds(2);
        _status.TrySetStatusEffectDuration(vampire, HolySlow, TimeSpan.FromSeconds(5));
        _blur.UpdateBlurMagnitude(vampire.Owner);

        if (args.Scream && vampire.Comp.NextHolyWaterScream <= now &&
            TryComp<VocalComponent>(vampire, out var vocal) &&
            _vampireChat.TryEmoteWithChat(vampire, vocal.ScreamId, ignoreActionBlocker: true, forceEmote: true))
            vampire.Comp.NextHolyWaterScream = now + TimeSpan.FromSeconds(2);
    }

    private void OnHolyWaterBlur(EntityUid uid, VampireComponent vampire, GetBlurEvent args)
    {
        if (vampire.HolyBlurUntil > _timing.CurTime)
            args.Blur += 5f;
    }

    private bool FeedingBlocked(Entity<VampireComponent> vampire, bool silent = false)
    {
        if (vampire.Comp.HolyWaterUntil <= _timing.CurTime)
            return false;

        if (!silent)
            _popup.PopupEntity(Loc.GetString("vampire-holy-water-feed-blocked"), vampire, vampire, PopupType.MediumCaution);
        return true;
    }

    private bool BiteBlocked(EntityUid vampire, EntityUid target)
    {
        var attempt = new IngestionAttemptEvent(IngestionSystem.DefaultFlags);
        RaiseLocalEvent(vampire, ref attempt);
        if (attempt.Cancelled)
        {
            if (attempt.Blocker is { } blocker)
                _popup.PopupEntity(Loc.GetString("ingestion-remove-mask", ("entity", blocker)), vampire, vampire);
            return true;
        }

        if (!_gazeInventory.TryGetSlotEntity(target, "neck", out var item) || MetaData(item.Value).EntityPrototype?.ID != Garlic.Id)
            return false;

        _popup.PopupEntity(Loc.GetString("vampire-feed-garlic"), vampire, vampire, PopupType.MediumCaution);
        return true;
    }

    private void RefreshStarvation(Entity<VampireComponent> vampire)
    {
        var starving = vampire.Comp.Blood == 0;
        _bloodstream.SetNaturalBloodlossRecoveryBlocked(vampire.Owner, starving);
        if (starving)
            _status.TrySetStatusEffectDuration(vampire, Starvation);
        else
            _status.TryRemoveStatusEffect(vampire, Starvation);
    }

    internal int CountMasqueradeWitnesses(VampireComponent vampire)
    {
        var count = 0;
        foreach (var witness in vampire.Witnesses)
        {
            if (TryComp<MindComponent>(witness, out var mind) && mind.OwnedEntity is { } body &&
                !TerminatingOrDeleted(body) && !_mobs.IsDead(body) &&
                !HasComp<VampireThrallComponent>(body) && !HasComp<VampireComponent>(body))
                count++;
        }

        return count;
    }

    private void RefreshMasquerade(Entity<VampireComponent> vampire, int witnesses)
    {
        var broken = vampire.Comp.ClanWar == null && witnesses >= MasqueradeWitnessLimit;
        if (broken && !_status.TryGetStatusEffect(vampire, BrokenMasquerade, out _))
            _status.TrySetStatusEffectDuration(vampire, BrokenMasquerade);

        if (vampire.Comp.MasqueradeBroken == broken)
            return;

        vampire.Comp.MasqueradeBroken = broken;
        if (!broken)
            _status.TryRemoveStatusEffect(vampire, BrokenMasquerade);

        ChangeBlood(vampire, 0);
    }

    private void UpdateWeaknesses(Entity<VampireComponent> vampire)
    {
        var now = _timing.CurTime;
        if (vampire.Comp.HolyBlurUntil is { } blurUntil && blurUntil <= now)
        {
            vampire.Comp.HolyBlurUntil = null;
            _blur.UpdateBlurMagnitude(vampire.Owner);
        }

        if (vampire.Comp.NextWeaknessTick > now)
            return;

        vampire.Comp.NextWeaknessTick = now + TimeSpan.FromSeconds(1);
        if (vampire.Comp.Witnesses.Count >= MasqueradeWitnessLimit)
            RefreshMasquerade(vampire, CountMasqueradeWitnesses(vampire.Comp));

        if (vampire.Comp.Blood == 0)
        {
            if (!_status.TryGetStatusEffect(vampire, Starvation, out _))
                RefreshStarvation(vampire);
            _damage.TryChangeDamage(vampire.Owner, new DamageSpecifier { DamageDict = { ["Bloodloss"] = 0.5f } },
                ignoreResistances: true, interruptsDoAfters: false);
        }

        if (vampire.Comp.Blood <= 10 && vampire.Comp.NextThirstWarning <= now)
        {
            var empty = vampire.Comp.Blood == 0;
            vampire.Comp.NextThirstWarning = now + TimeSpan.FromSeconds(empty ? 6 : 20);
            _popup.PopupEntity(Loc.GetString(empty ? "vampire-starvation-warning" : "vampire-thirst-warning"),
                vampire, vampire, empty ? PopupType.LargeCaution : PopupType.MediumCaution);
        }

        if (TryComp<DamageableComponent>(vampire, out var damage) &&
            damage.Damage.DamageDict.TryGetValue("Holy", out var holy) && holy > 0)
            _damage.TryChangeDamage(vampire.Owner, new DamageSpecifier { DamageDict = { ["Holy"] = -0.5f } },
                ignoreResistances: true, interruptsDoAfters: false);
    }

    private void AllowHolyDamage(Entity<VampireComponent> vampire)
    {
        if (!TryComp<DamageableComponent>(vampire, out var damage))
            return;

        var supported = new DamageSpecifier(damage.Damage);
        if (supported.DamageDict.TryAdd("Holy", 0))
            _damage.SetDamageSpecifier((vampire.Owner, damage), supported);
    }
}
