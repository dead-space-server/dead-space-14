// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.DeadSpace.Genetics;
using Content.Server.DeadSpace.OrganPrinter;
using Content.Server.Ghost;
using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Changeling;

// The mind owns a separate, non-physical entity. Deleting the meal cannot delete its player.
[RegisterComponent]
public sealed partial class AbsorbedVoiceComponent : Component
{
    public EntityUid Captor;
    internal PlantRecovery? Recovery;
    public EntityUid? Origin;
    public EntityUid Victim;
    public EntityUid? Watching;
    public EntityUid? Console;
    public EntityUid? Printer;
    public EntProtoId Brain = "OrganHumanBrain";
    public int Number;
    public TimeSpan NextMessage;
}

public sealed partial class AbsorbedVoiceSystem : EntitySystem
{
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedEyeSystem _eyes = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private Content.Shared.Administration.Logs.ISharedAdminLogManager _log = default!;
    private static readonly EntProtoId LeaveAction = "ActionLeaveAbsorbedVoice";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AbsorbedVoiceComponent, LeaveAbsorbedVoiceEvent>(OnLeave);
        SubscribeLocalEvent<AbsorbedVoiceComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(OnRecipients);
    }

    internal void Remember(EntityUid captor, ChangelingGenomeComponent genome, EntityUid victim)
    {
        if (!_mobs.IsDead(victim) || !_minds.TryGetMind(victim, out var mind, out var owner) ||
            owner.CurrentEntity != victim || owner.OwnedEntity != victim || mind == captor ||
            !TryComp<MindComponent>(captor, out var predator) || predator.OwnedEntity is not { } host)
            return;

        var proxy = Preserve(host, victim, mind, owner, captor, genome.Origin, ++genome.LastVoice);
        Follow(proxy, Comp<AbsorbedVoiceComponent>(proxy), host);
        Notify(proxy, "genetics-voice-offer");
    }

    internal EntityUid Preserve(EntityUid host, EntityUid victim, EntityUid mind, MindComponent owner,
        EntityUid captor = default, EntityUid? origin = null, int number = 0)
    {
        var proxy = SpawnAtPosition("MobAbsorbedVoice", _transform.ToCoordinates(_transform.GetMapCoordinates(host)));
        var voice = AddComp<AbsorbedVoiceComponent>(proxy);
        voice.Victim = mind;
        voice.Captor = captor;
        voice.Origin = origin;
        voice.Number = number;
        var brain = _body.GetBodyOrgans(victim).FirstOrDefault(item => HasComp<BrainComponent>(item.Id)).Id;
        if (brain.IsValid() && MetaData(brain).EntityPrototype is { } prototype)
            voice.Brain = prototype.ID;

        _actions.AddAction(proxy, LeaveAction);
        _minds.TransferTo(mind, proxy, mind: owner);
        if (number == 0)
            Notify(proxy, "venus-absorbed");
        return proxy;
    }

    internal bool OwnsVoice(EntityUid proxy, AbsorbedVoiceComponent voice) =>
        !TerminatingOrDeleted(proxy) && !EntityManager.IsQueuedForDeletion(proxy) &&
        TryComp<MindComponent>(voice.Victim, out var mind) && mind.OwnedEntity == proxy && mind.CurrentEntity == proxy;

    internal EntityUid? Host(EntityUid proxy, AbsorbedVoiceComponent voice, bool allowDead = false)
    {
        if (!voice.Captor.IsValid() || voice.Console != null || !OwnsVoice(proxy, voice) ||
            !TryComp<MindComponent>(voice.Captor, out var mind) || mind.OwnedEntity is not { } target ||
            !TryComp<ChangelingGenomeComponent>(voice.Captor, out var genome) || voice.Origin != genome.Origin ||
            TerminatingOrDeleted(target) || !allowDead && _mobs.IsDead(target) ||
            !HasComp<ChangelingEvolutionComponent>(target) && MetaData(target).EntityPrototype?.ID != "MobChangelingWorm")
            return null;

        return target;
    }

    private void OnLeave(Entity<AbsorbedVoiceComponent> ent, ref LeaveAbsorbedVoiceEvent args)
    {
        if (!args.Handled && args.Performer == ent.Owner && OwnsVoice(ent, ent.Comp))
            args.Handled = EntityManager.System<GhostSystem>().OnGhostAttempt(ent.Comp.Victim, false);
    }

    private void OnMindRemoved(Entity<AbsorbedVoiceComponent> ent, ref MindRemovedMessage args)
    {
        if (ent.Comp.Recovery is { } recovery && args.Mind.Owner == recovery.Mind &&
            args.TransferEntity is { } ghost && HasComp<Content.Shared.Ghost.GhostComponent>(ghost))
            recovery.Owner = ghost;

        if (ent.Comp.Printer is { } printer)
            EntityManager.System<OrganPrinterSystem>().CancelVoiceBrain(printer, ent.Owner);
        if (ent.Comp.Console is { } console && TryComp<GeneticsWorkbenchComponent>(console, out var lab) &&
            lab.BufferedVoice == ent.Owner)
            lab.BufferedVoice = null;

        QueueDel(ent.Owner);
        EntityManager.System<GeneticsSystem>().RefreshVoices(ent.Comp);
    }

    private void Follow(EntityUid proxy, AbsorbedVoiceComponent voice, EntityUid? host)
    {
        if (voice.Watching == host)
            return;

        voice.Watching = host;
        _eyes.SetTarget(proxy, host);
        _eyes.SetDrawFov(proxy, true);
        if (host is { } target)
            _transform.SetMapCoordinates(proxy, _transform.GetMapCoordinates(target));
    }

    internal void Extract(EntityUid proxy, AbsorbedVoiceComponent voice, EntityUid console)
    {
        voice.Console = console;
        Follow(proxy, voice, null);
        _transform.SetMapCoordinates(proxy, _transform.GetMapCoordinates(console));
        Notify(proxy, "genetics-voice-separated");
    }

    private void Notify(EntityUid proxy, LocId key)
    {
        if (!TryComp<ActorComponent>(proxy, out var actor))
            return;

        var message = Loc.GetString(key);
        _chat.ChatMessageToOne(ChatChannel.Server, message, FormattedMessage.EscapeText(message),
            default, false, actor.PlayerSession.Channel, Color.FromHex("#CD9BB0"), true);
    }

    // Called after the usual chat rate limit, moderation and sanitization, before emotes and radio routing.
    internal void Speak(EntityUid proxy, AbsorbedVoiceComponent voice, string message, InGameICChatType type)
    {
        if (type == InGameICChatType.Emote || string.IsNullOrWhiteSpace(message) || message.Any(char.IsControl) ||
            voice.NextMessage > _time.CurTime || Host(proxy, voice) is not { } host ||
            !TryComp<ActorComponent>(host, out var actor))
            return;

        voice.NextMessage = _time.CurTime + TimeSpan.FromSeconds(1);
        var text = Loc.GetString("genetics-voice-received", ("n", voice.Number), ("message", message));
        _chat.ChatMessageToOne(type == InGameICChatType.Whisper ? ChatChannel.Whisper : ChatChannel.Local,
            text, FormattedMessage.EscapeText(text), default, false, actor.PlayerSession.Channel, Color.FromHex("#CD9BB0"), false);
        _log.Add(LogType.Chat, LogImpact.Low, $"Absorbed voice {voice.Number} to {ToPrettyString(host)}: {message}");
    }

    private void OnRecipients(ExpandICChatRecipientsEvent args)
    {
        // Keep the speaker's usual recipients. Only the captor's speech reaches a disembodied listener.
        var voices = EntityQueryEnumerator<AbsorbedVoiceComponent, ActorComponent>();
        while (voices.MoveNext(out var proxy, out var voice, out var actor))
        {
            if (Host(proxy, voice) == args.Source)
                args.Recipients[actor.PlayerSession] = new ChatSystem.ICChatRecipientData(0, false);
            else
                args.Recipients.Remove(actor.PlayerSession);
        }
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<AbsorbedVoiceComponent>();
        while (query.MoveNext(out var proxy, out var voice))
        {
            if (!OwnsVoice(proxy, voice))
                continue;

            if (voice.Printer is { } printer && TerminatingOrDeleted(printer))
            {
                voice.Printer = null;
                EntityManager.System<GeneticsSystem>().RefreshVoices(voice);
            }

            if (voice.Console is { } console && TerminatingOrDeleted(console) && voice.Printer == null)
                voice.Console = null;
            Follow(proxy, voice, Host(proxy, voice));
        }
    }
}
