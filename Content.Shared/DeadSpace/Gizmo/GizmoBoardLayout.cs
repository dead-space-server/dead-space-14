// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo;

[DataDefinition, Serializable, NetSerializable]
public sealed partial class GizmoPlacedPart
{
    [DataField]
    public string Part = "";

    [DataField]
    public string Name = "";

    [DataField]
    public int X;

    [DataField]
    public int Y;

    public GizmoPlacedPart()
    {
    }

    public GizmoPlacedPart(string part, string name, int x, int y)
    {
        Part = part;
        Name = name;
        X = x;
        Y = y;
    }

    public GizmoPlacedPart Clone() => new(Part, Name, X, Y);
}

[DataDefinition, Serializable, NetSerializable]
public partial struct GizmoTrace : IEquatable<GizmoTrace>
{
    [DataField]
    public byte Layer;

    [DataField]
    public int AX;

    [DataField]
    public int AY;

    [DataField]
    public int BX;

    [DataField]
    public int BY;

    public GizmoTrace(byte layer, int ax, int ay, int bx, int by)
    {
        if (ax > bx || ax == bx && ay > by)
        {
            (ax, bx) = (bx, ax);
            (ay, by) = (by, ay);
        }

        Layer = layer;
        AX = ax;
        AY = ay;
        BX = bx;
        BY = by;
    }

    public bool Diagonal => AX != BX && AY != BY;

    public bool Equals(GizmoTrace other)
    {
        return Layer == other.Layer && AX == other.AX && AY == other.AY && BX == other.BX && BY == other.BY;
    }

    public override bool Equals(object? obj) => obj is GizmoTrace other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Layer, AX, AY, BX, BY);
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class GizmoBoardLayout
{
    [DataField]
    public List<GizmoPlacedPart> Parts = new();

    [DataField]
    public List<GizmoTrace> Traces = new();

    [DataField]
    public List<Vector2i> Vias = new();

    public GizmoBoardLayout Clone()
    {
        var copy = new GizmoBoardLayout();
        foreach (var part in Parts)
            copy.Parts.Add(part.Clone());
        copy.Traces.AddRange(Traces);
        copy.Vias.AddRange(Vias);
        return copy;
    }
}

[Serializable, NetSerializable]
public enum GizmoBoardStage : byte
{
    Blank,
    Drawn,
    Etched,
    Soldered,
    Burnt,
}
