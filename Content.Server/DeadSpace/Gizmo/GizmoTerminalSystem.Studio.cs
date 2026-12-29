// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Arcade;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTerminalSystem
{
    internal static bool ValidProject(string kind, string source) => GizmoProject.Fits(source) &&
        (kind == "game" || kind == "map" && GizmoArcadeLevel.Editable(source) &&
            !source.Split('\n').Any(line => line.Trim() == ":next"));
}
