// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Antag;
using Content.Server.NPC;
using Content.Server.NPC.Systems;
using Content.Server.RatKing;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Components;
using Content.Shared.Pointing;
using Content.Shared.Popups;
using Content.Shared.RatKing;
using Content.Shared.Roles;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingBroodComponent : Component
{
    public readonly List<EntityUid> Worms = new();
    public EntityUid? Target;
}

[RegisterComponent]
public sealed partial class ChangelingShadowTrapComponent : Component
{
    public EntityUid OwnerBody;
    public TimeSpan Armed;
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private NPCSystem _broodNpc = default!;
    [Dependency] private RatKingSystem _orders = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private AntagSelectionSystem _antags = default!;

    private TimeSpan _nextTrapCheck;

    private void InitializeFollowers()
    {
        SubscribeLocalEvent<ChangelingEvolutionComponent, ChangelingRecruitDoAfterEvent>(OnRecruited);
        SubscribeLocalEvent<ChangelingBroodComponent, AfterPointedAtEvent>(OnBroodPoint);
    }

    private bool CanRecruit(EntityUid owner, EntityUid target, ChangelingGenomeComponent genome)
        => genome.Thrall == null && !TerminatingOrDeleted(target) && Susceptible(owner, target) &&
           _interaction.InRangeUnobstructed(owner, target, 1.5f) &&
           _mind.TryGetMind(target, out var mind, out _) && !_roles.MindIsExclusiveAntagonist(mind);

    private bool StartRecruitment(EntityUid owner, EntityUid target, ChangelingGenomeComponent genome)
    {
        if (!CanRecruit(owner, target, genome))
            return PowerHint(owner, "changeling-resisted");

        if (!_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, owner, TimeSpan.FromSeconds(5),
            new ChangelingRecruitDoAfterEvent(), owner, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        }))
            return false;

        _popup.PopupEntity(Loc.GetString("changeling-recruit-warning", ("owner", Name(owner))), target, target, PopupType.LargeCaution);
        return true;
    }

    private void OnRecruited(Entity<ChangelingEvolutionComponent> ent, ref ChangelingRecruitDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target ||
            !CanUsePower(ent, args.User, ChangelingPower.Recruit, out var genome) ||
            !CanRecruit(ent, target, genome) || !_mind.TryGetMind(target, out var mind, out var data))
            return;

        args.Handled = true;
        genome.Thrall = mind;
        _roles.MindAddRole(mind, "MindRoleChangelingThrall", data);
        _antags.SendBriefing(target, Loc.GetString("changeling-recruit-brief", ("owner", Name(ent))), Color.Red, null);
        _popup.PopupEntity(Loc.GetString("changeling-recruit-success", ("victim", Name(target))), ent.Owner, ent.Owner);
    }

    private bool CallBrood(EntityUid owner)
    {
        var brood = EnsureComp<ChangelingBroodComponent>(owner);
        brood.Worms.RemoveAll(worm => TerminatingOrDeleted(worm) || _mobs.IsDead(worm));
        if (brood.Worms.Count >= 3)
            return false;

        while (brood.Worms.Count < 3)
        {
            var worm = SpawnAtPosition("MobChangelingFamiliar", Transform(owner).Coordinates);
            brood.Worms.Add(worm);
            _broodNpc.SetBlackboard(worm, NPCBlackboard.FollowTarget, new EntityCoordinates(owner, Vector2.Zero));
        }
        OrderBrood(brood, null);
        _popup.PopupEntity(Loc.GetString("changeling-brood-command"), owner, owner);
        return true;
    }

    private void OnBroodPoint(Entity<ChangelingBroodComponent> ent, ref AfterPointedAtEvent args)
    {
        if (!_mobs.IsAlive(ent) || !_interaction.InRangeUnobstructed(ent.Owner, args.Pointed, 10f))
            return;

        var attack = args.Pointed != ent.Owner && !ent.Comp.Worms.Contains(args.Pointed) &&
                     HasComp<MobStateComponent>(args.Pointed) && !_mobs.IsDead(args.Pointed);
        OrderBrood(ent.Comp, attack ? args.Pointed : null);
    }

    private void OrderBrood(ChangelingBroodComponent brood, EntityUid? target)
    {
        brood.Target = target;
        foreach (var worm in brood.Worms)
        {
            if (TerminatingOrDeleted(worm) || !_mobs.IsAlive(worm))
                continue;
            if (target is { } victim)
                _broodNpc.SetBlackboard(worm, NPCBlackboard.CurrentOrderedTarget, victim);
            _orders.UpdateServantNpc(worm, target == null ? RatKingOrderType.Follow : RatKingOrderType.CheeseEm);
        }
    }

    private bool SetShadowTrap(EntityUid owner, EntityCoordinates point)
    {
        if (!GetClearTile(point, out _) || !ShadowRoute(owner, point, 5))
            return PowerHint(owner, "changeling-need-shadow");

        var traps = EntityQueryEnumerator<ChangelingShadowTrapComponent>();
        var count = 0;
        while (traps.MoveNext(out var uid, out var trap))
        {
            if (trap.OwnerBody != owner)
                continue;
            if (++count >= 3 || _transform.InRange(Transform(uid).Coordinates, point, 0.6f))
                return PowerHint(owner, "changeling-trap-limit");
        }

        var marker = SpawnAtPosition("ChangelingShadowTrap", point);
        var placed = Comp<ChangelingShadowTrapComponent>(marker);
        placed.OwnerBody = owner;
        placed.Armed = _timing.CurTime + TimeSpan.FromSeconds(1);
        return true;
    }

    private void ClearFollowers(EntityUid owner)
    {
        if (TryComp<ChangelingBroodComponent>(owner, out var brood))
        {
            foreach (var worm in brood.Worms)
                QueueDel(worm);
            RemComp<ChangelingBroodComponent>(owner);
        }
        var traps = EntityQueryEnumerator<ChangelingShadowTrapComponent>();
        while (traps.MoveNext(out var uid, out var trap))
            if (trap.OwnerBody == owner)
                QueueDel(uid);
    }

    private void UpdateFollowers(TimeSpan now)
    {
        if (now < _nextTrapCheck)
            return;
        _nextTrapCheck = now + TimeSpan.FromSeconds(0.15);
        var broods = EntityQueryEnumerator<ChangelingBroodComponent>();
        while (broods.MoveNext(out var owner, out var brood))
        {
            if (brood.Target is { } target && (TerminatingOrDeleted(target) || _mobs.IsDead(target) ||
                !_transform.InRange(owner, target, 14f)))
                OrderBrood(brood, null);
        }
        var traps = EntityQueryEnumerator<ChangelingShadowTrapComponent>();
        while (traps.MoveNext(out var uid, out var trap))
        {
            if (trap.Armed > now || TerminatingOrDeleted(uid))
                continue;
            foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(_transform.GetMapCoordinates(uid), 0.55f))
            {
                if (mob.Owner == trap.OwnerBody || !_mobs.IsAlive(mob.Owner) ||
                    _containers.IsEntityOrParentInContainer(mob.Owner) ||
                    !_interaction.InRangeUnobstructed(uid, mob.Owner, 0.8f) || !Slow(mob.Owner, 3, 0.08f))
                    continue;

                SpawnAtPosition("ChangelingShadowSnareVisual", Transform(uid).Coordinates);
                _popup.PopupEntity(Loc.GetString("changeling-trap-hit"), mob.Owner, mob.Owner, PopupType.MediumCaution);
                QueueDel(uid);
                break;
            }
        }
    }
}
