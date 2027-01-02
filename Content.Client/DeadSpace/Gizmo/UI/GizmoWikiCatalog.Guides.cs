// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiCatalog
{
    private static string GuideSource(string id) => id switch
    {
        "settings" => """
            const limit = 10
            config number step = 2
            config bool enabled = true
            on start
              result = 0
              if enabled then
                result = min(step, limit)
              end
            end
            """,
        "loops" => """
            on start
              total = 0
              repeat 3
                total = total + 2
              end
              switch total
                case 6
                  result = 1
                else
                  result = 0
              end
            end
            """,
        "statemachine" => """
            state idle
              result = 1
              goto ready
            end
            state ready
              result = 2
            end
            """,
        "waiting" => """
            on start
              result = 0
              after wake 5
            end
            on event wake
              result = 1
            end
            """,
        "procedures" => """
            function average(a, b)
              total = a + b
              return total / 2
            end

            on start
              result = average(10, 20)
            end
            """,
        "scope" => """
            function nextvalue(n)
              total = n + step
              return total
            end

            on start
              step = 2
              total = 10
              result = nextvalue(total)
            end
            """,
        "oop" => """
            struct counter value step end
            function advance(c)
              c.value = c.value + c.step
              return c.value
            end
            on start
              first = counter(0, 2)
              second = counter(10, 5)
              result = advance(first)
            end
            """,
        "records" => """
            struct lampstate lit level end
            on start
              lamp = lampstate(1)
              lamp.level = 75
              alias = lamp
              alias.lit = 0
              result = lamp.lit
            end
            """,
        "states" => """
            enum phase idle ready sent end
            on start
              state = phase.idle
              if state == phase.idle then
                state = phase.ready
              end
            end
            """,
        "callbacks" => """
            function high(n)
              return n > 1
            end

            on start
              scores = filter(set(1, 2, 3), high)
              result = count(scores)
            end
            """,
        "messages" => GizmoWikiSamples.Examples["order"].Source,
        "nuggets" => GizmoWikiSamples.Examples["bonus"].Source,
        "include" => """
            include points
            on start
              result = bonus(5)
            end
            """,
        "versions" => """
            include points v3
            on start
              result = bonus(5)
            end
            """,
        "libraries" => """
            import points
            on start
              result = bonus(5)
            end

            :lib points
            function bonus(n)
              return n * 2
            end
            :endlib
            """,
        "gamekeys" => """
            on start
              sprite player 70 110 hamster
            end
            on tick
              if held left then
                move player -3 0
              end
              if score >= 5 then
                win
              end
            end
            """,
        _ => "",
    };
}
