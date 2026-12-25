// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo;

public abstract class GizmoDocument
{
    public string Name = "";
    public string Source = "";
    public abstract bool Game { get; }

    public static GizmoDocument Create(bool game)
    {
        return game ? new GizmoGameDocument() : new GizmoBoardDocument();
    }
}

public sealed class GizmoBoardDocument : GizmoDocument
{
    public override bool Game => false;
}

public sealed class GizmoGameDocument : GizmoDocument
{
    public override bool Game => true;

    public const string Example =
        """
        on start
          sprite player 70 110 hamster
          sprite snack 70 8 apple
        end
        on tick
          if held left then
            move player -3 0
          end
          if held right then
            move player 3 0
          end
          move snack 0 2
          if y(snack) > 150 then
            place snack rand(8, 140) 0
          end
          if hit(player, snack) then
            score 1
            beep
            place snack rand(8, 140) 0
          end
          if score > 4 then
            win
          end
        end
        """;
}
