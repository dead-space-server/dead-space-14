// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Client.DeadSpace.Gizmo.UI;

public readonly record struct GizmoBootShow(string[] Lines, bool Blue);

public static class GizmoBoot
{
    public static readonly GizmoBootShow[] Shows =
    {
        new(new[]
        {
            ".",
            ".",
            ".",
            "follow the white rabbit.",
            "Wake up, Neo...",
            "the Matrix has you.",
            "knock, knock, Neo.",
        }, false),
        new(new[]
        {
            "system failure",
            "operators are standing by",
            "Wake up, Neo.",
            "follow the white rabbit.",
        }, false),
        new(new[]
        {
            "a new life awaits you",
            "in the off-world colonies",
            "the chance to begin again",
            "more human than human",
        }, false),
        new(new[]
        {
            "attack ships on fire off the shoulder of Orion",
            "all those moments will be lost in time",
            "like tears in rain",
            "time to die",
        }, false),
        new(new[]
        {
            "Greetings, program.",
            "The Grid.",
            "A digital frontier.",
            "End of line.",
        }, false),
        new(new[]
        {
            "user: tron",
            "identity disk mounted",
            "deresolution armed",
            "end of line",
        }, false),
        new(new[]
        {
            ":(",
            "",
            "Your terminal ran into a problem and needs to restart.",
            "We're just collecting some error info.",
            "",
            "0% complete",
            "40% complete",
            "100% complete",
            "",
            "follow the white rabbit",
        }, true),
        new(new[]
        {
            "A problem has been detected and Gizmo has been shut down.",
            "",
            "GIZMO_AUTH_NOT_LESS_OR_EQUAL",
            "",
            "If this is the first time you've seen this stop error,",
            "restart your terminal. If this screen appears again,",
            "follow the white rabbit.",
            "",
            "*** STOP: 0x0000007B (0xDEADBEEF, 0xC0FFEE, 0x00000014)",
        }, true),
    };

    public static GizmoBootShow Pick()
    {
        return Shows[Random.Shared.Next(Shows.Length)];
    }
}
