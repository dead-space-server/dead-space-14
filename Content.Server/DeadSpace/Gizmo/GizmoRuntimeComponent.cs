// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent]
public sealed partial class GizmoRuntimeComponent : Component
{
    public EntityUid Board;
    public GizmoNetlist Net = default!;
    public GizmoInterpreter? Vm;
    public bool Unlocked;

    public readonly Dictionary<string, int> Parts = new();
    public readonly Dictionary<string, double> Inputs = new();
    public readonly Dictionary<string, TimeSpan> Timers = new();
    public readonly Dictionary<string, TimeSpan> Cooldowns = new();

    public TimeSpan Started;
    public TimeSpan NextTick;
    public TimeSpan NextSense;
    public TimeSpan NextDrive;
    public TimeSpan NextSpeak;
    public int Faults;

    public readonly Dictionary<string, double> Frequencies = new();
    public readonly Dictionary<string, string> Clips = new();
    public EntityUid? Target;
    public TimeSpan NextSend;
    public string Typed = "";

    public GizmoDriveMode Drive = GizmoDriveMode.Stop;
    public EntityUid? Operator;
    public EntityCoordinates Home;
    public string Motor = "";
}
