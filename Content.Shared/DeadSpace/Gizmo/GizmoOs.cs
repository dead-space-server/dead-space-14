// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoOs
{
    public const int MaxFiles = 8;
    public static int FileLimit(string source) => source.TrimStart().StartsWith("<screen", StringComparison.Ordinal)
        ? GizmoLayout.Limit : GizmoGameCartridgeComponent.MaxSource;
    public const int MaxName = 24;
    public const int MaxLog = 24;
    public const int MaxLine = 160;

    private static string FileKind(string source, bool game) =>
        game ? " game." : FileLimit(source) == GizmoLayout.Limit ? " ui." : " board.";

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
        var arg = parts.Length > 1 ? parts[1] : "";
        switch (verb)
        {
            case "help":
                output.Add("help  motd  ls  edit  blocks  play  disk  set");
                output.Add("load name   rm name   pins   trace   put name   get");
                output.Add("backup   restore   cam [number|off]");
                output.Add("help parts   help button1   help throw   help siren   help robots");
                output.Add("help save   help bench   help multitool   help radio   help errors");
                output.Add("help functions   help functions 2   help editor   help examples   help events   help ui   help game");
                output.Add("editor: :help :w :wq :e :make :make game :flash :flashcart :run :q");
                break;
            case "clear":
                log.Clear();
                break;
            case "motd":
                output.Add(Quotes[(int) ((uint) terminal.LoadEpoch % Quotes.Length)]);
                break;
            case "ls":
                var names = terminal.Files.ConvertAll(file => file.Name + FileKind(file.Source, file.Game).TrimEnd('.'));
                var listing = string.Join("  ", names);
                if (listing.Length > MaxLine)
                    output.AddRange(names);
                else
                    output.Add(listing.Length == 0 ? "No files." : listing);
                break;
            case "edit":
                output.Add("Vim: :help  i a o  v V  yy dd p u  / n  :w :wq :e :game :board :ui :preview :clear :make :step :cmp");
                output.Add("game: :run :pause :sprites :flashcart. board: :flash");
                output.Add("arrays: a = array(n)  a[i]  g = array(r, c)  len rows cols rank  resize(a, n)  resize(g, r, c)");
                break;
            case "load":
                Load(terminal, arg, output);
                break;
            case "rm":
                Remove(terminal, arg, output);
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

    public static bool Save(GizmoTerminalComponent terminal, string name, string source, List<string> output, bool game = false)
    {
        name = name.Trim().ToLowerInvariant();
        if (!terminal.CombatUnlocked && GizmoSafety.Restricted(source))
        {
            output.Add("Safety interlock.");
            return false;
        }

        if (!ValidName(name) || source.Length > FileLimit(source) || !Clean(source))
        {
            output.Add("Name or text rejected.");
            return false;
        }

        foreach (var file in terminal.Files)
        {
            if (file.Name != name)
                continue;
            file.Source = source;
            file.Game = game;
            output.Add("Saved " + name + FileKind(source, game));
            return true;
        }

        if (terminal.Files.Count >= MaxFiles)
        {
            output.Add("Eight files is the limit.");
            return false;
        }

        terminal.Files.Add(new GizmoOsFile { Name = name, Source = source, Game = game });
        output.Add("Saved " + name + FileKind(source, game));
        return true;
    }

    private static void Load(GizmoTerminalComponent terminal, string name, List<string> output)
    {
        name = name.Trim().ToLowerInvariant();
        foreach (var file in terminal.Files)
        {
            if (file.Name != name)
                continue;
            if (!terminal.CombatUnlocked && GizmoSafety.Restricted(file.Source))
            {
                output.Add("Safety interlock.");
                return;
            }
            terminal.LoadEpoch++;
            terminal.LoadedName = name;
            terminal.LoadedGame = file.Game;
            output.Add("Loaded " + name + FileKind(file.Source, file.Game));
            return;
        }

        output.Add("No file " + name + ".");
    }

    private static void Remove(GizmoTerminalComponent terminal, string name, List<string> output)
    {
        name = name.Trim().ToLowerInvariant();
        for (var i = 0; i < terminal.Files.Count; i++)
        {
            if (terminal.Files[i].Name != name)
                continue;
            terminal.Files.RemoveAt(i);
            output.Add("Removed " + name + ".");
            return;
        }

        output.Add("No file " + name + ".");
    }

    public static string Find(GizmoTerminalComponent terminal, string name)
    {
        foreach (var file in terminal.Files)
        {
            if (file.Name == name)
                return terminal.CombatUnlocked || !GizmoSafety.Restricted(file.Source) ? file.Source : "";
        }

        return "";
    }

    private static bool Clean(string source)
    {
        foreach (var c in source)
        {
            if (c is '\n' or '\r' or '\t')
                continue;
            if (c < ' ')
                return false;
        }

        return true;
    }
}
