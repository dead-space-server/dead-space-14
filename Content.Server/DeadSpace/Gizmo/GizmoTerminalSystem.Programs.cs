// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoTerminalSystem
{
    internal GizmoHubContent? Snapshot(Entity<GizmoTerminalComponent> terminal)
    {
        if (Board(terminal) is not { } inserted)
            return null;
        var board = inserted.Comp;
        if (board.Stage != GizmoBoardStage.Soldered || !GizmoHubSystem.Design(board.Layout, _proto) ||
            board.Source.Length > GizmoTerminalComponent.BoardLimit || board.Interface.Length > GizmoLayout.Limit ||
            board.Blocks.Length > GizmoTerminalComponent.MaxBlockText ||
            !terminal.Comp.CombatUnlocked && (board.Harmful || GizmoSafety.Restricted(board.Source) ||
                board.Layout.Parts.Any(p => _proto.Index<GizmoPartPrototype>(p.Part).Harmful)))
            return null;
        return new GizmoHubContent
        {
            Layout = board.Layout.Clone(),
            Text = board.Source,
            Panel = board.Interface,
            Blocks = board.Blocks,
        };
    }
}
