// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoHubWindow
{
    internal static GizmoBoardLayout Flashlight() => LessonCircuit("flashlight", []);

    private static GizmoBoardLayout LessonCircuit(string key, IReadOnlyList<GizmoTerminalPartInfo> parts)
    {
        var board = new GizmoBoardLayout();

        void Place(Role role, string name, int x, int y)
        {
            var installed = parts.FirstOrDefault(p => p.Linked && p.Role == role);
            if (role == Role.Speaker && installed == null)
                installed = parts.FirstOrDefault(p => p.Linked && p.Role == Role.SpeechSynthesizer);
            if (installed?.Name is { Length: > 0 })
                (role, name) = (installed.Role, installed.Name);
            board.Parts.Add(new(role.ToString(), name, x, y));
        }

        void Track(byte layer, params (int X, int Y)[] points)
        {
            var (x, y) = points[0];
            foreach (var (endX, endY) in points.AsSpan(1))
            {
                while (x != endX || y != endY)
                {
                    var nextX = x + Math.Sign(endX - x);
                    var nextY = y + Math.Sign(endY - y);
                    board.Traces.Add(new GizmoTrace(layer, x, y, nextX, nextY));
                    (x, y) = (nextX, nextY);
                }
            }
        }

        if (key == "flashlight")
        {
            Place(Role.Battery, "bat1", 2, 1);
            Place(Role.Processor, "cpu1", 2, 3);
            Place(Role.Light, "light1", 8, 4);
            Place(Role.Button, "button1", 8, 7);
            Track(0, (2, 3), (2, 0), (11, 0), (11, 6), (8, 6), (8, 7));
            Track(0, (9, 6), (9, 4));
            Track(0, (3, 1), (10, 1), (10, 4));
            Track(0, (4, 1), (4, 3));
            Track(0, (4, 4), (8, 4));
            Track(0, (4, 5), (5, 5), (5, 9), (9, 9), (9, 8));
            return board;
        }

        Place(Role.Battery, "bat1", 6, 1);
        Place(Role.Processor, "cpu1", 6, 4);
        Track(0, (6, 1), (6, 4));
        Track(0, (1, 3), (11, 3), (11, 4));
        Track(0, (1, 3), (1, 5));
        Track(1, (7, 1), (7, 2), (8, 2), (8, 4));
        if (key == "guard")
        {
            Place(Role.Sensor, "sensor1", 1, 5);
            Track(1, (7, 2), (2, 2), (2, 5));
            Track(0, (3, 5), (6, 5));
        }
        else
        {
            Place(Role.Button, "button1", 1, 5);
            Track(0, (2, 6), (6, 6));
        }

        switch (key)
        {
            case "alarm" or "guard":
                Place(Role.Display, "display1", 11, 4);
                Place(Role.Speaker, "speaker1", 5, 9);
                Track(0, (1, 3), (0, 3), (0, 9), (5, 9));
                Track(1, (8, 2), (14, 2), (14, 4));
                Track(1, (4, 2), (4, 10), (5, 10));
                if (key == "alarm")
                    Track(1, (4, 2), (7, 2));
                Track(0, (8, 5), (11, 5));
                Track(0, (7, 6), (7, 10), (6, 10));
                break;
            case "companion":
                Place(Role.Motor, "motor1", 11, 4);
                Track(1, (8, 2), (13, 2), (13, 4));
                Track(0, (8, 6), (12, 6), (12, 5));
                break;
            case "beacon":
                var siren = parts.FirstOrDefault(p => p.Linked && p.Part == "Siren");
                board.Parts.Add(new("Siren", siren?.Name ?? "siren1", 11, 4));
                Track(1, (8, 2), (12, 2), (12, 4));
                Track(0, (8, 5), (13, 5), (13, 4));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(key));
        }
        return board;
    }
}
