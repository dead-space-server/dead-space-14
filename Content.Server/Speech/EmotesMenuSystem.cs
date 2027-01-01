using Content.Shared.Chat;
using Content.Server.Chat.Systems;
//DS-14 start
using Content.Server.Chat.Managers;
using Content.Shared.Players.RateLimiting;
//DS-14 end
using Robust.Shared.Prototypes;

namespace Content.Server.Speech;

public sealed partial class EmotesMenuSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!; //DS-14

    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<PlayEmoteMessage>(OnPlayEmote);
    }

    private void OnPlayEmote(PlayEmoteMessage msg, EntitySessionEventArgs args)
    {
        var player = args.SenderSession.AttachedEntity;
        if (!player.HasValue)
            return;

        if (!_prototypeManager.Resolve(msg.ProtoId, out var proto) || proto.ChatTriggers.Count == 0)
            return;

        //DS-14 start
        if (_chatManager.HandleRateLimit(args.SenderSession) != RateLimitStatus.Allowed)
            return;

        _chat.TryEmoteWithChat(player.Value, proto);
        //DS-14 end
    }
}
