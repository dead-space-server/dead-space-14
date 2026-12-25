// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Events;
using Content.Server.NPC.HTN;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Item;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private GhostRoleSystem _familiarGhostRoles = default!;
    [Dependency] private SharedItemSystem _familiarItems = default!;

    private static readonly EntProtoId PilotFamiliarAction = "ActionVampirePilotFamiliar";
    private static readonly EntProtoId ReleaseFamiliarAction = "ActionVampireReleaseFamiliar";

    private void InitializeFamiliarControl()
    {
        SubscribeLocalEvent<VampireComponent, VampireFamiliarControlEvent>(OnPilotFamiliar);
        SubscribeLocalEvent<VampireFamiliarComponent, VampireFamiliarControlEvent>(OnReleaseFamiliar);
        SubscribeLocalEvent<VampireFamiliarComponent, MindUnvisitedMessage>(OnFamiliarUnvisited);
        SubscribeLocalEvent<VampireFamiliarComponent, GhostRoleAvailabilityEvent>(OnFamiliarRoleAvailability);
        SubscribeLocalEvent<VampireFamiliarComponent, MobStateChangedEvent>(OnFamiliarStateChanged);
    }

    private bool ConjureFamiliar(Entity<VampireComponent> caster, EntityCoordinates position)
    {
        if (caster.Comp.Familiar is { } old && !TerminatingOrDeleted(old) && !_mobs.IsDead(old))
        {
            _popup.PopupEntity(Loc.GetString("vampire-familiar-already-present"), caster, caster);
            return false;
        }

        var bat = SpawnAtPosition("VampireFamiliarBat", position);
        if (TryComp<TimedDespawnComponent>(bat, out var despawn))
            despawn.Lifetime *= caster.Comp.PowerMultiplier;
        caster.Comp.Familiar = bat;
        EnsureComp<VampireFamiliarComponent>(bat).Master = caster.Owner;
        if (TryComp<LanguageComponent>(caster, out var master))
        {
            var familiar = EnsureComp<LanguageComponent>(bat);
            foreach (var language in master.KnownLanguages)
            {
                if (!master.CantSpeakLanguages.Contains(language) && familiar.KnownLanguages.Add(language))
                    familiar.CantSpeakLanguages.Add(language);
            }
            Dirty(bat, familiar);
        }
        RemComp<HTNComponent>(bat);
        _actions.AddAction(caster.Owner, ref caster.Comp.FamiliarControl, PilotFamiliarAction);
        ScatterBats(position, 4);
        return true;
    }

    private void OnPilotFamiliar(Entity<VampireComponent> caster, ref VampireFamiliarControlEvent args)
    {
        if (args.Handled || !_mobs.IsAlive(caster) || caster.Comp.DominatedTarget != null ||
            caster.Comp.Familiar is not { } bat || TerminatingOrDeleted(bat) || !_mobs.IsAlive(bat) ||
            !TryComp<VampireFamiliarComponent>(bat, out var familiar) || familiar.Master != caster.Owner ||
            !TryComp<ActorComponent>(caster, out _) ||
            !_minds.TryGetMind(caster, out var mindId, out var mind) || mind.VisitingEntity != null)
            return;

        if (HasComp<ActorComponent>(bat) || _minds.TryGetMind(bat, out _, out _))
        {
            _popup.PopupEntity(Loc.GetString("vampire-familiar-is-claimed"), caster, caster);
            return;
        }

        if (TryComp<GhostRoleComponent>(bat, out var role))
            _familiarGhostRoles.UnregisterGhostRole((bat, role));

        familiar.PilotMind = mindId;
        _actions.AddAction(bat, ref familiar.ReleaseAction, ReleaseFamiliarAction);
        _minds.Visit(mindId, bat, mind);
        args.Handled = true;
    }

    private void OnReleaseFamiliar(Entity<VampireFamiliarComponent> bat, ref VampireFamiliarControlEvent args)
    {
        if (args.Handled || bat.Comp.PilotMind is not { } mindId)
            return;

        _minds.UnVisit(mindId);
        args.Handled = true;
    }

    private void OnFamiliarUnvisited(Entity<VampireFamiliarComponent> bat, ref MindUnvisitedMessage args)
    {
        bat.Comp.PilotMind = null;
        _actions.RemoveAction(bat.Owner, bat.Comp.ReleaseAction);
        bat.Comp.ReleaseAction = null;
        if (_mobs.IsAlive(bat) && _mobs.IsAlive(bat.Comp.Master) && !TerminatingOrDeleted(bat) &&
            TryComp<GhostRoleComponent>(bat, out var role))
            _familiarGhostRoles.RegisterGhostRole((bat.Owner, role));
    }

    private void OnFamiliarRoleAvailability(Entity<VampireFamiliarComponent> bat, ref GhostRoleAvailabilityEvent args)
    {
        if (bat.Comp.PilotMind != null || !_mobs.IsAlive(bat) || !_mobs.IsAlive(bat.Comp.Master))
            args.Cancel();
    }

    private void OnFamiliarStateChanged(Entity<VampireFamiliarComponent> bat, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
        {
            var item = EnsureComp<ItemComponent>(bat);
            _familiarItems.SetSize(bat, "Tiny", item);
            if (TryComp<TimedDespawnComponent>(bat, out var despawn))
            {
                bat.Comp.LifetimeBeforeDeath = despawn.Lifetime;
                RemComp<TimedDespawnComponent>(bat);
            }

            if (TryComp<GhostRoleComponent>(bat, out var role))
                _familiarGhostRoles.UnregisterGhostRole((bat.Owner, role));
            if (bat.Comp.PilotMind is { } pilot)
                _minds.UnVisit(pilot);
        }
        else if (args.OldMobState == MobState.Dead)
        {
            _containers.TryRemoveFromContainer(bat.Owner, force: true);
            RemComp<ItemComponent>(bat);
            if (bat.Comp.LifetimeBeforeDeath is { } lifetime)
                EnsureComp<TimedDespawnComponent>(bat).Lifetime = lifetime;
            bat.Comp.LifetimeBeforeDeath = null;
        }
    }

    private void UpdateFamiliarControl(Entity<VampireComponent> caster)
    {
        if (caster.Comp.Familiar is not { } bat ||
            !TerminatingOrDeleted(bat) && !_mobs.IsDead(bat) && !_mobs.IsDead(caster))
            return;

        if (TryComp<VampireFamiliarComponent>(bat, out var familiar) && familiar.PilotMind is { } mindId)
            _minds.UnVisit(mindId);

        if (_mobs.IsDead(caster) && !_mobs.IsDead(bat))
            QueueDel(bat);

        caster.Comp.Familiar = null;
        _actions.RemoveAction(caster.Owner, caster.Comp.FamiliarControl);
        caster.Comp.FamiliarControl = null;
    }
}
