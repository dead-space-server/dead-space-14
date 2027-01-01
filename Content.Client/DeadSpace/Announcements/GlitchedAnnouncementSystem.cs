// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.UserInterface.Systems.Chat;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.DeadSpace.Announcements;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Announcements;

/// <summary>Breaks up an announcement already standing in the chat and rewrites it into another one.</summary>
public sealed partial class GlitchedAnnouncementSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private static readonly TimeSpan FrameTime = TimeSpan.FromSeconds(0.07);

    private readonly List<Glitch> _glitches = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<GlitchedAnnouncementEvent>(OnGlitched);
    }

    private void OnGlitched(GlitchedAnnouncementEvent args)
    {
        // Real time: the sound it follows does not wait for the game either.
        _glitches.Add(new Glitch(args, _timing.RealTime + args.Delay));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;
        for (var i = _glitches.Count - 1; i >= 0; i--)
        {
            var glitch = _glitches[i];
            if (now < glitch.NextFrame)
                continue;

            glitch.NextFrame = now + FrameTime;

            // Looked up only now: the chat message and the event may come in any order.
            glitch.Line ??= FindLine(glitch.Args.From);
            if (glitch.Line == null)
            {
                _glitches.RemoveAt(i);
                continue;
            }

            var progress = _config.GetCVar(CCVars.ReducedMotion) || glitch.Args.Duration <= TimeSpan.Zero
                ? 1f
                : (float) ((now - glitch.Start) / glitch.Args.Duration);
            var text = GlitchText.Mix(glitch.Args.From, glitch.Args.To, progress, glitch.Frame++);

            glitch.Line.Message = text;
            _ui.GetUIController<ChatUIController>().RewriteMessage(glitch.Line,
                Loc.GetString("chat-manager-sender-announcement-wrap-message",
                    ("sender", glitch.Args.Sender),
                    ("message", FormattedMessage.EscapeText(text))));

            if (progress >= 1f)
                _glitches.RemoveAt(i);
        }
    }

    private ChatMessage? FindLine(string text)
    {
        var history = _ui.GetUIController<ChatUIController>().History;
        for (var i = history.Count - 1; i >= 0; i--)
        {
            if (history[i].Msg.Channel == ChatChannel.Radio && history[i].Msg.Message == text)
                return history[i].Msg;
        }

        return null;
    }

    private sealed class Glitch(GlitchedAnnouncementEvent args, TimeSpan start)
    {
        public readonly GlitchedAnnouncementEvent Args = args;
        public readonly TimeSpan Start = start;
        public TimeSpan NextFrame = start;
        public ChatMessage? Line;
        public int Frame;
    }
}
