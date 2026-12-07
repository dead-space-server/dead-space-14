// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoEtchBathComponent : Component
{
    [DataField]
    public string BoardSlot = "gizmo_board";

    [DataField]
    public string Solution = "bath";

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, float> Acids = new()
    {
        ["SulfuricAcid"] = 1f,
        ["FluorosulfuricAcid"] = 1.8f,
    };

    [DataField]
    public FixedPoint2 MinAcid = 20;

    [DataField]
    public FixedPoint2 AcidPerEtch = 10;

    [DataField]
    public float BaseSeconds = 18f;

    [DataField]
    public float IdealLow = 0.8f;

    [DataField]
    public float IdealHigh = 0.94f;

    [DataField]
    public SoundSpecifier BubbleSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");

    [ViewVariables]
    public bool Etching;

    [ViewVariables, DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan StartTime;

    [ViewVariables]
    public float Rate;
}

[Serializable, NetSerializable]
public enum GizmoEtchBathUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class GizmoEtchBathBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly bool HasBoard;
    public readonly GizmoBoardStage Stage;
    public readonly bool Running;
    public readonly TimeSpan StartTime;
    public readonly float Rate;
    public readonly float Acid;
    public readonly float MinAcid;
    public readonly float IdealLow;
    public readonly float IdealHigh;
    public readonly float LastQuality;
    public readonly GizmoBoardLayout? Layout;
    public readonly int Width;
    public readonly int Height;

    public GizmoEtchBathBoundUserInterfaceState(bool hasBoard, GizmoBoardStage stage, bool running, TimeSpan startTime,
        float rate, float acid, float minAcid, float idealLow, float idealHigh, float lastQuality,
        GizmoBoardLayout? layout, int width, int height)
    {
        HasBoard = hasBoard;
        Stage = stage;
        Running = running;
        StartTime = startTime;
        Rate = rate;
        Acid = acid;
        MinAcid = minAcid;
        IdealLow = idealLow;
        IdealHigh = idealHigh;
        LastQuality = lastQuality;
        Layout = layout;
        Width = width;
        Height = height;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoEtchStartMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class GizmoEtchPullMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class GizmoEtchEjectMessage : BoundUserInterfaceMessage
{
}
