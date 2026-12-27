using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.DeadSpace.Captcha; // DS14
using Content.Shared.Corvax.CCCVars;
using Content.Shared.Corvax.DiscordAuth;
using JetBrains.Annotations;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.Corvax.DiscordAuth;

// TODO: Add minimal Discord account age check for panic bunker by extracting timestamp from snowflake received from API secured with key

/// <summary>
///     Manage Discord linking with SS14 account through external API
/// </summary>
public sealed partial class DiscordAuthManager
{
    [Dependency] private IServerNetManager _netMgr = default!;
    [Dependency] private IPlayerManager _playerMgr = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private CaptchaManager _captcha = default!; // DS14

    private ISawmill _sawmill = default!;
    private readonly HttpClient _httpClient = new();
    public bool IsEnabled { get; private set; } = false;
    private string _apiUrl = string.Empty;
    private string _apiKey = string.Empty;
    public bool IsOpt { get; private set; } = false;

    private Dictionary<NetUserId, bool> _isLoggedIn = new();

    /// <summary>
    ///     Raised when player passed verification or if feature disabled
    /// </summary>
    public event EventHandler<ICommonSession>? PlayerVerified;

    public void Initialize()
    {
        _sawmill = Logger.GetSawmill("discord_auth");

        _cfg.OnValueChanged(CCCVars.DiscordAuthEnabled, v => IsEnabled = v, true);
        _cfg.OnValueChanged(CCCVars.DiscordAuthApiUrl, v => _apiUrl = v, true);
        _cfg.OnValueChanged(CCCVars.DiscordAuthApiKey, v => _apiKey = v, true);
        _cfg.OnValueChanged(CCCVars.DiscordAuthIsOptional, v => IsOpt = v, true);

        _netMgr.RegisterNetMessage<MsgDiscordAuthRequired>();
        _netMgr.RegisterNetMessage<MsgDiscordAuthCheck>(OnAuthCheck);
        _netMgr.RegisterNetMessage<MsgDiscordAuthByPass>(OnByPass);

        _captcha.PlayerPassed += OnCaptchaPassed; // DS14: bots must not get to the Discord check
    }

    private void OnByPass(MsgDiscordAuthByPass message)
    {
        if (!IsEnabled || !IsOpt)
            return;

        var session = _playerMgr.GetSessionById(message.MsgChannel.UserId);
        // DS14-start: the client can send this without having solved the captcha.
        if (_captcha.IsBlocked(session))
            return;
        // DS14-end

        PlayerVerified?.Invoke(this, session);
    }

    private async void OnAuthCheck(MsgDiscordAuthCheck message)
    {
        // DS14-start
        if (!_playerMgr.TryGetSessionByChannel(message.MsgChannel, out var sender) || _captcha.IsBlocked(sender))
            return;
        // DS14-end

        var isVerified = await IsVerified(message.MsgChannel.UserId);
        if (isVerified)
        {
            var session = _playerMgr.GetSessionById(message.MsgChannel.UserId);

            PlayerVerified?.Invoke(this, session);
        }
    }

    // DS14-start: runs after the captcha instead of right after the connection
    private async void OnCaptchaPassed(object? sender, ICommonSession session)
    {
        if (!IsEnabled)
        {
            _isLoggedIn[session.UserId] = true;
            PlayerVerified?.Invoke(this, session);
            return;
        }

        var isVerified = await IsVerified(session.UserId);

        _isLoggedIn[session.UserId] = isVerified;

        if (isVerified)
        {
            PlayerVerified?.Invoke(this, session);
            return;
        }

        var authUrl = await GenerateAuthLink(session.UserId);
        var msg = new MsgDiscordAuthRequired() { AuthUrl = authUrl.Url, QrCode = authUrl.Qrcode };
        session.Channel.SendMessage(msg);
    }
    // DS14-end

    public async Task<DiscordGenerateLinkResponse> GenerateAuthLink(NetUserId userId, CancellationToken cancel = default)
    {
        _sawmill.Info($"Player {userId} requested generation Discord verification link");

        var requestUrl = $"{_apiUrl}/{WebUtility.UrlEncode(userId.ToString())}?key={_apiKey}";
        var response = await _httpClient.PostAsync(requestUrl, null, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancel);
            throw new Exception($"Verification API returned bad status code: {response.StatusCode}\nResponse: {content}");
        }

        var data = await response.Content.ReadFromJsonAsync<DiscordGenerateLinkResponse>(cancellationToken: cancel);
        return data!;
    }

    public async Task<bool> IsVerified(NetUserId userId, CancellationToken cancel = default)
    {
        _sawmill.Debug($"Player {userId} check Discord verification");

        var requestUrl = $"{_apiUrl}/{WebUtility.UrlEncode(userId.ToString())}";
        var response = await _httpClient.GetAsync(requestUrl, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancel);
            throw new Exception($"Verification API returned bad status code: {response.StatusCode}\nResponse: {content}");
        }

        var data = await response.Content.ReadFromJsonAsync<DiscordAuthInfoResponse>(cancellationToken: cancel);
        return data!.IsLinked;
    }

    public bool IsCached(ICommonSession user)
    {
        return _isLoggedIn.TryGetValue(user.UserId, out var isLoggedIn) && isLoggedIn;
    }

    [UsedImplicitly]
    public sealed record DiscordGenerateLinkResponse(string Url, byte[] Qrcode);
    [UsedImplicitly]
    private sealed record DiscordAuthInfoResponse(bool IsLinked);
}
