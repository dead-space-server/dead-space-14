// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Gizmo;

public sealed class GizmoSolderPlan
{
    public readonly GizmoBoardLayout Layout;
    public readonly Dictionary<string, byte> Sides = new();
    public readonly Dictionary<(int X, int Y, byte Side), string> Pads = new();

    public GizmoSolderPlan(GizmoBoardLayout layout, IPrototypeManager prototypes)
    {
        Layout = layout;
        var traces = new HashSet<(int X, int Y, byte Side)>();
        foreach (var trace in layout.Traces)
        {
            traces.Add((trace.AX, trace.AY, trace.Layer));
            traces.Add((trace.BX, trace.BY, trace.Layer));
        }

        foreach (var part in layout.Parts)
        {
            if (!prototypes.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                continue;
            foreach (var pin in proto.Pins)
            {
                var (x, y) = part.PinPosition(proto, pin);
                var key = GizmoNetlist.JointKey(part, pin);
                var bottom = traces.Contains((x, y, 1));
                if (!bottom || traces.Contains((x, y, 0)))
                {
                    Pads[(x, y, 0)] = key;
                    Sides[key] = 0;
                }
                if (!bottom)
                    continue;
                var back = Back(key);
                Pads[(x, y, 1)] = back;
                Sides[back] = 1;
            }
        }
    }

    public static string Back(string key) => "B:" + key;
}
