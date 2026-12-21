// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Genetics;
using Content.Shared.Alert;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Interaction.Components;
using Content.Shared.Kitchen.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Server.DeadSpace.Venus;

public sealed partial class VenusMotherSystem
{
    internal static readonly TimeSpan Absorption = TimeSpan.FromSeconds(300);
    [Dependency] private AlertsSystem _alerts = default!;
    private const string Mouth = "venus-mouth";

    private int SecondsLeft(VenusLifeComponent life) =>
        Math.Max(0, (int) Math.Ceiling((life.DigestAt - _time.CurTime).TotalSeconds));

    private void OnEscape(Entity<VenusMotherComponent> ent, ref ContainerIsRemovingAttemptEvent args)
    {
        if (args.Container.ID == Mouth && ent.Comp.Full)
            args.Cancel();
    }

    private bool Swallow(Entity<VenusMotherComponent> ent, VenusLifeComponent life, EntityUid target)
    {
        if (life.Captive != null || ent.Comp.Stage < 2 || HasComp<BlockMovementComponent>(target) ||
            !_containers.TryGetContainer(ent.Owner, Mouth, out var slot) || !_containers.Insert(target, slot))
            return false;

        var captive = EnsureComp<VenusCaptiveComponent>(target);
        EnsureComp<BlockMovementComponent>(target);
        life.Captive = target;
        life.DigestAt = _time.CurTime + Absorption;
        captive.Deadline = life.DigestAt;
        _alerts.ShowAlert(target, "VenusAbsorption", cooldown: (_time.CurTime, life.DigestAt));
        captive.Action = AddButton(target, VenusSkill.Knock);
        Dirty(target, captive);
        ent.Comp.Full = true;
        _appearance.SetData(ent.Owner, VenusVisual.Loaded, true);
        Dirty(ent);
        Tell(target, "venus-caught");
        _popup.PopupEntity(Loc.GetString("venus-capture"), ent.Owner);
        return true;
    }

    private void RescueVerb(Entity<VenusMotherComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        PruneVerbs(ent, ref args);
        if (!args.CanAccess || !args.CanInteract || !ent.Comp.Full || args.User == ent.Owner ||
            args.Using is not { } blade || !HasComp<SharpComponent>(blade))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("venus-cut"),
            Act = () => TryRescue(ent, user, blade),
        });
    }

    private bool TryRescue(Entity<VenusMotherComponent> ent, EntityUid user, EntityUid blade)
    {
        if (user == ent.Owner || !ent.Comp.Full || !HasComp<SharpComponent>(blade) ||
            HasComp<VenusCaptiveComponent>(user) || !_hands.TryGetActiveItem(user, out var held) || held != blade ||
            !_reach.InRangeUnobstructed(user, ent.Owner, 1.65f) ||
            !TryComp<VenusLifeComponent>(ent, out var life) || life.Captive == user)
            return false;

        Release(ent, life);
        Hit(user, ent, "Slash", 24);
        _popup.PopupEntity(Loc.GetString("venus-saved"), ent.Owner);
        return true;
    }

    private void Release(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (life.Captive is not { } person)
            return;
        life.Captive = null;
        ent.Comp.Full = false;
        if (!TerminatingOrDeleted(person))
        {
            if (TryComp<VenusCaptiveComponent>(person, out var captive) && captive.Action is { } action)
                _actions.RemoveAction(person, action);
            _alerts.ClearAlert(person, "VenusAbsorption");
            RemComp<VenusCaptiveComponent>(person);
            RemComp<BlockMovementComponent>(person);
            _containers.RemoveEntity(ent.Owner, person, force: true);
        }
        if (!TerminatingOrDeleted(ent.Owner))
        {
            _appearance.SetData(ent.Owner, VenusVisual.Loaded, false);
            Dirty(ent);
        }
    }

    private void Digest(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (life.Captive is not { } target)
            return;
        if (TerminatingOrDeleted(target) || !_containers.TryGetContainer(ent.Owner, Mouth, out var slot) ||
            !slot.Contains(target))
        {
            Release(ent, life);
            return;
        }
        if (life.DigestAt > _time.CurTime)
            return;

        if (!EntityManager.System<GeneticsSystem>().AbsorbInPlant(target, ent.Owner))
        {
            Release(ent, life);
            return;
        }

        Release(ent, life);
        QueueDel(target);
        ent.Comp.Food = Math.Min(100, ent.Comp.Food + (ent.Comp.Maw == 1 ? 90 : 55));
        Dirty(ent);
        _popup.PopupEntity(Loc.GetString("venus-remains"), ent.Owner);
    }
}
