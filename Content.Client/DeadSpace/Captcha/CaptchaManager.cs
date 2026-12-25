// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using Content.Shared.DeadSpace.Captcha;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Shared.Network;

namespace Content.Client.DeadSpace.Captcha;

public sealed partial class CaptchaManager
{
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IStateManager _state = default!;

    public void Initialize()
    {
        _net.RegisterNetMessage<MsgCaptcha>(OnCaptcha);
        _net.RegisterNetMessage<MsgCaptchaAnswer>();
    }

    public void SendAnswer(string answer)
    {
        _net.ClientSendMessage(new MsgCaptchaAnswer { Answer = answer });
    }

    private void OnCaptcha(MsgCaptcha message)
    {
        using var stream = new MemoryStream(message.Image);
        _state.RequestStateChange<CaptchaState>().Show(message, Texture.LoadFromPNGStream(stream));
    }
}
