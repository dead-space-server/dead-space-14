// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class GizmoWorkbenchComponent : Component
{
    public GizmoSolderPlan? Plan;
    public EntityUid? Operator;
    public EntityUid? Board;
    public string Joint = "";
    public TimeSpan Start;
    public TimeSpan NextSchematicWrite;
    public TimeSpan? Feed;

    [DataField]
    public string BoardSlot = "gizmo_board";

    [DataField]
    public string IronSlot = "gizmo_iron";

    [DataField]
    public string PartsContainer = "gizmo_parts";

    [DataField]
    public int MaxStoredParts = 48;

    [DataField]
    public Dictionary<string, int> Scrap = new();

    [DataField]
    public SoundSpecifier SolderSound = new SoundPathSpecifier("/Audio/Effects/sizzle.ogg");
}

[Serializable, NetSerializable]
public enum GizmoWorkbenchUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class GizmoWorkbenchBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly bool HasBoard;
    public readonly int Width;
    public readonly int Height;
    public readonly int Copper;
    public readonly int MaxParts;
    public readonly GizmoBoardStage Stage;
    public readonly GizmoBoardLayout Layout;
    public readonly Dictionary<string, float> Joints;
    public readonly Dictionary<string, int> Stored;
    public readonly bool HasIron;
    public readonly int Solder;
    public string[] Installed = Array.Empty<string>();

    public GizmoWorkbenchBoundUserInterfaceState(bool hasBoard, int width, int height, int copper, int maxParts,
        GizmoBoardStage stage, GizmoBoardLayout layout, Dictionary<string, float> joints,
        Dictionary<string, int> stored, bool hasIron, int solder)
    {
        HasBoard = hasBoard;
        Width = width;
        Height = height;
        Copper = copper;
        MaxParts = maxParts;
        Stage = stage;
        Layout = layout;
        Joints = joints;
        Stored = stored;
        HasIron = hasIron;
        Solder = solder;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoWorkbenchSaveLayoutMessage : BoundUserInterfaceMessage
{
    public readonly GizmoBoardLayout Layout;

    public GizmoWorkbenchSaveLayoutMessage(GizmoBoardLayout layout)
    {
        Layout = layout;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoWorkbenchSolderMessage : BoundUserInterfaceMessage
{
    public readonly SolderStep Step;
    public readonly string Joint;

    public GizmoWorkbenchSolderMessage(SolderStep step, string joint)
    {
        Step = step;
        Joint = joint;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoJointResultMessage(string joint, float quality) : BoundUserInterfaceMessage
{
    public readonly string Joint = joint;
    public readonly float Quality = quality;
}

[Serializable, NetSerializable]
public enum GizmoWorkbenchEject : byte
{
    Board,
    Iron,
    Parts,
}

[Serializable, NetSerializable]
public sealed class GizmoWorkbenchEjectMessage : BoundUserInterfaceMessage
{
    public readonly GizmoWorkbenchEject What;

    public GizmoWorkbenchEjectMessage(GizmoWorkbenchEject what)
    {
        What = what;
    }
}

[Serializable, NetSerializable]
public sealed class GizmoWorkbenchWipeMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public enum SolderStep : byte
{
    Heat,
    Feed,
    Lift,
    Finish,
}

public static class GizmoSolder
{
    public static float Mass(string key) => key.EndsWith(".+") || key.EndsWith(".-") ? 1.35f : 1f;

    public static float Quality(string key, float heat, float feed)
    {
        var preheat = heat / Mass(key);
        var cold = MathF.Max(0, 0.48f - preheat) * 3;
        var burnt = MathF.Max(0, preheat + feed - 1.4f) * 1.8f;
        var excess = MathF.Max(0, MathF.Abs(feed - 0.38f) - 0.16f) * 4;
        return Math.Clamp(1 - cold - burnt - excess, 0.02f, 1);
    }
}

[Serializable, NetSerializable]
public enum GizmoBenchAction : byte
{
    Begin,
    Edit,
    Repair,
    Remove,
    Recycle,
    Save,
    Load,
    Export,
    Import,
    Preview,
}

[Serializable, NetSerializable]
public sealed class GizmoBenchMessage(GizmoBenchAction action, string key, GizmoBoardLayout? layout = null) : BoundUserInterfaceMessage
{
    public readonly GizmoBenchAction Action = action;
    public readonly string Key = key;
    public readonly GizmoBoardLayout? Layout = layout;
}

[Serializable, NetSerializable]
public sealed class GizmoPreviewMessage(GizmoBoardLayout layout) : BoundUserInterfaceMessage
{
    public readonly GizmoBoardLayout Layout = layout;
}

[Serializable, NetSerializable]
public sealed class GizmoSchematicsMessage(string[] names) : BoundUserInterfaceMessage
{
    public readonly string[] Names = names;
}
