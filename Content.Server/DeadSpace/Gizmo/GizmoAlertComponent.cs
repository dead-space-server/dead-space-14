// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Database;

namespace Content.Server.DeadSpace.Gizmo;

public enum GizmoAlert
{
    Firmware,
    Assembly,
    Activation,
    Attack,
    Reload,
}

[RegisterComponent]
public sealed partial class GizmoAlertComponent : Component
{
    private readonly Dictionary<GizmoAlert, (EntityUid? Actor, string Detail, TimeSpan Until)> _last = new();

    public LogImpact Impact(GizmoAlert kind, EntityUid? actor, string detail, TimeSpan now)
    {
        if (_last.TryGetValue(kind, out var previous) && previous.Actor == actor &&
            previous.Detail == detail && now < previous.Until)
            return LogImpact.Medium;

        _last[kind] = (actor, detail, now + TimeSpan.FromMinutes(1));
        return kind == GizmoAlert.Reload ? LogImpact.High : LogImpact.Extreme;
    }
}
