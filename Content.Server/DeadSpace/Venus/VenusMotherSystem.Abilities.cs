// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Botany.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Mobs.Components;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Venus;

[RegisterComponent]
public sealed partial class VenusFruitComponent : Component;

[RegisterComponent]
public sealed partial class VenusTrapComponent : Component
{
    public EntityUid Source;
    public TimeSpan Armed;
    public TimeSpan End;
}

public sealed partial class VenusMotherSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrowingSystem _throw = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    private bool Water(Entity<VenusMotherComponent> ent, EntityUid item)
    {
        if (ent.Comp.Water >= 100 || !_solutions.TryGetDrainableSolution(item, out var id, out var mixture))
            return false;
        var amount = Math.Min(100 - ent.Comp.Water, Math.Min(20, (int) mixture.GetTotalPrototypeQuantity("Water").Float()));
        if (amount <= 0 || _solutions.RemoveReagent(id.Value, "Water", amount) != amount)
            return false;
        ent.Comp.Water += amount;
        Dirty(ent);
        return true;
    }

    private bool SipNearby(Entity<VenusMotherComponent> ent, int amount)
    {
        if (ent.Comp.Water >= 100)
            return false;
        foreach (var bed in _lookup.GetEntitiesInRange<PlantTrayComponent>(Transform(ent).Coordinates, 1.65f))
        {
            if (bed.Comp.WaterLevel < 1 || !_reach.InRangeUnobstructed(ent.Owner, bed.Owner, 1.65f))
                continue;
            var count = Math.Min(100 - ent.Comp.Water, Math.Min((int) bed.Comp.WaterLevel, amount));
            _trays.AdjustWater(bed.Owner, -count);
            ent.Comp.Water += count;
            Dirty(ent);
            return true;
        }

        return false;
    }

    private void Hit(EntityUid owner, EntityUid target, string kind, int amount)
    {
        if (owner != target && TryComp<VenusLifeComponent>(owner, out var life) && life.SummerEnd > _time.CurTime)
            amount = amount * 3 / 2;
        var damage = new DamageSpecifier();
        damage.DamageDict.Add(kind, amount);
        _damage.TryChangeDamage(target, damage, origin: owner);
    }

    private void OnDamage(Entity<VenusMotherComponent> ent, ref DamageModifyEvent args)
    {
        var life = Comp<VenusLifeComponent>(ent);
        if (args.Damage.GetTotal() <= 0)
            return;
        RevealPot(ent, life);
        if (ent.Comp.Blooming)
            InterruptBloom(ent, life);
        if (life.WinterEnd > _time.CurTime)
            args.Damage *= 0.25f;
        else if (life.ClosedUntil > _time.CurTime)
            args.Damage *= 0.3f;
        else if (ent.Comp.Braced && ent.Comp.Root == 1)
            args.Damage *= 0.65f;
        else if (life.Inherited(20))
            args.Damage *= 0.9f;
    }

    private void RevealPot(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (!ent.Comp.Potted)
            return;
        ent.Comp.Potted = false;
        RemComp<Content.Shared.Item.MultiHandedItemComponent>(ent.Owner);
        if (TryComp<Content.Shared.Item.ItemComponent>(ent.Owner, out var item))
            _potItems.SetSize(ent.Owner, "Small", item);
        if (life.OriginalName != null)
            _potMeta.SetEntityName(ent.Owner, life.OriginalName, raiseEvents: false);
        if (life.OriginalDescription != null)
            _potMeta.SetEntityDescription(ent.Owner, life.OriginalDescription);
        _appearance.SetData(ent.Owner, VenusVisual.Stage, ent.Comp.Stage);
        Dirty(ent);
    }

    private bool CanAct(Entity<VenusMotherComponent> ent, EntityUid actor, VenusSkill skill,
        out VenusLifeComponent life)
    {
        life = Comp<VenusLifeComponent>(ent);
        if (ent.Owner != actor || !life.Awakened || !life.Actions.ContainsKey(skill) || life.Dead || !_mobs.IsAlive(ent) ||
            _containers.IsEntityOrParentInContainer(ent.Owner) || life.ClosedUntil > _time.CurTime ||
            ent.Comp.Blooming && skill != VenusSkill.Season || life.WinterEnd > _time.CurTime ||
            ent.Comp.Stage < 3 && !ent.Comp.Planted && skill != VenusSkill.Disguise)
            return false;

        if (ent.Comp.Water >= VenusMotherComponent.Cost(skill))
            return true;
        _popup.PopupEntity(Loc.GetString("venus-thirst"), ent.Owner, ent.Owner);
        return false;
    }

    private void Pay(Entity<VenusMotherComponent> ent, VenusSkill skill)
    {
        ent.Comp.Water -= VenusMotherComponent.Cost(skill);
        Dirty(ent);
    }

    private void OnInstant(Entity<VenusMotherComponent> ent, ref VenusInstantEvent args)
    {
        if (args.Handled || !CanAct(ent, args.Performer, args.Skill, out var life))
            return;

        var m = ent.Comp;
        switch (args.Skill)
        {
            case VenusSkill.Disguise:
                if (m.Stage != 2 || m.Full)
                    return;
                if (m.Potted)
                {
                    RevealPot(ent, life);
                    break;
                }
                if (m.Planted)
                    Detach(ent, life);
                var item = EnsureComp<Content.Shared.Item.ItemComponent>(ent.Owner);
                var pot = _potPrototypes.Index(SharedVenusSystem.Flower);
                EnsureComp<Content.Shared.Item.MultiHandedItemComponent>(ent.Owner);
                _potItems.SetSize(ent.Owner, "Huge", item);
                life.OriginalName = Name(ent.Owner);
                life.OriginalDescription = Description(ent.Owner);
                _potMeta.SetEntityName(ent.Owner, pot.Name, raiseEvents: false);
                _potMeta.SetEntityDescription(ent.Owner, pot.Description);
                _appearance.SetData(ent.Owner, VenusVisual.Stage, 4);
                m.Potted = true;
                break;
            case VenusSkill.Gift:
                m.Gift = (VenusGift) (((int) m.Gift + 1) % Enum.GetValues<VenusGift>().Length);
                ShowChoice(ent, $"venus-gift-{m.Gift}");
                break;
            case VenusSkill.Flavour:
                m.Taste = (VenusTaste) (((int) m.Taste + 1) % Enum.GetValues<VenusTaste>().Length);
                ShowChoice(ent, $"venus-taste-{m.Taste}");
                break;
            case VenusSkill.Season:
                m.Season = (VenusSeason) (((int) m.Season + 1) % Enum.GetValues<VenusSeason>().Length);
                ShowChoice(ent, $"venus-season-{m.Season}");
                break;
            case VenusSkill.Bloom:
                if (!StartBloom(ent, life))
                    return;
                break;
            case VenusSkill.Evolve:
                if (m.Stage == 3)
                {
                    _popup.PopupEntity(m.Status(), ent.Owner, ent.Owner);
                    return;
                }
                args.Handled = Grow(ent, life);
                return;
            case VenusSkill.Root:
            case VenusSkill.Crown:
            case VenusSkill.Maw:
            case VenusSkill.Vine:
                if (m.Stage != 2)
                    return;
                var index = args.Skill switch
                {
                    VenusSkill.Root => m.Root = (m.Root + 1) % 4,
                    VenusSkill.Crown => m.Crown = (m.Crown + 1) % 4,
                    VenusSkill.Maw => m.Maw = (m.Maw + 1) % 3,
                    _ => m.Vine = (m.Vine + 1) % 4,
                };
                _popup.PopupEntity(Loc.GetString($"venus-{args.Skill.ToString().ToLowerInvariant()}-{index}"),
                    ent.Owner, ent.Owner);
                break;
            case VenusSkill.Drink:
                if (!SipNearby(ent, 18))
                {
                    _popup.PopupEntity(Loc.GetString("venus-dry"), ent.Owner, ent.Owner);
                    return;
                }
                break;
            case VenusSkill.Nectar:
            case VenusSkill.Fruit:
            case VenusSkill.Seed:
                var cost = args.Skill == VenusSkill.Seed ? 45 : args.Skill == VenusSkill.Fruit ? 16 : 8;
                if (m.Crown == 3)
                    cost = cost * 3 / 4;
                if (m.Food < cost)
                {
                    _popup.PopupEntity(Loc.GetString("venus-feed", ("cost", cost)), ent.Owner, ent.Owner);
                    return;
                }
                m.Food -= cost;
                if (args.Skill == VenusSkill.Seed)
                    Sow(ent);
                else if (args.Skill == VenusSkill.Fruit)
                    BearFruit(ent);
                else
                    SpawnAtPosition("VenusNectar", Transform(ent).Coordinates);
                break;
            case VenusSkill.Fold:
                life.ClosedUntil = _time.CurTime + TimeSpan.FromSeconds(5);
                _appearance.SetData(ent.Owner, VenusVisual.Closed, true);
                break;
            case VenusSkill.Anchor:
                m.Braced = !m.Braced;
                if (m.Braced)
                {
                    EnsureComp<VenusRootedComponent>(ent);
                    _transform.AnchorEntity(ent.Owner);
                }
                else
                {
                    RemComp<VenusRootedComponent>(ent);
                    _transform.Unanchor(ent.Owner);
                }
                _popup.PopupEntity(Loc.GetString(m.Braced ? "venus-brace" : "venus-unbrace"), ent.Owner, ent.Owner);
                break;
            case VenusSkill.Spray:
            case VenusSkill.Lash:
                var range = VenusMotherComponent.Radius(args.Skill);
                var spray = args.Skill == VenusSkill.Spray;
                foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, range))
                {
                    if (!_shared.Suitable(ent, target.Owner, args.Skill) ||
                        !_reach.InRangeUnobstructed(ent.Owner, target.Owner, range))
                        continue;
                    if (spray)
                    {
                        if (!_shared.Suitable(ent, target.Owner, VenusSkill.Pollen) ||
                            !HasComp<Content.Server.Body.Components.RespiratorComponent>(target.Owner))
                            continue;
                        SpawnAtPosition("VenusPollen", Transform(target).Coordinates);
                        _stun.TryUpdateParalyzeDuration(target.Owner, TimeSpan.FromSeconds(life.Grafts.Contains(VenusGraft.Poppy) ? 4 : 2.5), drop: false);
                    }
                    else
                    {
                        Hit(ent, target.Owner, "Blunt", m.Vine == 1 ? 24 : 14);
                        _throw.PushFrom(ent.Owner, target.Owner, 3f);
                    }
                }
                break;
            default:
                return;
        }

        Pay(ent, args.Skill);
        args.Handled = true;
    }

    private void OnTarget(Entity<VenusMotherComponent> ent, ref VenusTargetEvent args)
    {
        if (args.Handled || !CanAct(ent, args.Performer, args.Skill, out var life))
            return;
        var target = args.Target;
        if (!_shared.Suitable(ent, target, args.Skill) || _containers.IsEntityOrParentInContainer(target) ||
            !_reach.InRangeUnobstructed(ent.Owner, target, VenusMotherComponent.Range(args.Skill)))
        {
            _popup.PopupEntity(Loc.GetString("venus-invalid"), ent.Owner, ent.Owner);
            return;
        }
        var m = ent.Comp;
        switch (args.Skill)
        {
            case VenusSkill.Offer:
                if (!Offer(ent, target))
                    return;
                break;
            case VenusSkill.Pollen:
                SpawnAtPosition("VenusPollen", Transform(target).Coordinates);
                if (!Recruit(ent, life, target))
                {
                    _popup.PopupEntity(Loc.GetString("venus-resistant"), ent.Owner, ent.Owner);
                    return;
                }
                break;
            case VenusSkill.Thorn:
                if (life.Grafts.Contains(VenusGraft.Tomato))
                {
                    SpawnAtPosition("VenusSplash", Transform(target).Coordinates);
                    Blind(target, TimeSpan.FromSeconds(2));
                }
                else
                    SpawnAtPosition("VenusBriar", Transform(target).Coordinates);
                Hit(ent, target, "Piercing", (m.Crown == 2 ? 19 : 10) + (life.Inherited(20) ? 3 : 0) + (life.Grafts.Contains(VenusGraft.Ash) ? 6 : 0));
                break;
            case VenusSkill.Grasp:
                _throw.PushFrom(ent.Owner, target, m.Vine == 0 ? -6 : -4);
                _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(m.Maw == 2 ? 2.6 : 1.4), drop: false);
                Entangle(ent, life, target);
                if (m.Vine == 3 && _hands.TryGetActiveItem(target, out var thing))
                    _hands.TryDrop(target, thing.Value, checkActionBlocker: false);
                break;
            case VenusSkill.Swallow:
                if (!Swallow(ent, life, target))
                    return;
                if (m.Maw == 0)
                    Hit(ent, target, "Piercing", 8);
                break;
            default:
                return;
        }
        Pay(ent, args.Skill);
        args.Handled = true;
    }

    private void OnGround(Entity<VenusMotherComponent> ent, ref VenusGroundEvent args)
    {
        if (args.Handled || !CanAct(ent, args.Performer, args.Skill, out var life) ||
            !_reach.InRangeUnobstructed(ent.Owner, args.Target, VenusMotherComponent.Range(args.Skill)))
            return;

        if (args.Skill == VenusSkill.Snare)
        {
            var trap = SpawnAtPosition("VenusSnare", args.Target);
            var armed = _time.CurTime + TimeSpan.FromSeconds(1);
            AddComp(trap, new VenusTrapComponent
            {
                Source = ent,
                Armed = armed,
                End = armed + TimeSpan.FromSeconds(ent.Comp.Vine == 2 ? 70 : 35),
            });
        }
        else if (args.Skill == VenusSkill.Leap && !ent.Comp.Braced)
        {
            var offset = _transform.ToMapCoordinates(args.Target).Position - _transform.GetWorldPosition(ent);
            if (offset.LengthSquared() < 0.2f)
                return;
            _throw.TryThrow(ent.Owner, offset, ent.Comp.Root == 0 ? 9f : 6f, recoil: false, doSpin: false);
        }
        else
            return;

        Pay(ent, args.Skill);
        args.Handled = true;
    }

    private void CheckTraps()
    {
        var traps = EntityQueryEnumerator<VenusTrapComponent>();
        while (traps.MoveNext(out var id, out var trap))
        {
            if (trap.End <= _time.CurTime || TerminatingOrDeleted(trap.Source) || _mobs.IsDead(trap.Source))
            {
                QueueDel(id);
                continue;
            }
            if (trap.Armed > _time.CurTime)
                continue;
            var range = VenusMotherComponent.Radius(VenusSkill.Snare);
            foreach (var hit in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(id).Coordinates, range))
            {
                if (!_shared.Suitable(trap.Source, hit.Owner, VenusSkill.Snare) ||
                    !_reach.InRangeUnobstructed(id, hit.Owner, range))
                    continue;

                _stun.TryUpdateParalyzeDuration(hit.Owner, TimeSpan.FromSeconds(3), drop: false);
                _popup.PopupEntity(Loc.GetString("venus-snared"), hit.Owner);
                _popup.PopupEntity(Loc.GetString("venus-tripwire", ("name", Name(hit.Owner))), trap.Source, trap.Source);
                QueueDel(id);
                break;
            }
        }
    }

    private void Blind(EntityUid target, TimeSpan duration)
    {
        if (HasComp<TemporaryBlindnessComponent>(target))
            return;

        EnsureComp<TemporaryBlindnessComponent>(target);
        Timer.Spawn(duration, () =>
        {
            if (!TerminatingOrDeleted(target))
                RemComp<TemporaryBlindnessComponent>(target);
        });
    }
}
