// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Research;

/// <summary>
/// Строит матрицы технологий. Поле отдаётся, только если для него найдено хотя бы одно решение.
/// </summary>
public sealed partial class MatrixGeneratorSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedResearchMosaicSystem _mosaic = default!;

    private const int MaxAttempts = 200;

    /// <summary>Радиус, число узлов и дыр по уровню технологии.</summary>
    private static readonly (int Radius, int Endpoints, int Holes)[] TierDefaults =
    {
        (2, 2, 3),
        (3, 3, 9),
        (3, 4, 8),
        (4, 5, 16),
    };

    public MosaicBoard Generate(TechnologyPrototype tech)
    {
        var defaults = TierDefaults[Math.Clamp(tech.Tier, 1, TierDefaults.Length) - 1];
        var radius = tech.Matrix.Radius ?? defaults.Radius;
        var holes = tech.Matrix.Holes ?? defaults.Holes;
        var count = Math.Max(tech.Matrix.Endpoints ?? defaults.Endpoints, 2);

        // Чем выше уровень технологии, тем сложнее области, которыми добираются недостающие узлы.
        var all = _proto.EnumeratePrototypes<ResearchFieldPrototype>().ToList();
        var extra = all
            .Where(f => _mosaic.GetComplexity(f) < tech.Tier)
            .Select(f => new ProtoId<ResearchFieldPrototype>(f.ID))
            .ToList();
        var related = all.ToDictionary(
            f => new ProtoId<ResearchFieldPrototype>(f.ID),
            f => all.Where(o => _mosaic.AreFieldsRelated(f.ID, o.ID))
                .Select(o => new ProtoId<ResearchFieldPrototype>(o.ID))
                .ToList());

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            // Вторая половина попыток идёт без дыр: такое поле решается почти всегда.
            var board = BuildBoard(tech, radius, count, attempt < MaxAttempts / 2 ? holes : 0, extra);
            if (board != null && HasSolution(board, related))
                return board;
        }

        throw new InvalidOperationException($"Не удалось построить решаемую матрицу для технологии {tech.ID}.");
    }

    private MosaicBoard? BuildBoard(
        TechnologyPrototype tech,
        int radius,
        int count,
        int holes,
        List<ProtoId<ResearchFieldPrototype>> extra)
    {
        var order = MosaicBoard.Hexagon(radius).ToList();
        _random.Shuffle(order);

        var board = new MosaicBoard { Radius = radius };
        var cells = new HashSet<Vector2i>(order);
        foreach (var cell in order)
        {
            if (board.Holes.Count >= holes)
                break;

            cells.Remove(cell);
            if (IsWhole(cells))
                board.Holes.Add(cell);
            else
                cells.Add(cell);
        }

        // Узлы разносятся подальше друг от друга: следующий встаёт в самую далёкую клетку от уже поставленных.
        var free = order.Where(cells.Contains).ToList();
        var picked = new List<Vector2i> { free.MaxBy(c => Distance(c, Vector2i.Zero)) };
        while (picked.Count < count)
        {
            var next = free.MaxBy(c => picked.Min(p => Distance(c, p)));
            // Вплотную стоящие узлы могли бы оказаться решены сразу.
            if (picked.Min(p => Distance(next, p)) < 2)
                return null;

            picked.Add(next);
        }

        _random.Shuffle(picked);
        for (var i = 0; i < picked.Count; i++)
        {
            var field = i < tech.Matrix.Fields.Count ? tech.Matrix.Fields[i] : _random.Pick(extra);
            board.Endpoints.Add(new MosaicEndpoint { Pos = picked[i], Field = field });
        }

        return board;
    }

    private static bool IsWhole(HashSet<Vector2i> cells)
    {
        var start = cells.First();
        var visited = new HashSet<Vector2i> { start };
        var queue = new Queue<Vector2i>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var direction in MosaicBoard.Directions)
            {
                var next = cell + direction;
                if (cells.Contains(next) && visited.Add(next))
                    queue.Enqueue(next);
            }
        }

        return visited.Count == cells.Count;
    }

    private static int Distance(Vector2i a, Vector2i b)
    {
        var d = a - b;
        return Math.Max(Math.Max(Math.Abs(d.X), Math.Abs(d.Y)), Math.Abs(d.X + d.Y));
    }

    /// <summary>
    /// Присоединяет узлы к первому по одному. Перебирает пары «клетка и область», поэтому находит путь,
    /// где каждая следующая область родственна предыдущей.
    /// </summary>
    private bool HasSolution(
        MosaicBoard board,
        Dictionary<ProtoId<ResearchFieldPrototype>, List<ProtoId<ResearchFieldPrototype>>> related)
    {
        var cells = board.GetCells();
        var placed = new Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>>
        {
            [board.Endpoints[0].Pos] = board.Endpoints[0].Field,
        };

        foreach (var endpoint in board.Endpoints)
        {
            cells.Remove(endpoint.Pos);
        }

        foreach (var target in board.Endpoints.Skip(1))
        {
            var from = new Dictionary<(Vector2i Cell, ProtoId<ResearchFieldPrototype> Field), (Vector2i Cell, ProtoId<ResearchFieldPrototype> Field)?>();
            var queue = new Queue<(Vector2i Cell, ProtoId<ResearchFieldPrototype> Field)>();
            foreach (var (cell, field) in placed)
            {
                from[(cell, field)] = null;
                queue.Enqueue((cell, field));
            }

            (Vector2i Cell, ProtoId<ResearchFieldPrototype> Field)? end = null;
            while (end == null && queue.TryDequeue(out var current))
            {
                foreach (var direction in MosaicBoard.Directions)
                {
                    var next = current.Cell + direction;
                    if (next == target.Pos && related[current.Field].Contains(target.Field))
                    {
                        end = current;
                        break;
                    }

                    if (!cells.Contains(next))
                        continue;

                    foreach (var field in related[current.Field])
                    {
                        if (from.TryAdd((next, field), current))
                            queue.Enqueue((next, field));
                    }
                }
            }

            if (end == null)
                return false;

            placed[target.Pos] = target.Field;
            for (var step = end; step != null; step = from[step.Value])
            {
                // Уже стоящая клетка: дошли до начала пути.
                if (from[step.Value] == null)
                    break;

                // Путь прошёл по одной клетке дважды с разными областями, в игре так поставить нельзя.
                if (!cells.Remove(step.Value.Cell))
                    return false;

                placed[step.Value.Cell] = step.Value.Field;
            }
        }

        return true;
    }
}
