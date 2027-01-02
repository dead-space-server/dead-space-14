// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Humanoid;
using Content.Shared.Mindshield.Components;
using Content.Shared.Movement.Components;

namespace Content.Server.DeadSpace.Changeling;

public sealed partial class ChangelingEvolutionSystem
{
    private bool PowerHint(EntityUid owner, string key, params (string, object)[] values)
    {
        _popup.PopupEntity(Loc.GetString(key, values), owner, owner);
        return false;
    }

    private bool Trip(Entity<ChangelingEvolutionComponent> ent, EntityUid target)
    {
        if (!_stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(1.4), drop: false))
            return PowerHint(ent, "changeling-resisted");

        foreach (var action in ent.Comp.FormActions)
        {
            if (MetaData(action).EntityPrototype?.ID == "ActionChangelingSidestep")
                _actions.RemoveCooldown(action);
        }
        SpawnAtPosition("ChangelingSidestepVisual", Transform(target).Coordinates);
        return true;
    }

    private bool Susceptible(EntityUid owner, EntityUid target)
    {
        return owner != target && !ChangelingSkills.IsIpc(EntityManager, target) && HasComp<HumanoidAppearanceComponent>(target) && _mobs.IsAlive(target) &&
            !HasComp<MindShieldComponent>(target) && !HasComp<ChangelingEvolutionComponent>(target) &&
            !_containers.IsEntityOrParentInContainer(target) && _interaction.InRangeUnobstructed(owner, target, 5f);
    }

    private bool Compel(EntityUid owner, EntityUid target, EntityUid? eye = null)
    {
        if (!Susceptible(eye ?? owner, target) || !HasComp<InputMoverComponent>(target) ||
            HasComp<ChangelingCompelledComponent>(target) || HasComp<ChangelingCompelledComponent>(owner))
            return PowerHint(owner, "changeling-resisted");

        var link = AddComp<ChangelingCompelledComponent>(target);
        link.Source = eye ?? owner;
        link.Controller = owner;
        link.Until = _timing.CurTime + TimeSpan.FromSeconds(eye == null ? 8 : 6);
        if (eye == null)
            SpeakCommand(owner, "changeling-command-come");
        Dirty(target, link);
        _popup.PopupEntity(Loc.GetString("changeling-command-target"), target, target);
        _popup.PopupEntity(Loc.GetString("changeling-command-start"), owner, owner);
        return true;
    }

    private void SpeakCommand(EntityUid owner, string phrase)
        => EntityManager.System<ChatSystem>().TrySendInGameICMessage(owner, Loc.GetString(phrase),
            InGameICChatType.Speak, hideChat: false, checkRadioPrefix: false);

    private bool DisarmMind(EntityUid owner, EntityUid target)
    {
        if (!Susceptible(owner, target))
            return PowerHint(owner, "changeling-resisted");
        if ((!TryComp<ChangelingCompelledComponent>(target, out var link) || link.Source != owner) &&
            !_interaction.InRangeUnobstructed(owner, target, 1.5f))
            return PowerHint(owner, "changeling-disarm-reach");

        if (!_hands.TryGetActiveItem(target, out var held) || !_hands.TryDrop(target, held.Value, checkActionBlocker: false))
            return PowerHint(owner, "changeling-empty-hand");
        SpeakCommand(owner, "changeling-command-throw");
        var away = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(owner);
        var direction = away.LengthSquared() > 0.01f ? Vector2.Normalize(away) : _transform.GetWorldRotation(target).ToWorldVec();
        _throwing.TryThrow(held.Value, direction * 5f, 7f, target, recoil: false);
        _popup.PopupEntity(Loc.GetString("changeling-open-hand"), target, target);
        return true;
    }

    private bool Repel(EntityUid owner, EntityUid target)
    {
        if (!_mobs.IsAlive(target) || !GetDirection(owner, Transform(target).Coordinates, out var origin, out _))
            return false;
        var delta = _transform.GetWorldPosition(target) - origin.Position;
        Strike(ChangelingStrike.Lance, origin, delta);
        if (TryComp<ChangelingCompelledComponent>(target, out var link) && link.Source == owner)
        {
            RemComp<ChangelingCompelledComponent>(target);
            if (_hands.TryGetActiveItem(target, out var item))
                _hands.TryDrop(target, item.Value, checkActionBlocker: false);
        }
        ApplyPiercingDamage(owner, target, 14, 0);
        _throwing.PushFrom(owner, target, 3.5f);
        Slow(target, 2, 0.5f);
        return true;
    }

    private void OnCompelledDamage(Entity<ChangelingCompelledComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased)
            RemCompDeferred<ChangelingCompelledComponent>(ent);
    }

    private void UpdateCompelled(TimeSpan now)
    {
        var links = EntityQueryEnumerator<ChangelingCompelledComponent>();
        while (links.MoveNext(out var target, out var link))
        {
            if (now >= link.Until || TerminatingOrDeleted(link.Source) ||
                !ValidController(link) || !Susceptible(link.Source, target))
                RemCompDeferred<ChangelingCompelledComponent>(target);
        }
    }
}
