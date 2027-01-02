// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Map.Components;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private TimeSpan _nextWallFace;

    private static GizmoValue SetPanelLed(GizmoRuntimeComponent runtime, string value)
    {
        var color = value.ToLowerInvariant() switch
        {
            "auto" => null,
            "0" or "off" => "#212330",
            "1" or "on" or "white" => "#ffffff",
            "red" => "#ff514b",
            "green" => "#62f6ac",
            "blue" => "#69cfff",
            "amber" or "yellow" => "#ffbf49",
            _ => value,
        };
        if (color != null && !GizmoLayout.Hex(color))
            return GizmoValue.Zero;
        runtime.PanelLed = color == null ? null : Color.FromHex(color);
        return GizmoValue.One;
    }

    private (int Width, int Height) ScreenSize(EntityUid uid)
    {
        if (!TryComp<GizmoRuntimeComponent>(uid, out var runtime) ||
            runtime.Layout is not { Mode: "shared", PublicWall: true } layout ||
            layout.Width == 1 && layout.Height == 1 ||
            !TileOf(uid, (uid, runtime)))
            return (1, 1);

        var origin = Transform(uid);
        if (origin.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var map))
            return (1, 1);
        for (var y = 0; y < layout.Height; y++)
        for (var x = 0; x < layout.Width; x++)
        {
            if (x == 0 && y == 0)
                continue;
            var found = false;
            var at = origin.Coordinates.Offset(new Vector2(x, -y));
            foreach (var other in _map.GetAnchoredEntities(grid, map, at))
            {
                if (!HasComp<GizmoPanelComponent>(other) || _itemSlots.GetItemOrNull(other, "gizmo_game") != null ||
                    !TileOf(other, (uid, runtime)) || Controller(other)?.Owner != uid)
                    continue;
                found = true;
                break;
            }
            if (!found)
                return (1, 1);
        }
        return (layout.Width, layout.Height);
    }

    private void PublishFace(EntityUid uid, GizmoPanelComponent panel, GizmoWallFace? face, Color? led = null)
    {
        if (panel.Led == led && (face == null ? panel.Face == null : face.Matches(panel.Face)))
            return;
        panel.Led = led;
        panel.Face = face;
        Dirty(uid, panel);
    }

    private void RefreshWallFaces(TimeSpan now)
    {
        if (now < _nextWallFace)
            return;
        _nextWallFace = now + TimeSpan.FromSeconds(0.3);
        var query = EntityQueryEnumerator<GizmoPanelComponent>();
        while (query.MoveNext(out var uid, out var panel))
        {
            if (!panel.Wall || _matches.ContainsKey(uid))
                continue;
            GizmoWallFace? face = null;
            Color? led = null;
            if (TryComp<GizmoRuntimeComponent>(uid, out var runtime) && runtime.Vm is { } vm &&
                _itemSlots.GetItemOrNull(uid, "gizmo_game") == null && PanelPowered((uid, runtime)))
            {
                led = runtime.PanelLed;
                if (runtime.Layout is { } layout)
                    face = GizmoWallFace.Read(layout, runtime.PanelPage, key =>
                        runtime.Fields.GetValueOrDefault(key) ?? vm.Variables.GetValueOrDefault(key).ToString(),
                        WallCamera((uid, runtime), layout));
                if (face is { Width: > 1 } or { Height: > 1 } && ScreenSize(uid) == (1, 1))
                    face = face with { Width = 1, Height = 1 };
            }
            PublishFace(uid, panel, face, led);
        }
    }
}
