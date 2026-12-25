// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Gizmo;

internal sealed class GizmoTraceSession
{
    private static readonly int[] Lengths = { 3, 4, 6, 8, 10, 12 };
    private static readonly string[] Opcodes =
    {
        "MOV", "ADD", "SUB", "JGE", "ADD", "SUB", "ADD", "JGE", "SUB", "ADD", "SUB",
    };

    public readonly GizmoDisassembly Puzzle;
    public readonly int Result;
    public readonly TimeSpan ReadyAt;
    private readonly GizmoMemoryDump _dump;
    private bool _examined;
    private bool _submitted;

    public static GizmoTraceSession Create(int id, int stage, bool retry, TimeSpan issued, IRobustRandom random)
    {
        var memory = new byte[8];
        for (var i = 0; i < memory.Length; i++)
            memory[i] = (byte) random.Next(16);

        var operands = new byte[Lengths[stage] - 1];
        operands[0] = (byte) random.Next(memory.Length);
        for (var i = 1; i < operands.Length; i++)
            operands[i] = (byte) (Opcodes[i] == "JGE" ? random.Next(4, 13) : random.Next(1, 10));

        return new GizmoTraceSession(id, stage, operands, memory, retry, issued);
    }

    internal GizmoTraceSession(int id, int stage, byte[] operands, byte[] memory, bool retry, TimeSpan issued)
    {
        var listing = new string[Lengths[stage]];
        var address = operands[0];
        listing[0] = $"00    MOV     R0, [{address:X2}]";
        var value = (int) memory[address];
        var skip = false;
        for (var pc = 1; pc < listing.Length - 1; pc++)
        {
            var op = Opcodes[pc];
            var operand = operands[pc];
            var jump = op == "JGE" ? $", {pc + 2:X2}" : "";
            listing[pc] = $"{pc:X2}    {op}     R0, {operand:X}{jump}";
            if (skip)
            {
                skip = false;
                continue;
            }

            switch (op)
            {
                case "ADD":
                    value = (value + operand) & 15;
                    break;
                case "SUB":
                    value = (value - operand) & 15;
                    break;
                case "JGE":
                    skip = value >= operand;
                    break;
            }
        }

        listing[^1] = $"{listing.Length - 1:X2}    OUT     R0";
        Puzzle = new GizmoDisassembly(id, stage, listing, retry);
        Result = value;
        ReadyAt = issued + TimeSpan.FromMilliseconds(500);
        _dump = new GizmoMemoryDump(id, "00:  " + string.Join("  ", Array.ConvertAll(memory, b => b.ToString("X"))));
    }

    public GizmoMemoryDump? Examine(int id)
    {
        if (_submitted || id != Puzzle.Id)
            return null;

        _examined = true;
        return _dump;
    }

    public bool Accept(GizmoDisassemblyChoice choice)
    {
        if (!_examined || _submitted || choice.Id != Puzzle.Id || choice.Register is < 0 or > 15)
            return false;

        _submitted = true;
        return true;
    }
}
