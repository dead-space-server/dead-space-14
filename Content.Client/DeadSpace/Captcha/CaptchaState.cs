// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Captcha;
using Robust.Client.Console;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.Captcha;

public sealed partial class CaptchaState : State
{
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IClientConsoleHost _console = default!;
    [Dependency] private CaptchaManager _captcha = default!;

    private CaptchaGui _gui = default!;

    protected override void Startup()
    {
        _gui = new CaptchaGui();
        _gui.AnswerEntered += _captcha.SendAnswer;
        _gui.QuitPressed += () => _console.ExecuteCommand("quit");
        _ui.StateRoot.AddChild(_gui);
    }

    protected override void Shutdown()
    {
        _gui.Dispose();
    }

    public void Show(MsgCaptcha message, Texture picture)
    {
        _gui.Show(message, picture);
    }
}
