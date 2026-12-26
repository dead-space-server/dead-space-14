// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Limbs;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Surgery;

[Flags, Serializable, NetSerializable]
public enum SurgeryEye : byte
{
    None,
    Left,
    Right,
    Both = Left | Right,
}

[Serializable, NetSerializable]
public readonly record struct DonorEye(string Species, Color Color, string Donor);

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class SurgeryEyesComponent : Component
{
    [AutoNetworkedField] public SurgeryEye Present = SurgeryEye.Both;
    [AutoNetworkedField] public DonorEye Left;
    [AutoNetworkedField] public DonorEye Right;

    public static SurgeryEye Side(string part) => part switch
    {
        "EyeLeft" => SurgeryEye.Left,
        "EyeRight" => SurgeryEye.Right,
        _ => SurgeryEye.Both,
    };

    public static SurgeryEye Remaining(LimbBodyComponent body, SurgeryEyesComponent? eyes)
    {
        if (body.EyesGone >= 2 || body.Organs.Count > (int) LimbOrgan.Eyes && body.Organs[(int) LimbOrgan.Eyes].Missing)
            return SurgeryEye.None;
        if (body.EyesGone == 0)
            return SurgeryEye.Both;

        return eyes?.Present is SurgeryEye.Left or SurgeryEye.Right ? eyes.Present : SurgeryEye.Right;
    }
}
