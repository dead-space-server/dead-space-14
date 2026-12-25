// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration;
using Content.Server.Chat.Managers;
using Content.Shared.Chat;
using Content.Shared.DeadSpace.Vampire;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Robust.Shared.Network;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private QuickDialogSystem _communeDialog = default!;
    [Dependency] private IChatManager _communeChat = default!;

    private static readonly ProtoId<VampireLessonPrototype> CommuneLesson = "VampireCommune";
    private static readonly EntProtoId CommuneAction = "ActionVampireCommune";

    private void InitializeCommune()
    {
        SubscribeLocalEvent<VampireComponent, VampireCommuneActionEvent>(OnVampireCommune);
        SubscribeLocalEvent<VampireThrallComponent, VampireCommuneActionEvent>(OnThrallCommune);
        SubscribeLocalEvent<VampireThrallComponent, ComponentShutdown>(OnThrallCommuneShutdown);
    }

    private void OnVampireCommune(Entity<VampireComponent> entity, ref VampireCommuneActionEvent args)
    {
        if (!args.Handled)
            args.Handled = OpenCommune(entity);
    }

    private void OnThrallCommune(Entity<VampireThrallComponent> entity, ref VampireCommuneActionEvent args)
    {
        if (!args.Handled)
            args.Handled = OpenCommune(entity);
    }

    private void OnThrallCommuneShutdown(Entity<VampireThrallComponent> entity, ref ComponentShutdown args)
    {
        _actions.RemoveAction(entity.Owner, entity.Comp.CommuneReply);
        if (!TerminatingOrDeleted(entity))
            RemComp<VampireThrallIconComponent>(entity);
        if (entity.Comp.Mind == null && TryComp<VampireComponent>(entity.Comp.Sire, out var vampire))
            vampire.BoundBodies.Remove(entity.Owner);
    }

    private bool TryGetCommuneElder(EntityUid speaker, out Entity<VampireComponent> elder)
    {
        elder = default;
        var source = TryComp<VampireThrallComponent>(speaker, out var thrall) ? thrall.Sire : speaker;
        if (!TryComp<VampireComponent>(source, out var vampire))
            return false;

        var elderId = FindClanElder((source, vampire));
        if (!TryComp<VampireComponent>(elderId, out var leader) ||
            !leader.Learned.ContainsKey(CommuneLesson) || _mobs.IsDead(speaker))
            return false;

        elder = (elderId, leader);
        return speaker == elderId || GetClanRetinue(elder).Contains(speaker);
    }

    private bool OpenCommune(EntityUid speaker)
    {
        if (!TryGetCommuneElder(speaker, out _) || !TryComp<ActorComponent>(speaker, out var actor))
            return false;

        var session = actor.PlayerSession;
        _communeDialog.OpenDialog<string>(session, Loc.GetString("vampire-commune-title"),
            Loc.GetString("vampire-commune-prompt"), message => SendCommune(speaker, session, message));
        return true;
    }

    private void SendCommune(EntityUid speaker, ICommonSession session, string message)
    {
        message = message.Trim();
        if (message.Length == 0 || !TryComp<ActorComponent>(speaker, out var actor) || actor.PlayerSession != session ||
            !TryGetCommuneElder(speaker, out var elder) || _communeChat.MessageCharacterLimit(session, message))
            return;

        var recipients = GetClanRetinue(elder).Append(elder.Owner).Distinct()
            .Select(uid => TryComp<ActorComponent>(uid, out var listener) ? listener.PlayerSession.Channel : null)
            .OfType<INetChannel>();
        var wrapped = Loc.GetString("vampire-commune-message",
            ("speaker", FormattedMessage.EscapeText(Name(speaker))), ("message", FormattedMessage.EscapeText(message)));
        _communeChat.ChatMessageToMany(ChatChannel.Radio, message, wrapped, speaker, false, false, recipients,
            Color.FromHex("#d68288"), author: session.UserId);
    }

    private void GrantCommuneReply(EntityUid follower, Entity<VampireComponent> sire)
    {
        if (!TryComp<VampireComponent>(FindClanElder(sire), out var elder) || !elder.Learned.ContainsKey(CommuneLesson))
            return;

        if (TryComp<VampireThrallComponent>(follower, out var thrall))
            _actions.AddAction(follower, ref thrall.CommuneReply, CommuneAction);
        else if (TryComp<VampireComponent>(follower, out var vampire) && vampire.Fledgling)
            _actions.AddAction(follower, ref vampire.CommuneReply, CommuneAction);
    }
}
