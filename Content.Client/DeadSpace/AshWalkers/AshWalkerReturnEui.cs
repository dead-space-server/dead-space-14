// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Eui;
using Content.Shared.DeadSpace.UI;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client.DeadSpace.AshWalkers;

[UsedImplicitly]
public sealed class AshWalkerReturnEui : BaseEui
{
    private readonly AshWalkerReturnWindow _window = new();

    private YesNoUiButton _choice = YesNoUiButton.No;

    public AshWalkerReturnEui()
    {
        _window.OnClose += SendChoice;
        _window.NoButton.OnPressed += _ => _window.Close();
        _window.YesButton.OnPressed += _ =>
        {
            _choice = YesNoUiButton.Yes;
            _window.Close();
        };
    }

    private void SendChoice() => SendMessage(new YesNoChoiceMessage(_choice));

    public override void Opened() => _window.OpenCentered();

    public override void HandleState(EuiStateBase state)
    {
        if (state is not YesNoEuiState prompt)
            return;
        _window.Title = prompt.Title;
        _window.MessageLabel.SetMessage(prompt.Text);
    }

    public override void Closed()
    {
        _window.OnClose -= SendChoice;
        _window.Close();
    }
}
