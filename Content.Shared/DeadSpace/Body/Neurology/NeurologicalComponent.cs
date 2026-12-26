// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Body.Neurology;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NeurologicalComponent : Component
{
    [AutoNetworkedField] public byte[] Loss = new byte[BrainMap.Count];
    [AutoNetworkedField] public bool Processor;
    [AutoNetworkedField] public int Pressure;
    [AutoNetworkedField] public int MotorLegs;

    public int Severity(BrainFunction function, bool left) => Loss[(int) function + (left ? 0 : BrainMap.Half)];

    public int Worst(BrainFunction function) => Math.Max(Severity(function, true), Severity(function, false));
}
