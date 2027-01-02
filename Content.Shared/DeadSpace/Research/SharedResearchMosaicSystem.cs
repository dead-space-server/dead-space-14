// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Research;

public sealed partial class SharedResearchMosaicSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;

    /// <summary>Сколько очков старой системы приходится на одну единицу данных.</summary>
    public const int PointsPerData = 100;

    /// <summary>Доля данных, которую дают артефакты. Без неё один артефакт приносил вчетверо больше изученной аномалии.</summary>
    private const float ArtifactDataScale = 0.25f;

    /// <summary>Во сколько раз стоимость технологии больше стоимости одной клетки её матрицы.</summary>
    private const int CostPerCellData = 2000;

    public bool AreFieldsRelated(ProtoId<ResearchFieldPrototype> a, ProtoId<ResearchFieldPrototype> b)
    {
        if (a == b)
            return false;

        var pa = _proto.Index(a);
        var pb = _proto.Index(b);
        return pa.Components.Contains(b) || pb.Components.Contains(a);
    }

    /// <summary>Сколько данных расходует одна клетка матрицы этой технологии.</summary>
    public int GetCellCost(TechnologyPrototype tech)
    {
        return Math.Max(1, (int) MathF.Ceiling(tech.Cost / (float) CostPerCellData));
    }

    /// <summary>0 у фундаментальных областей, 1 у производных, 2 у комплексных.</summary>
    public int GetComplexity(ResearchFieldPrototype field)
    {
        if (field.IsBase)
            return 0;

        foreach (var component in field.Components)
        {
            if (!_proto.Index(component).IsBase)
                return 2;
        }

        return 1;
    }

    /// <summary>Данные, которые даёт узел артефакта. Общий расчёт для сервера и окна консоли анализа.</summary>
    public Dictionary<ProtoId<ResearchFieldPrototype>, int> SplitArtifactPoints(
        Dictionary<ProtoId<ResearchFieldPrototype>, float> weights,
        float points)
    {
        return SplitPoints(weights, points * ArtifactDataScale);
    }

    /// <summary>Переводит очки в данные и делит их между областями по весам.</summary>
    public Dictionary<ProtoId<ResearchFieldPrototype>, int> SplitPoints(
        Dictionary<ProtoId<ResearchFieldPrototype>, float> weights,
        float points)
    {
        var result = new Dictionary<ProtoId<ResearchFieldPrototype>, int>();
        var total = 0f;
        foreach (var weight in weights.Values)
        {
            total += weight;
        }

        if (total <= 0f)
            return result;

        foreach (var (field, weight) in weights)
        {
            var amount = (int) MathF.Round(points / PointsPerData * weight / total);
            if (amount > 0)
                result[field] = amount;
        }

        return result;
    }

    /// <summary>
    /// Клетки, до которых от первого начального узла можно дойти по родственным областям.
    /// Матрица решена, если среди них есть все начальные узлы.
    /// </summary>
    public HashSet<Vector2i> GetConnected(MosaicBoard board, Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>> placed)
    {
        var visited = new HashSet<Vector2i>();
        if (board.Endpoints.Count == 0)
            return visited;

        var queue = new Queue<Vector2i>();
        visited.Add(board.Endpoints[0].Pos);
        queue.Enqueue(board.Endpoints[0].Pos);
        while (queue.TryDequeue(out var cell))
        {
            if (!placed.TryGetValue(cell, out var field))
                continue;

            foreach (var direction in MosaicBoard.Directions)
            {
                var next = cell + direction;
                if (visited.Contains(next) || !placed.TryGetValue(next, out var nextField) || !AreFieldsRelated(field, nextField))
                    continue;

                visited.Add(next);
                queue.Enqueue(next);
            }
        }

        return visited;
    }

    /// <param name="placed">Все занятые клетки вместе с начальными узлами.</param>
    public bool IsSolved(MosaicBoard board, Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>> placed)
    {
        if (board.Endpoints.Count == 0)
            return false;

        var connected = GetConnected(board, placed);
        foreach (var endpoint in board.Endpoints)
        {
            if (!connected.Contains(endpoint.Pos))
                return false;
        }

        return true;
    }

    public bool TryGetCombination(ProtoId<ResearchFieldPrototype> a, ProtoId<ResearchFieldPrototype> b, out ProtoId<ResearchFieldPrototype> result)
    {
        result = default;
        if (a == b)
            return false;

        foreach (var field in _proto.EnumeratePrototypes<ResearchFieldPrototype>())
        {
            if (field.Components.Count != 2 || !field.Components.Contains(a) || !field.Components.Contains(b))
                continue;

            result = field.ID;
            return true;
        }

        return false;
    }
}
