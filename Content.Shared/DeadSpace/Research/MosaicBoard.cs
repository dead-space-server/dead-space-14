// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Research;

/// <summary>
/// Готовое поле матрицы: форма, дыры и начальные узлы. Генерируется сервером для каждой технологии.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class MosaicBoard
{
    [DataField]
    public int Radius = 2;

    [DataField]
    public List<MosaicEndpoint> Endpoints = new();

    [DataField]
    public List<Vector2i> Holes = new();

    /// <summary>Соседи клетки в осевых координатах.</summary>
    public static readonly Vector2i[] Directions =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, -1), new(-1, 1),
    };

    /// <summary>Все клетки шестиугольника заданного радиуса, без учёта дыр.</summary>
    public static IEnumerable<Vector2i> Hexagon(int radius)
    {
        for (var q = -radius; q <= radius; q++)
        {
            for (var r = Math.Max(-radius, -q - radius); r <= Math.Min(radius, -q + radius); r++)
            {
                yield return new Vector2i(q, r);
            }
        }
    }

    public HashSet<Vector2i> GetCells()
    {
        var cells = new HashSet<Vector2i>(Hexagon(Radius));
        cells.ExceptWith(Holes);
        return cells;
    }
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class MosaicEndpoint
{
    [DataField]
    public Vector2i Pos;

    [DataField(required: true)]
    public ProtoId<ResearchFieldPrototype> Field;
}

/// <summary>
/// Шаблон, по которому для технологии генерируется матрица. Незаданные значения берутся по уровню технологии.
/// </summary>
[DataDefinition]
public sealed partial class MatrixPattern
{
    /// <summary>Тема технологии: эти области обязательно станут начальными узлами.</summary>
    [DataField]
    public List<ProtoId<ResearchFieldPrototype>> Fields = new();

    [DataField]
    public int? Radius;

    [DataField]
    public int? Endpoints;

    [DataField]
    public int? Holes;
}
