using System.Net;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Info;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Server.Info;

public sealed partial class RulesManager
{
    [Dependency] private IServerDbManager _dbManager = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IPlayerManager _player = default!;
    //DS-14 start
    [Dependency] private ILogManager _log = default!;
    private readonly HashSet<INetChannel> _awaitingAcceptance = new();
    //DS-14 end

    private static DateTime LastValidReadTime => DateTime.UtcNow - TimeSpan.FromDays(60);

    public void Initialize()
    {
        _netManager.Connected += OnConnected;
        _netManager.Disconnect += (_, args) => _awaitingAcceptance.Remove(args.Channel); //DS-14
        _netManager.RegisterNetMessage<SendRulesInformationMessage>();
        _netManager.RegisterNetMessage<RulesAcceptedMessage>(OnRulesAccepted);
    }

    private async void OnConnected(object? sender, NetChannelArgs e)
    {
        var isLocalhost = IPAddress.IsLoopback(e.Channel.RemoteEndPoint.Address) &&
                            _cfg.GetCVar(CCVars.RulesExemptLocal);

        //DS-14 start
        var showRules = !isLocalhost;
        if (showRules)
        {
            try
            {
                var lastRead = await _dbManager.GetLastReadRules(e.Channel.UserId);
                showRules = lastRead == null || lastRead <= LastValidReadTime;
            }
            catch (Exception error)
            {
                _log.GetSawmill("rules").Error($"Failed to load rules acceptance for {e.Channel.UserId}: {error}");
            }
        }

        if (!e.Channel.IsConnected)
            return;

        if (showRules)
            _awaitingAcceptance.Add(e.Channel);
        //DS-14 end

        var showRulesMessage = new SendRulesInformationMessage
        {
            PopupTime = _cfg.GetCVar(CCVars.RulesWaitTime),
            CoreRules = _cfg.GetCVar(CCVars.RulesFile),
            ShouldShowRules = showRules, //DS-14
        };
        _netManager.ServerSendMessage(showRulesMessage, e.Channel);
    }

    private async void OnRulesAccepted(RulesAcceptedMessage message)
    {
        //DS-14 start
        var channel = message.MsgChannel;
        if (!_awaitingAcceptance.Remove(channel))
            return;

        try
        {
            await _dbManager.SetLastReadRules(channel.UserId, DateTime.UtcNow);
        }
        catch (Exception e)
        {
            if (channel.IsConnected)
                _awaitingAcceptance.Add(channel);
            _log.GetSawmill("rules").Error($"Failed to record rules acceptance for {channel.UserId}: {e}");
            return;
        }
        //DS-14 end
        if (message.FuckRules && _player.TryGetSessionById(message.MsgChannel.UserId, out var session))
            _adminLog.Add(LogType.Connection, LogImpact.Extreme, $"Player {session} used the fuckrules command.");
    }
}
