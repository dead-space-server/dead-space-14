// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Containers;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using KindId = Content.Shared.DeadSpace.Gizmo.Components.GizmoCaseKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private const string WeaponSlot = "gizmo_weapon";
    private const string SpareSlot = "gizmo_spare";
    private static readonly string[] WeaponSlots = { WeaponSlot, SpareSlot };

    private bool Mounted(Device ent) => ent.Comp.Unlocked &&
        (Kind(ent) is KindId.Gun or KindId.Turret || Has(ent, Role.WeaponMount, out _));

    private bool CanEngage(Device ent, bool affectsPeople = true) =>
        !Restricted(ent, "weapons") && (!affectsPeople || !Restricted(ent, "people")) &&
        ent.Comp.Unlocked && !ent.Comp.Tripped && !ent.Comp.Discharged &&
        (!ent.Comp.Roles.ContainsKey(Role.Safety) || ent.Comp.SafetyReleased && Has(ent, Role.Safety, out _));

    private bool Protected(Device ent, EntityUid target) =>
        (target == ent.Comp.Operator || target == Holder(ent)) && Has(ent, Role.Iff, out _);

    private EntityUid? Attached(EntityUid uid, string slot) =>
        _container.TryGetContainer(uid, slot, out var bin) && bin.ContainedEntities.Count != 0
            ? bin.ContainedEntities[0] : null;

    private bool MountItem(Entity<GizmoCaseComponent> ent, ref InteractUsingEvent args)
    {
        if (ent.Comp.Locked || !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return false;
        Device device = (ent, runtime);
        if (!Mounted(device))
            return false;

        var slot = WeaponSlot;
        if (!HasComp<GunComponent>(args.Used))
        {
            if (!Has(device, Role.Ammo, out _) || Attached(ent, WeaponSlot) is not { } gun ||
                !_itemSlots.TryGetSlot(gun, SharedGunSystem.MagazineSlot, out var magazine) ||
                !_itemSlots.CanInsert(gun, args.Used, null, magazine, true))
                return false;
            slot = SpareSlot;
        }
        if (Attached(ent, slot) != null || !_container.Insert(args.Used, _container.EnsureContainer<ContainerSlot>(ent, slot)))
            return false;
        if (slot == WeaponSlot && Has(device, Role.Ammo, out _) &&
            TryComp<ChamberMagazineAmmoProviderComponent>(args.Used, out var chamber))
            _gun.SetBoltClosed(args.Used, chamber, true);
        args.Handled = true;
        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(args.User):user} mounted {ToPrettyString(args.Used):item} on {ToPrettyString(ent):gizmo}");
        return true;
    }

    private void AddWeaponVerbs(Entity<GizmoCaseComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (ent.Comp.Locked)
            return;
        var user = args.User;
        foreach (var slot in WeaponSlots)
        {
            if (Attached(ent, slot) is not { } item)
                continue;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-cargo-remove", ("item", item)),
                Act = () =>
                {
                    if (!ent.Comp.Locked && Attached(ent, slot) == item && _container.TryGetContainer(ent, slot, out var bin)
                        && _container.Remove(item, bin))
                        _hands.TryPickupAnyHand(user, item);
                },
            });
        }
    }

    private V CombatRead(Device ent, Role role, string field)
    {
        if (!ent.Comp.Unlocked)
            return V.Zero;
        var gun = Attached(ent, WeaponSlot);
        switch (role)
        {
            case Role.WeaponMount:
                if (field == "name")
                    return new V(gun is { } item ? Name(item) : "");
                return Flag(gun != null);
            case Role.Trigger:
                return Flag(CanEngage(ent) && gun is { } weapon && _gun.GetAmmoCount(weapon) > 0 &&
                    ent.Comp.Cooldowns.GetValueOrDefault("fire") <= _timing.CurTime);
            case Role.Ammo:
                return field == "spare" ? Flag(Attached(ent, SpareSlot) != null) :
                    new V(gun is { } loaded ? _gun.GetAmmoCount(loaded) : 0);
            case Role.Servo:
                return new V(Directions[Comp<GizmoCaseComponent>(ent).Facing]);
            case Role.Iff:
                return Flag(ResolveTarget(ent, ScanRange) is { } target && Protected(ent, target));
            case Role.Safety:
                return Flag(CanEngage(ent));
            case Role.FanCharge:
                return Flag(ent.Comp.FanArmed);
            default:
                return V.Zero;
        }
    }

    private void CombatOutput(Device ent, Role role, V value)
    {
        if (!ent.Comp.Unlocked)
            return;
        switch (role)
        {
            case Role.Safety:
                ent.Comp.SafetyReleased = value.Truthy && value.Text != "safe";
                if (!ent.Comp.SafetyReleased)
                    ent.Comp.Armed = ent.Comp.FanArmed = false;
                break;
            case Role.Trigger when value.Truthy:
                Fire(ent);
                break;
            case Role.Ammo when value.Truthy:
                Reload(ent);
                break;
            case Role.Servo:
                var index = Array.IndexOf(Directions, value.ToString());
                if (index < 0 && value.AsNumber() is >= 0 and <= 3)
                    index = (int) value.AsNumber();
                if (index < 0 || !Ready(ent, "servo", 0.3f))
                    return;
                var body = Comp<GizmoCaseComponent>(ent);
                body.Facing = index;
                Dirty(ent.Owner, body);
                break;
            case Role.FanCharge:
                if (!value.Truthy || value.Text == "disarm")
                    ent.Comp.FanArmed = false;
                else if (CanEngage(ent) && value.Text == "arm")
                    ent.Comp.FanArmed = true;
                else if (CanEngage(ent) && ent.Comp.FanArmed && value.Text == "trigger")
                    DischargeFan(ent);
                break;
        }
    }

    private void Reload(Device ent)
    {
        if (Attached(ent, WeaponSlot) is not { } gun || Attached(ent, SpareSlot) is not { } spare ||
            !_itemSlots.TryGetSlot(gun, SharedGunSystem.MagazineSlot, out var slot) ||
            !_itemSlots.CanInsert(gun, spare, null, slot, true) || !Ready(ent, "reload", 1.5f))
            return;
        EntityUid? previous = null;
        if (_itemSlots.GetItemOrNull(gun, SharedGunSystem.MagazineSlot) != null &&
            !_itemSlots.TryEject(gun, slot, null, out previous))
            return;
        if (!_itemSlots.TryInsert(gun, slot, spare, null))
        {
            if (previous != null)
                _itemSlots.TryInsert(gun, slot, previous.Value, null);
            return;
        }
        if (previous != null)
            _container.Insert(previous.Value, _container.EnsureContainer<ContainerSlot>(ent, SpareSlot));
        if (TryComp<ChamberMagazineAmmoProviderComponent>(gun, out var chamber))
            _gun.SetBoltClosed(gun, chamber, true);
        ent.Comp.Cooldowns["fire"] = ent.Comp.Cooldowns["reload"];
        var impact = EnsureComp<GizmoAlertComponent>(ent.Comp.Board)
            .Impact(GizmoAlert.Reload, ent.Comp.Operator, gun.ToString(), _timing.CurTime);
        _adminLog.Add(LogType.Action, impact, $"Gizmo {ToPrettyString(ent):gizmo} reloaded {ToPrettyString(gun):gun} (operator {ToPrettyString(ent.Comp.Operator):user})");
    }

    private bool InSector(Device ent, EntityUid target)
    {
        var offset = Offsets[Comp<GizmoCaseComponent>(ent).Facing];
        var forward = Transform(ent).GridUid is { } grid ? _transform.GetWorldRotation(grid).RotateVec(offset) : offset;
        var delta = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(ent);
        return Vector2.Dot(forward, delta) >= delta.Length() * 0.7071f;
    }

    private void Fire(Device ent)
    {
        if (!CanEngage(ent) || !Mounted(ent) || Kind(ent) != KindId.Gun && !Has(ent, Role.Trigger, out _) ||
            Attached(ent, WeaponSlot) is not { } gun || !TryComp<GunComponent>(gun, out var weapon) ||
            _container.IsEntityInContainer(ent.Owner) && Holder(ent) == null || !Ready(ent, "fire", 1.5f))
            return;
        var target = ResolveTarget(ent, ScanRange);
        if (ent.Comp.Target != null && target == null || target is { } mob && (mob == Holder(ent) || Protected(ent, mob) ||
            !_examine.InRangeUnOccluded(ent, mob, ScanRange) ||
            (Kind(ent) == KindId.Turret || Has(ent, Role.Servo, out _)) && !InSector(ent, mob)))
            return;
        if (_gun.AttemptShoot(Holder(ent) ?? ent.Owner, (gun, weapon),
                target is { } victim ? Transform(victim).Coordinates : Facing(ent), target))
            LogHarm(ent, $"fired {ToPrettyString(gun)}");
    }

    private void DischargeFan(Device ent)
    {
        if (_container.IsEntityInContainer(ent.Owner))
            return;
        ent.Comp.FanArmed = false;
        ent.Comp.Discharged = true;
        LogHarm(ent, "directional charge");
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, 4f))
        {
            if (mob.Owner == ent.Owner || Protected(ent, mob) || !InSector(ent, mob) ||
                !_examine.InRangeUnOccluded(ent, mob.Owner, 4f))
                continue;
            _damage.TryChangeDamage(mob.Owner, new DamageSpecifier(_proto.Index(Blunt), 35), origin: ent);
        }
        _audio.PlayPvs(Comp<GizmoCaseComponent>(ent).ShortSound, ent);
        QueueDel(ent);
    }
}
