// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Gizmo;

public enum GizmoLayoutError : byte
{
    None,
    OutOfBounds,
    PartOverlap,
    UnknownPart,
    DuplicateName,
    TraceTooLong,
    TraceThroughPart,
    TraceCrossing,
    CopperBudget,
    TooManyParts,
}

public readonly record struct GizmoPinRef(int Part, int Pin);

public sealed class GizmoNetlist
{
    public const float ColdJoint = 0.25f;
    public const float FlakyJoint = 0.6f;
    public const int ViaCost = 3;

    public readonly int Width;
    public readonly int Height;
    public readonly GizmoBoardLayout Layout;
    public readonly List<GizmoPartPrototype?> Protos = new();

    private readonly int[] _parent;
    private readonly int[] _footprint;

    public readonly Dictionary<GizmoPinRef, int> PinNet = new();
    public readonly HashSet<GizmoPinRef> ColdPins = new();
    public readonly HashSet<GizmoPinRef> FlakyPins = new();
    public readonly HashSet<int> ShortNets = new();
    public readonly HashSet<int> PowerNets = new();
    public readonly HashSet<int> GroundNets = new();
    public readonly HashSet<int> UsedNodes = new();
    public readonly bool[] Powered;

    public GizmoNetlist(GizmoBoardLayout layout, int width, int height, IPrototypeManager protos, IReadOnlyDictionary<string, float>? joints = null)
    {
        Layout = layout;
        Width = width;
        Height = height;
        _parent = new int[width * height * 2];
        for (var i = 0; i < _parent.Length; i++)
            _parent[i] = i;

        _footprint = new int[width * height];
        Array.Fill(_footprint, -1);

        for (var i = 0; i < layout.Parts.Count; i++)
        {
            var part = layout.Parts[i];
            protos.TryIndex<GizmoPartPrototype>(part.Part, out var proto);
            Protos.Add(proto);
            if (proto == null)
                continue;

            for (var dx = 0; dx < proto.Width; dx++)
            {
                for (var dy = 0; dy < proto.Height; dy++)
                {
                    var x = part.X + dx;
                    var y = part.Y + dy;
                    if (InBounds(x, y))
                        _footprint[y * width + x] = i;
                }
            }
        }

        foreach (var trace in layout.Traces)
        {
            if (!InBounds(trace.AX, trace.AY) || !InBounds(trace.BX, trace.BY))
                continue;
            var a = Node(trace.Layer, trace.AX, trace.AY);
            var b = Node(trace.Layer, trace.BX, trace.BY);
            UsedNodes.Add(a);
            UsedNodes.Add(b);
            Union(a, b);
        }

        foreach (var via in layout.Vias)
        {
            if (!InBounds(via.X, via.Y))
                continue;
            UsedNodes.Add(Node(0, via.X, via.Y));
            UsedNodes.Add(Node(1, via.X, via.Y));
            Union(Node(0, via.X, via.Y), Node(1, via.X, via.Y));
        }

        for (var i = 0; i < layout.Parts.Count; i++)
        {
            if (Protos[i] is not { } proto)
                continue;

            var part = layout.Parts[i];
            for (var p = 0; p < proto.Pins.Count; p++)
            {
                var pin = proto.Pins[p];
                var x = part.X + pin.X;
                var y = part.Y + pin.Y;
                if (!InBounds(x, y))
                    continue;

                var reference = new GizmoPinRef(i, p);
                if (joints != null && joints.TryGetValue(JointKey(part, pin), out var quality) && quality > 0f)
                {
                    if (quality < ColdJoint)
                    {
                        ColdPins.Add(reference);
                        continue;
                    }

                    if (quality < FlakyJoint)
                        FlakyPins.Add(reference);
                }

                Union(Node(0, x, y), Node(1, x, y));
            }
        }

        for (var i = 0; i < layout.Parts.Count; i++)
        {
            if (Protos[i] is not { } proto)
                continue;

            var part = layout.Parts[i];
            for (var p = 0; p < proto.Pins.Count; p++)
            {
                var reference = new GizmoPinRef(i, p);
                if (ColdPins.Contains(reference))
                    continue;

                var pin = proto.Pins[p];
                var x = part.X + pin.X;
                var y = part.Y + pin.Y;
                if (!InBounds(x, y))
                    continue;

                PinNet[reference] = Find(Node(0, x, y));
            }
        }

        var positive = new HashSet<int>();
        var negative = new HashSet<int>();
        foreach (var (reference, net) in PinNet)
        {
            var proto = Protos[reference.Part]!;
            var pin = proto.Pins[reference.Pin];
            if (pin.Kind == GizmoPinKind.Positive)
                positive.Add(net);
            else if (pin.Kind == GizmoPinKind.Negative)
                negative.Add(net);

            if (proto.Role != GizmoPartRole.Battery)
                continue;

            if (pin.Kind == GizmoPinKind.Positive)
                PowerNets.Add(net);
            else if (pin.Kind == GizmoPinKind.Negative)
                GroundNets.Add(net);
        }

        foreach (var net in positive)
        {
            if (negative.Contains(net))
                ShortNets.Add(net);
        }

        Powered = new bool[layout.Parts.Count];
        for (var i = 0; i < layout.Parts.Count; i++)
        {
            if (Protos[i] is not { } proto)
                continue;

            var ok = proto.Pins.Any(p => p.Kind == GizmoPinKind.Positive);
            for (var p = 0; p < proto.Pins.Count && ok; p++)
            {
                var pin = proto.Pins[p];
                if (pin.Kind == GizmoPinKind.Signal)
                    continue;

                if (!PinNet.TryGetValue(new GizmoPinRef(i, p), out var net))
                {
                    ok = false;
                    break;
                }

                ok = pin.Kind == GizmoPinKind.Positive ? PowerNets.Contains(net) : GroundNets.Contains(net);
            }

            Powered[i] = ok && !ShortNets.Contains(PinNet.GetValueOrDefault(new GizmoPinRef(i, 0), -1));
        }
    }

    public bool HasShort => ShortNets.Count > 0;

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public int Node(int layer, int x, int y) => layer * Width * Height + y * Width + x;

    public int NetOfNode(int layer, int x, int y) => Find(Node(layer, x, y));

    public int FootprintAt(int x, int y) => InBounds(x, y) ? _footprint[y * Width + x] : -1;

    public static string JointKey(GizmoPlacedPart part, GizmoPinDef pin) => $"{part.Name}.{pin.Name}";

    public GizmoPinKind? NetKind(int net)
    {
        if (ShortNets.Contains(net))
            return null;
        if (PowerNets.Contains(net))
            return GizmoPinKind.Positive;
        if (GroundNets.Contains(net))
            return GizmoPinKind.Negative;

        foreach (var (reference, pinNet) in PinNet)
        {
            if (pinNet != net)
                continue;
            var kind = Protos[reference.Part]!.Pins[reference.Pin].Kind;
            if (kind != GizmoPinKind.Signal)
                return kind;
        }

        return GizmoPinKind.Signal;
    }

    public IEnumerable<GizmoPinRef> PinsInNet(int net)
    {
        foreach (var (reference, pinNet) in PinNet)
        {
            if (pinNet == net)
                yield return reference;
        }
    }

    public IEnumerable<int> SignalNets(int part)
    {
        if (Protos[part] is not { } proto)
            yield break;

        for (var p = 0; p < proto.Pins.Count; p++)
        {
            if (proto.Pins[p].Kind != GizmoPinKind.Signal)
                continue;
            if (PinNet.TryGetValue(new GizmoPinRef(part, p), out var net))
                yield return net;
        }
    }

    public bool LinkedToProcessor(int part)
    {
        foreach (var net in SignalNets(part))
        {
            foreach (var other in PinsInNet(net))
            {
                if (other.Part != part && Protos[other.Part]?.Role == GizmoPartRole.Processor && Powered[other.Part])
                    return true;
            }
        }

        return false;
    }

    public IEnumerable<int> DirectOutputs(int input)
    {
        var seen = new HashSet<int>();
        foreach (var net in SignalNets(input))
        {
            if (PinsInNet(net).Any(r => Protos[r.Part]?.Role == GizmoPartRole.Processor))
                continue;

            foreach (var other in PinsInNet(net))
            {
                if (other.Part == input || Protos[other.Part] is not { } proto || proto.IsInput)
                    continue;
                if (seen.Add(other.Part))
                    yield return other.Part;
            }
        }
    }

    public bool IsFlaky(int part) => FlakyPins.Any(p => p.Part == part);

    public static int CopperCost(GizmoBoardLayout layout) => layout.Traces.Count + layout.Vias.Count * ViaCost;

    public static GizmoLayoutError Validate(GizmoBoardLayout layout, int width, int height, int copper, int maxParts, IPrototypeManager protos)
    {
        if (layout.Parts.Count > maxParts)
            return GizmoLayoutError.TooManyParts;

        if (CopperCost(layout) > copper)
            return GizmoLayoutError.CopperBudget;

        var footprint = new int[width * height];
        Array.Fill(footprint, -1);
        var names = new HashSet<string>();
        for (var i = 0; i < layout.Parts.Count; i++)
        {
            var part = layout.Parts[i];
            if (!protos.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                return GizmoLayoutError.UnknownPart;
            if (string.IsNullOrEmpty(part.Name) || part.Name.Length > 16 || !names.Add(part.Name))
                return GizmoLayoutError.DuplicateName;

            for (var dx = 0; dx < proto.Width; dx++)
            {
                for (var dy = 0; dy < proto.Height; dy++)
                {
                    var x = part.X + dx;
                    var y = part.Y + dy;
                    if (x < 0 || y < 0 || x >= width || y >= height)
                        return GizmoLayoutError.OutOfBounds;
                    ref var cell = ref footprint[y * width + x];
                    if (cell != -1)
                        return GizmoLayoutError.PartOverlap;
                    cell = i;
                }
            }
        }

        var pins = new HashSet<Vector2i>();
        for (var i = 0; i < layout.Parts.Count; i++)
        {
            var proto = protos.Index<GizmoPartPrototype>(layout.Parts[i].Part);
            foreach (var pin in proto.Pins)
                pins.Add(new Vector2i(layout.Parts[i].X + pin.X, layout.Parts[i].Y + pin.Y));
        }

        var diagonals = new HashSet<(byte, int, int, bool)>();
        foreach (var trace in layout.Traces)
        {
            if (trace.Layer > 1)
                return GizmoLayoutError.OutOfBounds;
            if (trace.AX < 0 || trace.AY < 0 || trace.BX < 0 || trace.BY < 0 ||
                trace.AX >= width || trace.BX >= width || trace.AY >= height || trace.BY >= height)
                return GizmoLayoutError.OutOfBounds;
            if (Math.Abs(trace.AX - trace.BX) > 1 || Math.Abs(trace.AY - trace.BY) > 1 ||
                trace.AX == trace.BX && trace.AY == trace.BY)
                return GizmoLayoutError.TraceTooLong;

            if (trace.Layer == 0)
            {
                if (Blocked(trace.AX, trace.AY) || Blocked(trace.BX, trace.BY))
                    return GizmoLayoutError.TraceThroughPart;
            }

            if (!trace.Diagonal)
                continue;

            var minX = Math.Min(trace.AX, trace.BX);
            var minY = Math.Min(trace.AY, trace.BY);
            var rising = trace.AX == minX && trace.AY == minY;
            if (diagonals.Contains((trace.Layer, minX, minY, !rising)))
                return GizmoLayoutError.TraceCrossing;
            diagonals.Add((trace.Layer, minX, minY, rising));
        }

        foreach (var via in layout.Vias)
        {
            if (via.X < 0 || via.Y < 0 || via.X >= width || via.Y >= height)
                return GizmoLayoutError.OutOfBounds;
            if (Blocked(via.X, via.Y))
                return GizmoLayoutError.TraceThroughPart;
        }

        return GizmoLayoutError.None;

        bool Blocked(int x, int y) => footprint[y * width + x] != -1 && !pins.Contains(new Vector2i(x, y));
    }

    private int Find(int node)
    {
        while (_parent[node] != node)
        {
            _parent[node] = _parent[_parent[node]];
            node = _parent[node];
        }

        return node;
    }

    private void Union(int a, int b)
    {
        a = Find(a);
        b = Find(b);
        if (a != b)
            _parent[b] = a;
    }
}
