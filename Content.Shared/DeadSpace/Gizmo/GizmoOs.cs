// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoOs
{
    public const int Variants = 10;

    public const bool LockEnabled = false;
    public const int MaxFiles = 8;
    public const int MaxName = 24;
    public const int MaxLog = 24;
    public const int MaxLine = 160;

    private static readonly (int A, int B, int C, int Target, int Which)[] Puzzles =
    {
        (1, 4, 6, 15, 1),
        (8, 3, 2, 10, 0),
        (0, 5, 5, 12, 2),
        (6, 6, 6, 12, 1),
        (9, 1, 1, 8, 0),
        (2, 2, 8, 15, 2),
        (4, 0, 4, 6, 1),
        (3, 3, 3, 12, 0),
        (7, 2, 2, 14, 2),
        (5, 5, 1, 13, 1),
    };

    private static readonly string[] Words =
    {
        "thermal", "latch", "vent", "seal", "probe", "prime", "commit", "coil", "bus", "lamp",
    };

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
            Seed(terminal);
            output.Add("Shell ready.");
            return output;
        }

        if (!terminal.Booted)
        {
            output.Add("Still booting.");
            return output;
        }

        Seed(terminal);
        if (!terminal.OsUnlocked && line == SealWord(terminal))
        {
            if (Sum(terminal) != Target(terminal))
            {
                output.Add("The sum is still " + Sum(terminal) + ". It needs " + Target(terminal) + ".");
                return output;
            }

            terminal.OsUnlocked = true;
            output.Add("Access open. edit starts the editor.");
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
                output.Add("editor: :w :e :make :make game :flash :flashcart :run :q");
                break;
            case "clear":
                log.Clear();
                break;
            case "motd":
                output.Add(Quote(terminal));
                break;
            case "dials":
                output.Add(Status(terminal));
                break;
            case "table":
                Table(terminal, output);
                break;
            case "up":
                Turn(terminal, arg, 1, output);
                break;
            case "down":
                Turn(terminal, arg, -1, output);
                break;
            case "ls":
                output.Add(terminal.Files.Count == 0
                    ? "No files."
                    : string.Join("  ", terminal.Files.ConvertAll(file => file.Name + (file.Game ? " game" : " board"))));
                break;
            case "edit":
                output.Add(terminal.OsUnlocked
                    ? "Editor open. :game :board. i v y p. :w :clear :make :step :cmp"
                    : "Editor locked.");
                if (terminal.OsUnlocked)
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

    private static void Seed(GizmoTerminalComponent terminal)
    {
        if (terminal.PuzzleSeeded)
            return;
        var puzzle = Puzzles[Index(terminal)];
        terminal.Dial0 = puzzle.A;
        terminal.Dial1 = puzzle.B;
        terminal.Dial2 = puzzle.C;
        terminal.LastDial = 0;
        terminal.PuzzleSeeded = true;
    }

    private static void Turn(GizmoTerminalComponent terminal, string arg, int step, List<string> output)
    {
        if (arg is not ("1" or "2" or "3"))
        {
            output.Add("Name a dial: 1, 2, or 3.");
            return;
        }

        var index = arg[0] - '0';
        if (terminal.LastDial == index)
        {
            output.Add("That dial is stiff. Move a different one.");
            return;
        }

        var value = Dial(terminal, index) + step;
        if (value is < 0 or > 9)
        {
            output.Add("The dial hits the stop.");
            return;
        }

        SetDial(terminal, index, value);
        terminal.LastDial = index;
        output.Add(Status(terminal));
        if (Sum(terminal) == Target(terminal))
            output.Add("Sum is right. Name dial " + (Which(terminal) + 1) + ".");
    }

    private static void Table(GizmoTerminalComponent terminal, List<string> output)
    {
        var shift = Index(terminal);
        for (var digit = 0; digit < Words.Length; digit++)
            output.Add(digit + " " + Words[(digit + shift) % Words.Length]);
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

    private static string Quote(GizmoTerminalComponent terminal)
    {
        return Quotes[Index(terminal) % Quotes.Length];
    }

    private static string Status(GizmoTerminalComponent terminal)
    {
        return "dials " + terminal.Dial0 + " " + terminal.Dial1 + " " + terminal.Dial2
               + "  sum " + Sum(terminal) + "  need " + Target(terminal);
    }

    private static string SealWord(GizmoTerminalComponent terminal)
    {
        return Words[(Dial(terminal, Which(terminal) + 1) + Index(terminal)) % Words.Length];
    }

    private static int Sum(GizmoTerminalComponent terminal)
    {
        return terminal.Dial0 + terminal.Dial1 + terminal.Dial2;
    }

    private static int Target(GizmoTerminalComponent terminal)
    {
        return Puzzles[Index(terminal)].Target;
    }

    private static int Which(GizmoTerminalComponent terminal)
    {
        return Puzzles[Index(terminal)].Which;
    }

    private static int Index(GizmoTerminalComponent terminal)
    {
        return Math.Clamp(terminal.HackVariant, 0, Puzzles.Length - 1);
    }

    private static int Dial(GizmoTerminalComponent terminal, int index)
    {
        return index switch
        {
            1 => terminal.Dial0,
            2 => terminal.Dial1,
            _ => terminal.Dial2,
        };
    }

    private static void SetDial(GizmoTerminalComponent terminal, int index, int value)
    {
        switch (index)
        {
            case 1:
                terminal.Dial0 = value;
                break;
            case 2:
                terminal.Dial1 = value;
                break;
            default:
                terminal.Dial2 = value;
                break;
        }
    }

    public static bool Save(GizmoTerminalComponent terminal, string name, string source, List<string> output, bool game = false)
    {
        name = name.Trim().ToLowerInvariant();
        if (!terminal.OsUnlocked)
        {
            output.Add("Editor locked.");
            return false;
        }

        if (!ValidName(name) || source.Length > GizmoGameCartridgeComponent.MaxSource || !Clean(source))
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
            output.Add("Saved " + name + (game ? " game." : " board."));
            return true;
        }

        if (terminal.Files.Count >= MaxFiles)
        {
            output.Add("Eight files is the limit.");
            return false;
        }

        terminal.Files.Add(new GizmoOsFile { Name = name, Source = source, Game = game });
        output.Add("Saved " + name + (game ? " game." : " board."));
        return true;
    }

    private static void Load(GizmoTerminalComponent terminal, string name, List<string> output)
    {
        name = name.Trim().ToLowerInvariant();
        foreach (var file in terminal.Files)
        {
            if (file.Name != name)
                continue;
            terminal.LoadEpoch++;
            terminal.LoadedName = name;
            terminal.LoadedGame = file.Game;
            output.Add("Loaded " + name + (file.Game ? " game." : " board."));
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
                return file.Source;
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
