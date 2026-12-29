// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

[Serializable, NetSerializable]
public sealed class GizmoDisassembly(int id, int stage, string[] listing, bool retry)
    : BoundUserInterfaceMessage
{
    public const int Total = 6;
    public readonly int Id = id;
    public readonly int Stage = stage;
    public readonly string[] Listing = listing;
    public readonly bool Retry = retry;
}

[Serializable, NetSerializable]
public sealed class GizmoExamineMemory(int id) : BoundUserInterfaceMessage
{
    public readonly int Id = id;
}

[Serializable, NetSerializable]
public sealed class GizmoMemoryDump(int id, string line) : BoundUserInterfaceMessage
{
    public readonly int Id = id;
    public readonly string Line = line;
}

[Serializable, NetSerializable]
public sealed class GizmoDisassemblyChoice(int id, int register) : BoundUserInterfaceMessage
{
    public readonly int Id = id;
    public readonly int Register = register;
}

public static class GizmoSafety
{
    private static readonly string[] Combat = { "shock", "heat", "flash", "charge", "mount", "trigger", "ammo", "servo", "iff", "safety", "fancharge", "injector" };

    public static bool Restricted(string source)
    {
        for (var i = 0; i < source.Length;)
        {
            var c = source[i++];
            if (c is '#' or '"')
            {
                while (i < source.Length && source[i] != '\n')
                    if (source[i++] == '"' && c == '"')
                        break;
                continue;
            }

            if (!char.IsLetter(c) && c != '_')
                continue;
            var start = i - 1;
            while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                i++;
            var word = source.AsSpan(start, i - start);
            if (word.Equals("fire", StringComparison.OrdinalIgnoreCase) || word.Equals("attack", StringComparison.OrdinalIgnoreCase))
                return true;
            var end = word.Length;
            while (end > 0 && char.IsDigit(word[end - 1]))
                end--;
            if (end == word.Length)
                continue;
            foreach (var prefix in Combat)
                if (word[..end].Equals(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
        }
        return false;
    }
}
