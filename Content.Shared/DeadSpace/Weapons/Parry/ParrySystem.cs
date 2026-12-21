// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Alert;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Content.Shared.Inventory.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Whitelist;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Shared.DeadSpace.Weapons.Parry;

public sealed partial class ParrySystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemToggleSystem _itemToggle = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;

    private static readonly ProtoId<TagPrototype> ParryAllTag = "ParryAll";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HandsComponent, BeforeMeleeDamageEvent>(OnBeforeMeleeDamage);
        SubscribeLocalEvent<ParryComponent, HandSelectedEvent>(OnHandSelected);
        SubscribeLocalEvent<ParryComponent, HandDeselectedEvent>(OnHandDeselected);
        SubscribeLocalEvent<ParryComponent, GotUnequippedHandEvent>(OnUnequippedHand);
        SubscribeLocalEvent<ParryComponent, ItemToggledEvent>(OnItemToggled);
        SubscribeLocalEvent<ParryComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<ParryComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeAllEvent<ParryPressedEvent>(OnParryPressed);

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.Parry, new PointerInputCmdHandler(OnParryPressedLocal, outsidePrediction: true))
            .Register<ParrySystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<ParrySystem>();
    }

    private bool OnParryPressedLocal(ICommonSession? session, EntityCoordinates coordinates, EntityUid target)
    {
        if (!_net.IsClient || session?.AttachedEntity is not { } user ||
            !TryGetParryWeapon(user, out var weapon))
        {
            // Let other actions on the same key (such as the Architect's mode switch) handle the press.
            return false;
        }

        RaisePredictiveEvent(new ParryPressedEvent(GetNetEntity(weapon.Owner)));
        return true;
    }

    private void OnParryPressed(ParryPressedEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user ||
            !TryGetParryWeapon(user, out var weapon) ||
            weapon.Owner != GetEntity(args.Weapon) ||
            weapon.Comp.NextParry > _timing.CurTime)
        {
            return;
        }

        weapon.Comp.CooldownStart = _timing.CurTime;
        weapon.Comp.ActiveUntil = _timing.CurTime + weapon.Comp.ParryWindow;
        weapon.Comp.NextParry = weapon.Comp.ActiveUntil + weapon.Comp.FailureCooldown;
        Dirty(weapon);
        UpdateAlert(user, weapon.Comp);
    }

    private void OnBeforeMeleeDamage(Entity<HandsComponent> defender, ref BeforeMeleeDamageEvent args)
    {
        if (args.Attacker == defender.Owner ||
            !TryGetParryWeapon(defender.Owner, out var parryWeapon) ||
            parryWeapon.Comp.ActiveUntil <= _timing.CurTime &&
            (!HasComp<ChangelingAbsoluteEyeComponent>(defender.Owner) || parryWeapon.Comp.NextParry > _timing.CurTime) ||
            !CanParry(parryWeapon, args.Weapon))
        {
            return;
        }

        SetCooldown(parryWeapon, parryWeapon.Comp.SuccessCooldown);
        parryWeapon.Comp.ActiveUntil = TimeSpan.Zero;
        Dirty(parryWeapon);
        args.Cancelled = true;
        StaggerAttacker(args.Weapon);
        if (_net.IsServer)
            KnockBackAttacker(args.Attacker, defender.Owner, parryWeapon.Comp);

        UpdateAlert(defender.Owner, parryWeapon.Comp);

        if (_net.IsServer)
        {
            _audio.PlayPvs(parryWeapon.Comp.SuccessSound, defender.Owner);
            var popup = _random.Prob(parryWeapon.Comp.RarePopupChance)
                ? "parry-success-rare-popup"
                : "parry-success-popup";
            _popup.PopupEntity(Loc.GetString(popup), defender.Owner, PopupType.LargeCaution);
        }
    }

    /// <summary>
    /// A blow that is not a melee attack (a boss rushing, a saw flying in) meets the defender: if the parry of its
    /// held weapon is up and that weapon can parry <paramref name="source"/>, it is spent as a success and true is
    /// returned. The caller decides what the parry does.
    /// </summary>
    public bool TryConsumeParry(EntityUid defender, EntityUid source)
    {
        if (!TryGetParryWeapon(defender, out var parryWeapon) ||
            parryWeapon.Comp.ActiveUntil <= _timing.CurTime ||
            !CanParry(parryWeapon, source))
        {
            return false;
        }

        SetCooldown(parryWeapon, parryWeapon.Comp.SuccessCooldown);
        parryWeapon.Comp.ActiveUntil = TimeSpan.Zero;
        Dirty(parryWeapon);
        UpdateAlert(defender, parryWeapon.Comp);

        if (_net.IsServer)
        {
            _audio.PlayPvs(parryWeapon.Comp.SuccessSound, defender);
            var popup = _random.Prob(parryWeapon.Comp.RarePopupChance)
                ? "parry-success-rare-popup"
                : "parry-success-popup";
            _popup.PopupEntity(Loc.GetString(popup), defender, PopupType.LargeCaution);
        }

        return true;
    }

    private bool CanParry(Entity<ParryComponent> parryWeapon, EntityUid attackingWeapon)
    {
        if (_tag.HasTag(parryWeapon, ParryAllTag))
            return true;

        return !_whitelist.IsWhitelistFail(parryWeapon.Comp.ParryableWeapons, attackingWeapon);
    }

    private void OnHandSelected(Entity<ParryComponent> weapon, ref HandSelectedEvent args)
    {
        if (TryGetParryWeapon(args.User, out var selected) && selected.Owner == weapon.Owner)
            UpdateAlert(args.User, weapon.Comp);
        else
            _alerts.ClearAlert(args.User, weapon.Comp.CooldownAlert);
    }

    private void OnHandDeselected(Entity<ParryComponent> weapon, ref HandDeselectedEvent args)
    {
        _alerts.ClearAlert(args.User, weapon.Comp.CooldownAlert);
    }

    private void OnUnequippedHand(Entity<ParryComponent> weapon, ref GotUnequippedHandEvent args)
    {
        if (!TryGetParryWeapon(args.User, out _))
            _alerts.ClearAlert(args.User, weapon.Comp.CooldownAlert);
    }

    /// <summary>Claws put on: they are the weapon now if the hand is empty.</summary>
    private void OnEquipped(Entity<ParryComponent> weapon, ref GotEquippedEvent args)
    {
        if (TryGetParryWeapon(args.Equipee, out var active) && active.Owner == weapon.Owner)
            UpdateAlert(args.Equipee, weapon.Comp);
    }

    private void OnUnequipped(Entity<ParryComponent> weapon, ref GotUnequippedEvent args)
    {
        if (!TryGetParryWeapon(args.Equipee, out _))
            _alerts.ClearAlert(args.Equipee, weapon.Comp.CooldownAlert);
    }

    private void OnItemToggled(Entity<ParryComponent> weapon, ref ItemToggledEvent args)
    {
        if (!args.Activated && weapon.Comp.RequiresActiveToggle)
        {
            weapon.Comp.ActiveUntil = TimeSpan.Zero;
            Dirty(weapon);
        }

        if (args.User is not { } user)
            return;

        if (TryGetParryWeapon(user, out var active) && active.Owner == weapon.Owner)
            UpdateAlert(user, weapon.Comp);
        else
            _alerts.ClearAlert(user, weapon.Comp.CooldownAlert);
    }

    private void UpdateAlert(EntityUid user, ParryComponent component)
    {
        var cooldown = component.NextParry > _timing.CurTime
            ? (component.CooldownStart, component.NextParry)
            : ((TimeSpan, TimeSpan)?) null;

        _alerts.ShowAlert(user, component.CooldownAlert, cooldown: cooldown, autoRemove: false);
    }

    /// <summary>The weapon the defender would hit with now: held, or worn on the hands (claws), parries.</summary>
    private bool TryGetParryWeapon(EntityUid defender, out Entity<ParryComponent> parryWeapon)
    {
        parryWeapon = default;
        if (!HasComp<HandsComponent>(defender) ||
            !_melee.TryGetWeapon(defender, out var weapon, out _) ||
            weapon == defender ||
            !TryComp<ParryComponent>(weapon, out var parry) ||
            parry.RequiresActiveToggle && !_itemToggle.IsActivated(weapon))
        {
            return false;
        }

        parryWeapon = (weapon, parry);
        return true;
    }

    /// <summary>A parried <see cref="ParryStaggerComponent"/> weapon is thrown off its stroke for a moment.</summary>
    private void StaggerAttacker(EntityUid weapon)
    {
        if (!TryComp<ParryStaggerComponent>(weapon, out var stagger) || stagger.Stagger <= TimeSpan.Zero ||
            !TryComp<MeleeWeaponComponent>(weapon, out var melee))
        {
            return;
        }

        var until = _timing.CurTime + stagger.Stagger;
        if (melee.NextAttack >= until)
            return;

        melee.NextAttack = until;
        Dirty(weapon, melee);
    }

    private void KnockBackAttacker(EntityUid attacker, EntityUid defender, ParryComponent component)
    {
        var direction = _transform.GetWorldPosition(attacker) - _transform.GetWorldPosition(defender);
        if (direction == Vector2.Zero)
            return;

        _throwing.TryThrow(
            attacker,
            direction.Normalized() * component.KnockbackDistance,
            component.KnockbackSpeed,
            defender,
            compensateFriction: false,
            recoil: false,
            playSound: false,
            doSpin: false);
    }

    private void SetCooldown(Entity<ParryComponent> weapon, TimeSpan cooldown)
    {
        weapon.Comp.CooldownStart = _timing.CurTime;
        weapon.Comp.NextParry = _timing.CurTime + cooldown;
        Dirty(weapon);
    }
}

[Serializable, NetSerializable]
public sealed partial class ParryPressedEvent(NetEntity weapon) : EntityEventArgs
{
    public NetEntity Weapon = weapon;
}
