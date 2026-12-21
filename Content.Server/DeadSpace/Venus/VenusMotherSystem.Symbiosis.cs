// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Server.DeadSpace.Venus;

public sealed partial class VenusMotherSystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    private void InitializeGifts()
    {
        SubscribeLocalEvent<VenusServantComponent, VenusInstantEvent>(OnServantAction);
        SubscribeLocalEvent<VenusServantComponent, AttackedEvent>(OnSpines);
        SubscribeLocalEvent<VenusServantComponent, DamageModifyEvent>(OnBark);
        SubscribeLocalEvent<VenusServantComponent, RefreshMovementSpeedModifiersEvent>(OnSlow);
        SubscribeLocalEvent<VenusServantComponent, ComponentShutdown>(OnFreed);
        SubscribeLocalEvent<VenusCaptiveComponent, VenusInstantEvent>(OnKnock);
    }

    private void OnKnock(Entity<VenusCaptiveComponent> ent, ref VenusInstantEvent args)
    {
        var host = Transform(ent).ParentUid;
        if (args.Handled || args.Performer != ent.Owner || args.Skill != VenusSkill.Knock ||
            !_mobs.IsAlive(ent) || CompOrNull<VenusLifeComponent>(host)?.Captive != ent.Owner)
            return;

        _popup.PopupEntity(Loc.GetString("venus-knocking"), host);
        ShowChoice(ent, "venus-knocked");
        args.Handled = true;
    }

    private void OnFreed(Entity<VenusServantComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;
        ClearButton(ent, ent.Comp);
        if (ent.Comp.Gift == VenusGift.Bark)
        {
            ent.Comp.Gift = null;
            _movement.RefreshMovementSpeedModifiers(ent);
        }
    }

    private void ClearButton(EntityUid body, VenusServantComponent link)
    {
        if (link.Action is { } action && !TerminatingOrDeleted(action))
            _actions.RemoveAction(body, action);
        link.Action = null;
        link.Pending = null;
    }

    private void OnSlow(Entity<VenusServantComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Gift == VenusGift.Bark)
            args.ModifySpeed(0.85f, 0.85f);
    }

    private void OnSpines(Entity<VenusServantComponent> ent, ref AttackedEvent args)
    {
        if (ent.Comp.Gift == VenusGift.Spines && _mobs.IsAlive(ent))
            Thorns(ent, args.User, ref ent.Comp.NextSpines);
    }

    private void OnBark(Entity<VenusServantComponent> ent, ref DamageModifyEvent args)
    {
        if (ent.Comp.Gift != VenusGift.Bark)
            return;
        foreach (var type in new[] { "Blunt", "Slash", "Piercing" })
        {
            if (args.Damage.DamageDict.TryGetValue(type, out var value) && value > 0)
                args.Damage.DamageDict[type] = value * 0.75f;
        }
    }

    private bool Offer(Entity<VenusMotherComponent> ent, EntityUid target)
    {
        if (!TryComp<VenusServantComponent>(target, out var link) || link.Mother != ent.Owner ||
            link.Gift != null || link.Pending != null && link.Until > _time.CurTime)
            return false;
        ClearButton(target, link);
        link.Action = AddButton(target, VenusSkill.Accept);
        if (link.Action == null)
            return false;
        link.Pending = ent.Comp.Gift;
        link.Until = _time.CurTime + TimeSpan.FromSeconds(30);
        var hint = Loc.GetString($"venus-gift-{link.Pending}");
        _antag.SendBriefing(target, Loc.GetString("venus-proposal", ("gift", hint)), Color.FromHex("#B7E989"), null);
        return true;
    }

    private void ApplyGift(EntityUid body, VenusServantComponent link, VenusGift gift)
    {
        ClearButton(body, link);
        link.Gift = gift;
        if (gift == VenusGift.Bark)
            _movement.RefreshMovementSpeedModifiers(body);
        if (gift == VenusGift.Dust)
            link.Action = AddButton(body, VenusSkill.Burst);
        if (gift == VenusGift.Water)
            link.Action = AddButton(body, VenusSkill.Share);
        ShowChoice(body, $"venus-gift-{gift}");
    }

    private void OnServantAction(Entity<VenusServantComponent> ent, ref VenusInstantEvent args)
    {
        var link = ent.Comp;
        if (args.Handled || args.Performer != ent.Owner || !_mobs.IsAlive(ent) ||
            !TryComp<VenusMotherComponent>(link.Mother, out var plant) ||
            !TryComp<VenusAllegianceComponent>(link.Mind, out var loyalty) || _mobs.IsDead(link.Mother))
            return;

        switch (args.Skill)
        {
            case VenusSkill.Accept when link.Pending is { } gift && link.Until > _time.CurTime && link.Gift == null:
                loyalty.Gift = gift;
                loyalty.Reservoir = gift == VenusGift.Water ? 60 : 0;
                ApplyGift(ent, link, gift);
                break;
            case VenusSkill.Share when link.Gift == VenusGift.Water:
                if (!_reach.InRangeUnobstructed(ent.Owner, link.Mother, 1.65f))
                    return;
                var amount = Math.Min(20, Math.Min(loyalty.Reservoir, 100 - plant.Water));
                if (amount <= 0)
                    return;
                loyalty.Reservoir -= amount;
                plant.Water += amount;
                Dirty(link.Mother, plant);
                _popup.PopupEntity(Loc.GetString("venus-reserve", ("left", loyalty.Reservoir)), ent.Owner, ent.Owner);
                break;
            case VenusSkill.Burst when link.Gift == VenusGift.Dust:
                var range = VenusMotherComponent.Radius(args.Skill);
                SpawnAtPosition("VenusPollen", Transform(ent).Coordinates);
                foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, range))
                {
                    if (!_shared.Suitable(link.Mother, mob.Owner, VenusSkill.Pollen) ||
                        !_reach.InRangeUnobstructed(ent.Owner, mob.Owner, range))
                        continue;
                    SpawnAtPosition("VenusPollen", Transform(mob).Coordinates);
                    _stun.TryUpdateParalyzeDuration(mob.Owner, TimeSpan.FromSeconds(1.5), drop: false);
                }
                break;
            default:
                return;
        }
        args.Handled = true;
    }
}
