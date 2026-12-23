// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoDisassemblyShell
{
    private GizmoDisassembly? _current;
    public string? Memory { get; private set; }
    public bool Active => _current != null;
    public bool Waiting { get; private set; }
    public string Prompt => Waiting ? "gz4:...> " : Active ? "gz4:R0> " : "op@gizmo:~$ ";

    public void Begin(GizmoDisassembly puzzle)
    {
        _current = puzzle;
        Memory = null;
        Waiting = false;
    }

    public void Leave()
    {
        _current = null;
        Memory = null;
        Waiting = false;
    }

    public GizmoDisassemblyChoice? Submit(string text)
    {
        if (_current == null || Waiting)
            return null;

        var line = text.Trim();
        if (line.Equals("q", StringComparison.OrdinalIgnoreCase))
        {
            Leave();
            return null;
        }

        if (Memory == null || line.Length != 1)
            return null;
        var digit = "0123456789ABCDEF".IndexOf(char.ToUpperInvariant(line[0]));
        if (digit < 0)
            return null;

        Waiting = true;
        return new GizmoDisassemblyChoice(_current.Id, digit);
    }

    public GizmoExamineMemory? Examine()
    {
        if (_current == null || Waiting || Memory != null)
            return null;

        Waiting = true;
        return new GizmoExamineMemory(_current.Id);
    }

    public bool Receive(GizmoMemoryDump dump)
    {
        if (_current?.Id != dump.Id || !Waiting || Memory != null)
            return false;

        Waiting = false;
        Memory = dump.Line;
        return true;
    }

    public IEnumerable<string> Listing() => _current?.Listing ?? Array.Empty<string>();
}
