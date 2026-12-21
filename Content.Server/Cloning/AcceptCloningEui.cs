using Content.Server.EUI;
using Content.Shared.Cloning;
using Content.Shared.Eui;
using Content.Shared.Mind;

namespace Content.Server.Cloning
{
    public sealed class AcceptCloningEui : BaseEui
    {
        //DS-14 start
        private readonly Action _accept;

        public AcceptCloningEui(EntityUid mindId, MindComponent mind, CloningPodSystem cloningPodSys)
            : this(() => cloningPodSys.TransferMindToClone(mindId, mind))
        {
        }

        internal AcceptCloningEui(Action accept)
        {
            _accept = accept;
        }
        //DS-14 end

        public override void HandleMessage(EuiMessageBase msg)
        {
            base.HandleMessage(msg);

            if (msg is not AcceptCloningChoiceMessage choice ||
                choice.Button != AcceptCloningUiButton.Accept || IsShutDown) //DS-14
            {
                Close();
                return;
            }

            _accept(); //DS-14
            Close();
        }
    }
}
