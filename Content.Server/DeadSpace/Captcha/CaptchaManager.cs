// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Threading.Tasks;
using Content.Server.Corvax.DiscordAuth;
using Content.Shared.DeadSpace.Captcha;
using Content.Shared.DeadSpace.CCCCVars;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Captcha;

/// <summary>
/// Asks new connections to solve a picture before they are let into the join queue and the game.
/// </summary>
public sealed partial class CaptchaManager
{
    public const int MaxAttempts = 3;

    /// <summary>
    /// Added to the time shown to the player, so a slow connection does not eat into it.
    /// </summary>
    private static readonly TimeSpan NetworkGrace = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The captcha is shown when the client reports that it is ready. A bot that never does would hold its slot forever.
    /// Long, because a slow client first has to download the resources uploaded by admins.
    /// </summary>
    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromMinutes(2);

    [Dependency] private IServerNetManager _net = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private DiscordAuthManager _discordAuth = default!;

    private readonly Dictionary<ICommonSession, Challenge> _pending = new();

    // Kept until the server restarts, so a reconnect does not ask again.
    private readonly HashSet<NetUserId> _solved = new();

    private ISawmill _sawmill = default!;
    private bool _enabled;

    /// <summary>
    /// Connections that have not solved the captcha or have not got to it yet.
    /// </summary>
    public int PendingCount => _enabled
        ? _pending.Count + _player.Sessions.Count(session => session.Status == SessionStatus.Connecting)
        : 0;

    /// <summary>
    /// Raised when the player solved the captcha or did not have to.
    /// </summary>
    public event EventHandler<ICommonSession>? PlayerPassed;

    public void Initialize()
    {
        _sawmill = _log.GetSawmill("captcha");
        _net.RegisterNetMessage<MsgCaptcha>();
        _net.RegisterNetMessage<MsgCaptchaAnswer>(OnAnswer);
        _net.Connected += OnConnected;
        _discordAuth.PlayerVerified += OnPlayerVerified;
        _player.PlayerStatusChanged += OnPlayerStatusChanged;
        _cfg.OnValueChanged(CCCCVars.CaptchaEnabled, OnEnabledChanged, true);
    }

    /// <summary>
    /// Whether the session still has to solve the captcha. The engine accepts its commands and messages already.
    /// </summary>
    public bool IsBlocked(ICommonSession session)
    {
        return _enabled
               && session.Status is SessionStatus.Connecting or SessionStatus.Connected
               && !_solved.Contains(session.UserId);
    }

    internal string? GetAnswer(ICommonSession session)
    {
        return _pending.GetValueOrDefault(session)?.Answer;
    }

    private void OnEnabledChanged(bool enabled)
    {
        _enabled = enabled;
        if (enabled)
            return;

        var waiting = new List<ICommonSession>(_pending.Keys);
        _pending.Clear();
        foreach (var session in waiting)
        {
            PlayerPassed?.Invoke(this, session);
        }
    }

    private void OnConnected(object? sender, NetChannelArgs args)
    {
        var channel = args.Channel;
        Timer.Spawn(ReadyTimeout, () =>
        {
            if (_enabled
                && _player.TryGetSessionByChannel(channel, out var session)
                && session.Channel == channel // Not a later connection of the same account.
                && session.Status == SessionStatus.Connecting)
            {
                Kick(session, "captcha-kick-time");
            }
        });
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus == SessionStatus.Disconnected)
            _pending.Remove(args.Session);
    }

    private async void OnPlayerVerified(object? sender, ICommonSession session)
    {
        if (!_enabled || _solved.Contains(session.UserId))
        {
            PlayerPassed?.Invoke(this, session);
            return;
        }

        var time = TimeSpan.FromSeconds(_cfg.GetCVar(CCCCVars.CaptchaTime));
        var challenge = new Challenge(_timing.RealTime + time);

        // The client can ask for the Discord check again, that must not restart the countdown.
        if (!_pending.TryAdd(session, challenge))
            return;

        Timer.Spawn(time + NetworkGrace, () =>
        {
            if (IsCurrent(session, challenge))
                Kick(session, "captcha-kick-time");
        });

        await SendPicture(session, challenge);
    }

    private async void OnAnswer(MsgCaptchaAnswer message)
    {
        // The answer is null while a new picture is being drawn.
        if (!_player.TryGetSessionByChannel(message.MsgChannel, out var session)
            || !_pending.TryGetValue(session, out var challenge)
            || challenge.Answer == null)
        {
            return;
        }

        if (CaptchaImage.IsRight(challenge.Answer, message.Answer))
        {
            _pending.Remove(session);
            _solved.Add(session.UserId);
            PlayerPassed?.Invoke(this, session);
            return;
        }

        challenge.Answer = null;
        if (++challenge.FailedAttempts >= MaxAttempts)
        {
            Kick(session, "captcha-kick-attempts");
            return;
        }

        await SendPicture(session, challenge);
    }

    private async Task SendPicture(ICommonSession session, Challenge challenge)
    {
        // Off the main thread: a wave of bots must not slow the round down.
        var (answer, png) = await Task.Run(CaptchaImage.Create);
        if (!IsCurrent(session, challenge))
            return;

        challenge.Answer = answer;
        session.Channel.SendMessage(new MsgCaptcha
        {
            Image = png,
            SecondsLeft = (float) (challenge.Deadline - _timing.RealTime).TotalSeconds,
            AttemptsLeft = (byte) (MaxAttempts - challenge.FailedAttempts),
            Retry = challenge.FailedAttempts > 0,
        });
    }

    private bool IsCurrent(ICommonSession session, Challenge challenge)
    {
        return _pending.TryGetValue(session, out var current) && current == challenge;
    }

    private void Kick(ICommonSession session, string reason)
    {
        _pending.Remove(session);
        _sawmill.Info($"{session} did not solve the captcha: {reason}");
        session.Channel.Disconnect(Loc.GetString(reason));
    }

    private sealed class Challenge(TimeSpan deadline)
    {
        public readonly TimeSpan Deadline = deadline;
        public string? Answer;
        public int FailedAttempts;
    }
}
