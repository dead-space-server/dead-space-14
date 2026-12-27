// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Surgery;

public enum NeuroTool : byte
{
    Electrode, Forceps, Probe, Pulse, Seal, Drain, Repair,
    Clip, Disconnect, Tester, Debugger, Iron, Chip,
}

public static class NeuroTools
{
    private static readonly ProtoId<TagPrototype> Cutter = "Wirecutter";
    private static readonly ProtoId<GizmoPartPrototype> Processor = "Processor";

    public static NeuroTool? Identify(IEntityManager entities, TagSystem tags, EntityUid item)
    {
        if (entities.TryGetComponent<SurgeryOmnitoolComponent>(item, out var gloves))
            return gloves.Enabled && gloves.BrainField ? gloves.Neural : null;
        if (entities.TryGetComponent<NeuroToolComponent>(item, out var neuro))
            return neuro.Tool;
        if (entities.HasComponent<GizmoSolderingIronComponent>(item))
            return NeuroTool.Iron;
        if (entities.TryGetComponent<GizmoPartComponent>(item, out var part) && part.Part == Processor)
            return NeuroTool.Chip;
        if (entities.TryGetComponent<SurgeryToolComponent>(item, out var tool) && tool.Probe)
            return NeuroTool.Tester;
        return tags.HasTag(item, Cutter) ? NeuroTool.Disconnect : null;
    }

    public static bool Fits(NeuroTool tool, BrainShape shape)
    {
        var circuit = tool is NeuroTool.Clip or NeuroTool.Disconnect or NeuroTool.Tester
            or NeuroTool.Debugger or NeuroTool.Iron or NeuroTool.Chip;
        return circuit == (shape == BrainShape.Processor);
    }

    public static bool CanUse(IEntityManager entities, TagSystem tags, EntityUid item, BrainShape shape)
        => Identify(entities, tags, item) is { } tool && Fits(tool, shape);
}

[RegisterComponent, NetworkedComponent]
public sealed partial class NeuroToolComponent : Component
{
    [DataField(required: true)] public NeuroTool Tool;
}

[RegisterComponent]
public sealed partial class SurgeryNeuroGelComponent : Component
{
    [DataField(required: true)] public int Uses;
}

[Serializable, NetSerializable]
public sealed class NeuroContactMessage : EntityEventArgs
{
    public NetEntity Patient;
    public NetEntity Tool;
    public NeuroTool Mode;
    public SolderStep? Solder;
    public SurgeryStage Stage;
    public BrainPoint Point;
    public NeuroMotion Motion;
    public Vector2 Offset;
}

[Serializable, NetSerializable]
public enum NeuroMotion : byte
{
    Touch, Start, Pass, Release,
}

public sealed class NeuroStroke(NeuroTool mode, BrainPoint point)
{
    public readonly NeuroTool Mode = mode;
    public readonly BrainPoint Point = point;
    public int Passed { get; private set; }
    public const float Radius = 12f;
    public const float Timeout = 5f;

    public static bool Required(NeuroTool mode, bool shorted = false)
        => mode is NeuroTool.Pulse or NeuroTool.Seal or NeuroTool.Drain
            or NeuroTool.Repair or NeuroTool.Debugger or NeuroTool.Iron or NeuroTool.Chip
            || mode == NeuroTool.Tester && shorted;

    public int Steps => Mode switch
    {
        NeuroTool.Drain or NeuroTool.Chip => 3,
        NeuroTool.Repair or NeuroTool.Debugger => 4,
        _ => 0,
    };

    public (float Min, float Max) Window => Mode switch
    {
        NeuroTool.Seal => (0.65f, 1.15f),
        NeuroTool.Iron => (1.25f, 1.85f),
        _ => (0.95f, 1.4f),
    };

    public Vector2 Target(int step)
    {
        var offset = Mode switch
        {
            NeuroTool.Drain => new Vector2(step * 18, step == 2 ? 10 : 0),
            NeuroTool.Chip => new Vector2(step > 1 ? 24 : 0, step == 3 ? 0 : 24),
            NeuroTool.Repair => new Vector2(step * 15, step % 2 == 0 ? 0 : 16),
            NeuroTool.Debugger => new Vector2(step >= 3 ? 48 : 24, step is 2 or 3 ? 22 : 0),
            _ => Vector2.Zero,
        };
        return new Vector2(Point.X < 128 ? offset.X : -offset.X, Point.Y < 128 ? offset.Y : -offset.Y);
    }

    private static bool Within(Vector2 offset, Vector2 target)
        => Vector2.DistanceSquared(offset, target) <= Radius * Radius;

    public bool Pass(Vector2 offset)
    {
        if (Passed == Steps || !Within(offset, Target(Passed + 1)))
            return false;
        Passed++;
        return true;
    }

    public bool OnPath(Vector2 offset)
    {
        var from = Passed == 0 ? Vector2.Zero : Target(Passed);
        if (Passed == Steps)
            return Within(offset, from);
        var delta = Target(Passed + 1) - from;
        var t = Math.Clamp(Vector2.Dot(offset - from, delta) / delta.LengthSquared(), 0f, 1f);
        return Within(offset, from + t * delta);
    }

    public bool Finish(Vector2 offset, float seconds)
        => Passed == Steps && OnPath(offset) && (Steps > 0
            ? seconds is >= 0.18f and <= Timeout
            : seconds >= Window.Min && seconds <= Window.Max);
}

public static class OperatingPosition
{
    public static bool Seated(IEntityManager entities, EntityUid patient)
    {
        return entities.TryGetComponent<BuckleComponent>(patient, out var buckle)
            && buckle.BuckledTo is { } table
            && entities.TryGetComponent<SurgeryXrayTableComponent>(table, out var surface)
            && surface.Raised;
    }

    public static bool Allowed(IEntityManager entities, EntityUid patient, LimbZone zone)
        => zone == LimbZone.Head || !Seated(entities, patient);
}
