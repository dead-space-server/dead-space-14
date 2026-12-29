// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoSiren
{
    public static string? Profile(string? prototype) => prototype switch
    {
        "GizmoRobot" => "robot",
        "GizmoRobotMedic" => "medic",
        "GizmoDrone" => "drone",
        "GizmoDroneManta" => "manta",
        "GizmoDroneOrb" => "orb",
        "GizmoRobotSpider" => "spider",
        "GizmoRobotWalker" => "walker",
        "GizmoRobotWheel" => "wheel",
        "GizmoCaseGate" => "gate",
        "GizmoCaseCart" => "cart",
        "GizmoCaseAlarm" => "alarm",
        _ => null,
    };
}
