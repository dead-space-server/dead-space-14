// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Terminal = Robust.Shared.GameObjects.Entity<Content.Shared.DeadSpace.Gizmo.Components.GizmoTerminalComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTerminalSystem
{
    private void CopyProgram(Terminal ent, EntityUid user, bool backup, List<string> log)
    {
        if (Board(ent) is not { } board || board.Comp.Stage != GizmoBoardStage.Soldered ||
            _itemSlots.GetItemOrNull(ent, ent.Comp.DiskSlot) is not { } disk || !TryComp<GizmoDiskComponent>(disk, out var data))
        {
            Push(log, "Insert a soldered board and a data disk.");
            return;
        }

        if (backup)
        {
            var b = board.Comp;
            if (b.Source.Length == 0 || b.Source.Length > ent.Comp.MaxSource || b.Blocks.Length > ent.Comp.MaxBlocks ||
                !Hacked(ent) && (b.Harmful || GizmoSafety.Restricted(b.Source)))
            {
                Push(log, "No readable board program.");
                return;
            }

            data.ProgramName = "board";
            data.ProgramGame = false;
            data.ProgramSource = b.Source;
            data.ProgramBlocks = b.Blocks;
            Push(log, "Board program saved to disk.");
            return;
        }

        if (data.ProgramGame || data.ProgramSource.Length == 0 || data.ProgramSource.Length > ent.Comp.MaxSource ||
            data.ProgramBlocks.Length > ent.Comp.MaxBlocks)
        {
            Push(log, "No board program on disk.");
            return;
        }

        var blocks = data.ProgramBlocks;
        if (blocks.Length != 0 && GizmoBlocks.Generate(GizmoBlocks.Deserialize(blocks)) != data.ProgramSource)
            blocks = "";
        var ok = FlashBoard(ent, user, blocks.Length == 0 ? data.ProgramSource : "", blocks);
        Push(log, ok ? "Program restored." : "Restore failed. Check wiring and safety.");
    }
}
