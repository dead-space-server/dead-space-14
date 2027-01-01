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

    [DataField]
    public byte QuarterTurns;

    public GizmoPlacedPart()
    {
    }

    public GizmoPlacedPart(string part, string name, int x, int y, byte quarterTurns = 0)
    {
        Part = part;
        Name = name;
        X = x;
        Y = y;
        QuarterTurns = quarterTurns;
    }

    public Vector2i Size(GizmoPartPrototype proto) => QuarterTurns is 1 or 3
        ? new Vector2i(proto.Height, proto.Width)
        : new Vector2i(proto.Width, proto.Height);

    public void RotateClockwise(GizmoPartPrototype proto, Vector2i boardSize)
    {
        var oldSize = Size(proto);
        QuarterTurns = (byte) ((QuarterTurns + 1) % 4);
        var newSize = Size(proto);
        X = Math.Clamp(X + SnapOffset((oldSize.X - newSize.X) / 2.0), 0, Math.Max(0, boardSize.X - newSize.X));
        Y = Math.Clamp(Y + SnapOffset((oldSize.Y - newSize.Y) / 2.0), 0, Math.Max(0, boardSize.Y - newSize.Y));

        int SnapOffset(double offset) => (int) (QuarterTurns is 1 or 3 ? Math.Ceiling(offset) : Math.Floor(offset));
    }

    public Vector2i PinPosition(GizmoPartPrototype proto, GizmoPinDef pin)
    {
        var offset = QuarterTurns switch
        {
            1 => new Vector2i(proto.Height - 1 - pin.Y, pin.X),
            2 => new Vector2i(proto.Width - 1 - pin.X, proto.Height - 1 - pin.Y),
            3 => new Vector2i(pin.Y, proto.Width - 1 - pin.X),
            _ => new Vector2i(pin.X, pin.Y),
        };
        return new Vector2i(X, Y) + offset;
    }

    public GizmoPlacedPart Clone() => new(Part, Name, X, Y, QuarterTurns);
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

    [DataField]
    public Dictionary<string, string> Contacts = new();

    public GizmoBoardLayout Clone()
    {
        var copy = new GizmoBoardLayout();
        foreach (var part in Parts)
            copy.Parts.Add(part.Clone());
        copy.Traces.AddRange(Traces);
        copy.Vias.AddRange(Vias);
        copy.Contacts = new Dictionary<string, string>(Contacts);
        return copy;
    }
}

[Serializable, NetSerializable]
public enum GizmoBoardStage : byte
{
    Blank,
    Drawn,
    Soldering,
    Soldered,
    Burnt,
}
