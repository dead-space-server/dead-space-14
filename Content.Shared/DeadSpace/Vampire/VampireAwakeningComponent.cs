// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Vampire;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireAwakeningComponent : Component
{
    public const float OpeningDrop = 4f / 32f;
    public const float EyesAt = 0.72f;
    public const float FogAt = 1.55f;
    public const float BatsAt = 2.45f;
    public const float RiseAt = 3.35f;
    public const float LineAt = 4.65f;
    public const float SettleAt = 5.05f;
    public const float Duration = 6.25f;

    [AutoNetworkedField] public TimeSpan Start;
    public EntityUid Coffin;
    public EntityUid? Eyes;
    public VampireAwakeningStage Stage;
}

public enum VampireAwakeningStage : byte
{
    Lid,
    Eyes,
    Fog,
    Bats,
    Rise,
    Spoken,
}
