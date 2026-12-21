using Content.Client.Eui;
using Content.Shared.Cloning;
using JetBrains.Annotations;
using Robust.Client.Graphics;

namespace Content.Client.Cloning.UI
{
    [UsedImplicitly]
    public sealed class AcceptCloningEui : BaseEui
    {
        private readonly AcceptCloningWindow _window;
        private AcceptCloningUiButton _choice = AcceptCloningUiButton.Deny; //DS-14

        public AcceptCloningEui()
        {
            _window = new AcceptCloningWindow();

            //DS-14 start
            _window.OnClose += SendChoice;
            _window.DenyButton.OnPressed += _ => _window.Close();
            _window.AcceptButton.OnPressed += _ =>
            {
                _choice = AcceptCloningUiButton.Accept;
                _window.Close();
            };
            //DS-14 end
        }

        private void SendChoice() => SendMessage(new AcceptCloningChoiceMessage(_choice)); //DS-14

        public override void Opened()
        {
            IoCManager.Resolve<IClyde>().RequestWindowAttention();
            _window.OpenCentered();
        }

        public override void Closed()
        {
            _window.OnClose -= SendChoice; //DS-14
            _window.Close();
        }

    }
}
