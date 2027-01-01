// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoOs
{
    public static int FileLimit(string source) => source.TrimStart().StartsWith("<screen", StringComparison.Ordinal)
        ? GizmoLayout.Limit : GizmoTerminalComponent.BoardLimit;
    public const int MaxName = 24;
    public const int MaxLog = 24;
    public const int MaxLine = 160;

    public static bool IsMonitorCommand(string line) =>
        line.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            is ["mon", "-t", "rom:04"];

    public static bool ValidName(string name)
    {
        if (name.Length == 0 || name.Length > MaxName)
            return false;
        if (!char.IsLetter(name[0]) || name[0] > 'z')
            return false;
        foreach (var c in name)
        {
            if (c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c == '_')
                continue;
            return false;
        }

        return true;
    }

    public static List<string> Command(GizmoTerminalComponent terminal, List<string> log, string line)
    {
        var output = new List<string>();
        if (line.Length > MaxLine)
            line = line[..MaxLine];
        line = line.Trim().ToLowerInvariant();
        if (line.Length == 0)
            return output;

        if (line == "boot")
        {
            terminal.Booted = true;
            output.Add("Shell ready.");
            return output;
        }

        if (!terminal.Booted)
        {
            output.Add("Still booting.");
            return output;
        }

        var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var verb = parts[0];
        switch (verb)
        {
            case "help":
                output.Add("help  motd  hub  edit  blocks  play  sprites  disk  set");
                output.Add("hub   pins   trace   :hub opens GizmoHUB");
                output.Add("hub   nuggets   learn   git help   cam [number|off]");
                output.Add("help parts   help button1   help throw   help siren   help robots");
                output.Add("help hub   help nuggets   help bench   help multitool   help radio   help errors");
                output.Add("help functions   help functions 2   help editor   help examples   help events   help ui   help game");
                output.Add("editor: :help :hub :make :make game :flash :flashcart :run :q");
                break;
            case "clear":
                log.Clear();
                break;
            case "motd":
                output.Add(Quotes[(int) ((uint) terminal.LoadEpoch % Quotes.Length)]);
                break;
            case "edit":
                output.Add("Vim: :help  i a o  v V  yy dd p u  / n  :hub :game :board :ui :preview :clear :make :step :cmp");
                output.Add("game: :run :pause :sprites :flashcart. board: :flash");
                output.Add("arrays: a = array(n)  a[i]  g = array(r, c)  len rows cols rank  resize(a, n)  resize(g, r, c)");
                break;
            default:
                output.Add("No such command.");
                break;
        }

        return output;
    }

    private static readonly string[] Quotes =
    {
        "Wake up, Neo...",
        "Follow the white rabbit.",
        "Knock, knock, Neo.",
        "More human than human.",
        "Like tears in rain.",
        "Time to die.",
        "Greetings, program.",
        "End of line.",
        "The Grid. A digital frontier.",
        "A problem has been detected.",
    };

    public static string Find(GizmoTerminalComponent terminal, string name)
    {
        foreach (var file in terminal.Files)
        {
            if (file.Name == name)
                return terminal.CombatUnlocked || !GizmoSafety.Restricted(file.Source) ? file.Source : "";
        }

        return "";
    }
}
