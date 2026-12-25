using Content.Shared.Power.Components;

namespace Content.Client.Power.Components;

/// <inheritdoc />
[RegisterComponent]
public sealed partial class ApcPowerReceiverComponent : SharedApcPowerReceiverComponent
{
    // DS14-start
    public override float Load { get; set; }

    // The server does not send a state equal to the prototype, so the client has to read these from it.
    [DataField("needsPower")]
    public override bool NeedsPower { get; set; } = true;

    [DataField("powerDisabled")]
    public override bool PowerDisabled { get; set; }
    // DS14-end
}
