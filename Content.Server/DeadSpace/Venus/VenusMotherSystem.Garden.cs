// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.GameObjects;

namespace Content.Server.DeadSpace.Venus;

public enum VenusGraft : byte { Nettle, Poppy, Tomato, Sunflower, Grape, Potato, Ash }

public sealed partial class VenusMotherSystem
{
    [Dependency] private AtmosphereSystem _air = default!;
    [Dependency] private SharedChangelingShadowSystem _lighting = default!;

    private void InitializeGarden()
    {
        SubscribeLocalEvent<VenusMotherComponent, AttackAttemptEvent>(OnAttack);
        SubscribeLocalEvent<VenusMotherComponent, AttackedEvent>(OnHit);
        SubscribeLocalEvent<VenusMotherComponent, DamageChangedEvent>(ShedPetal);
    }

    private void OnAttack(Entity<VenusMotherComponent> ent, ref AttackAttemptEvent args)
    {
        var life = Comp<VenusLifeComponent>(ent);
        if (ent.Comp.Potted || ent.Comp.Blooming || life.WinterEnd > _time.CurTime || life.ClosedUntil > _time.CurTime)
            args.Cancel();
    }

    private void ShedPetal(Entity<VenusMotherComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || !TryComp<VenusLifeComponent>(ent, out var life) ||
            life.NextSample > _time.CurTime || TerminatingOrDeleted(ent.Owner))
            return;
        life.NextSample = _time.CurTime + TimeSpan.FromSeconds(45);
        SpawnAtPosition("VenusPetal", Transform(ent).Coordinates);
    }

    private void OnHit(Entity<VenusMotherComponent> ent, ref AttackedEvent args)
    {
        var life = Comp<VenusLifeComponent>(ent);
        if (!life.Dead && life.Grafts.Contains(VenusGraft.Nettle))
            Thorns(ent, args.User, ref life.NextSpines);
    }

    private void Thorns(EntityUid host, EntityUid attacker, ref TimeSpan next)
    {
        if (next > _time.CurTime || attacker == host || !Exists(attacker) ||
            !_transform.InRange(attacker, host, 1.8f))
            return;
        next = _time.CurTime + TimeSpan.FromSeconds(1);
        Hit(host, attacker, "Piercing", 7);
        SpawnAtPosition("VenusBriar", Transform(attacker).Coordinates);
    }

    private static VenusGraft? Cutting(string? id) => id switch
    {
        "Nettle" or "DeathNettle" => VenusGraft.Nettle,
        "FoodPoppy" => VenusGraft.Poppy,
        "FoodTomato" => VenusGraft.Tomato,
        "FoodVenusSunflower" => VenusGraft.Sunflower,
        "FoodGrape" => VenusGraft.Grape,
        "FoodPotato" => VenusGraft.Potato,
        "FoodLavalandPolypore" or "FoodLavalandPorcini" or "FoodLavalandInocybe" or
            "FoodLavalandEmber" or "FoodLavalandCactus" => VenusGraft.Ash,
        _ => null,
    };

    private bool Clippers(EntityUid item) => MetaData(item).EntityPrototype?.ID == "HydroponicsToolClippers";

    private bool Tend(Entity<VenusMotherComponent> ent, EntityUid user, EntityUid item)
    {
        if (_solutions.TryGetDrainableSolution(item, out var solution, out var contents))
        {
            var (poison, amount) = Weakness switch
            {
                VenusWeakness.Salt => ("Saline", 5),
                VenusWeakness.Herbicide => ("PlantBGone", 2),
                _ => ("", 0),
            };
            if (amount > 0 && contents.GetTotalPrototypeQuantity(poison) >= amount &&
                _solutions.RemoveReagent(solution.Value, poison, amount) == amount)
            {
                Hit(user, ent, "Caustic", 35);
                _popup.PopupEntity(Loc.GetString("venus-burn"), ent.Owner);
                return true;
            }
        }

        if (Cutting(MetaData(item).EntityPrototype?.ID) is not { } cutting ||
            !_hands.EnumerateHeld(user).Any(Clippers))
            return false;
        var life = Comp<VenusLifeComponent>(ent);
        if (ent.Comp.Stage < 2 || ent.Comp.Blooming || life.Grafts.Count >= 3 || _rot.IsRotten(item) ||
            !_hands.EnumerateHeld(user).Contains(item) || !life.Grafts.Add(cutting))
        {
            ShowChoice(user, "venus-no-graft");
            return true;
        }

        QueueDel(item);
        _popup.PopupEntity(Loc.GetString($"venus-graft-{cutting}"), ent.Owner);
        return true;
    }

    private void PruneVerbs(Entity<VenusMotherComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Using is not { } tool || !Clippers(tool))
            return;

        var life = Comp<VenusLifeComponent>(ent);
        var user = args.User;
        foreach (var graft in life.Grafts)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("venus-prune", ("name", Loc.GetString($"venus-graft-{graft}"))),
                Act = () =>
                {
                    if (Exists(tool) && _hands.EnumerateHeld(user).Contains(tool) &&
                        _reach.InRangeUnobstructed(user, ent.Owner, 1.6f) && !ent.Comp.Blooming &&
                        life.Grafts.Remove(graft))
                        _popup.PopupEntity(Loc.GetString("venus-pruned"), ent.Owner);
                },
            });
        }
    }

    private void DescribeGarden(Entity<VenusMotherComponent> ent, ref ExaminedEvent args)
    {
        var life = Comp<VenusLifeComponent>(ent);
        if (ent.Comp.Stage >= 2)
            args.PushText(Loc.GetString("venus-slots", ("count", life.Grafts.Count)));
        foreach (var graft in life.Grafts)
            args.PushText(Loc.GetString($"venus-graft-{graft}"));
        if (ent.Comp.Blooming)
            args.PushText(Loc.GetString("venus-buds", ("seconds", Math.Ceiling((life.BloomEnd - _time.CurTime).TotalSeconds))));
        if (life.WinterEnd > _time.CurTime)
            args.PushText(Loc.GetString("venus-season-Winter"));
        if (life.SummerEnd > _time.CurTime)
            args.PushText(Loc.GetString("venus-season-Summer"));
    }

    private void Entangle(Entity<VenusMotherComponent> ent, VenusLifeComponent life, EntityUid primary)
    {
        if (!life.Grafts.Contains(VenusGraft.Grape))
            return;
        var count = 0;
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(primary).Coordinates, 2f))
        {
            if (mob.Owner == primary || !_shared.Suitable(ent, mob.Owner, VenusSkill.Grasp) ||
                !_reach.InRangeUnobstructed(primary, mob.Owner, 2f) || !_reach.InRangeUnobstructed(ent.Owner, mob.Owner, 6f))
                continue;
            SpawnAtPosition("VenusBriar", Transform(mob).Coordinates);
            _stun.TryUpdateParalyzeDuration(mob.Owner, TimeSpan.FromSeconds(1.7), drop: false);
            if (++count == 2)
                break;
        }
    }

    private void FeedGrafts(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        var m = ent.Comp;
        if (life.Grafts.Contains(VenusGraft.Sunflower) && m.Water >= 2 && m.Food < 100 &&
            _lighting.RealmLight<PointLightComponent>(Transform(ent).Coordinates).Intensity > 0.25f)
        {
            m.Food = Math.Min(100, m.Food + 2);
            m.Water--;
        }
        if (life.Grafts.Contains(VenusGraft.Potato))
        {
            if (m.Food > 80 && life.Tubers < 30)
            {
                life.Tubers += 2;
                m.Food -= 2;
            }
            else if (m.Food < 20 && life.Tubers > 0)
            {
                m.Food += 2;
                life.Tubers -= 2;
            }
        }

        if (Weakness == VenusWeakness.Cold && _air.GetContainingMixture(ent.Owner, true, true) is
            { Temperature: < 270f, Pressure: > 5 })
            Hit(ent, ent, "Cold", 10);
        if (Weakness == VenusWeakness.Light)
        {
            foreach (var light in _lighting.Lights<PointLightComponent>(_transform.GetMapCoordinates(ent), 0))
            {
                var color = Comp<PointLightComponent>(light.Uid).Color;
                if (color.B <= color.R * 1.35f || _lighting.RealmLight(Transform(ent).Coordinates, [light]).Intensity < 0.1f)
                    continue;
                Hit(ent, ent, "Heat", 9);
                break;
            }
        }
        if (Weakness == VenusWeakness.Dry && !m.Planted && !m.Braced)
            m.Water = Math.Max(0, m.Water - 2);
        if (life.WinterEnd > _time.CurTime && TryComp<DamageableComponent>(ent, out var health))
        {
            var healing = new DamageSpecifier();
            foreach (var (type, value) in health.Damage.DamageDict)
            {
                if (value > 0)
                    healing.DamageDict[type] = -4;
            }
            if (healing.DamageDict.Count > 0)
                _damage.TryChangeDamage(ent.Owner, healing);
        }
    }

    private bool StartBloom(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (ent.Comp.Full || ent.Comp.Food < 25 || ent.Comp.Stage != 3 ||
            !ent.Comp.Braced && !_transform.AnchorEntity(ent.Owner))
        {
            ShowChoice(ent, "venus-no-bloom");
            return false;
        }
        ent.Comp.Food -= 25;
        ent.Comp.Braced = true;
        ent.Comp.Blooming = true;
        EnsureComp<VenusRootedComponent>(ent);
        life.BloomEnd = _time.CurTime + TimeSpan.FromSeconds(60);
        life.NextScent = _time.CurTime;
        _appearance.SetData(ent.Owner, VenusVisual.Bloom, 1);
        _popup.PopupEntity(Loc.GetString("venus-begin"), ent.Owner);
        return true;
    }

    private void EndBloom(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (!ent.Comp.Blooming)
            return;
        ent.Comp.Blooming = false;
        life.BloomEnd = default;
        if (!TerminatingOrDeleted(ent.Owner))
        {
            _appearance.SetData(ent.Owner, VenusVisual.Bloom, 0);
            Dirty(ent);
        }
    }

    private void InterruptBloom(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        EndBloom(ent, life);
        _popup.PopupEntity(Loc.GetString("venus-interrupted"), ent.Owner);
    }

    private void UpdateGarden(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (life.WinterEnd != default && life.WinterEnd <= _time.CurTime)
        {
            life.WinterEnd = default;
            _appearance.SetData(ent.Owner, VenusVisual.Closed, false);
        }
        Sense(ent, life);
        if (!ent.Comp.Blooming)
            return;
        if (!Transform(ent).Anchored)
        {
            InterruptBloom(ent, life);
            return;
        }

        if (life.BloomEnd > _time.CurTime)
        {
            if (life.NextScent > _time.CurTime)
                return;
            life.NextScent = _time.CurTime + TimeSpan.FromSeconds(15);
            var left = (life.BloomEnd - _time.CurTime).TotalSeconds;
            _appearance.SetData(ent.Owner, VenusVisual.Bloom, left <= 15 ? 3 : left <= 35 ? 2 : 1);
            foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, 9f))
                _popup.PopupEntity(Loc.GetString("venus-scent"), mob.Owner, mob.Owner);
            return;
        }

        EndBloom(ent, life);
        _popup.PopupEntity(Loc.GetString($"venus-season-{ent.Comp.Season}"), ent.Owner);
        switch (ent.Comp.Season)
        {
            case VenusSeason.Spring:
                for (var i = 0; i < 5; i++)
                    BearFruit(ent);
                ent.Comp.Food = ent.Comp.Water = 100;
                break;
            case VenusSeason.Summer:
                life.SummerEnd = _time.CurTime + TimeSpan.FromSeconds(90);
                break;
            case VenusSeason.Autumn:
                for (var i = 0; i < 4; i++)
                    Sow(ent);
                foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, 6f))
                {
                    if (_shared.Suitable(ent, mob.Owner, VenusSkill.Pollen) && _reach.InRangeUnobstructed(ent.Owner, mob.Owner, 6f))
                    {
                        SpawnAtPosition("VenusPollen", Transform(mob).Coordinates);
                        _stun.TryUpdateParalyzeDuration(mob.Owner, TimeSpan.FromSeconds(3), drop: false);
                    }
                }
                break;
            case VenusSeason.Winter:
                life.WinterEnd = _time.CurTime + TimeSpan.FromSeconds(30);
                _appearance.SetData(ent.Owner, VenusVisual.Closed, true);
                break;
        }
        Dirty(ent);
    }
}
