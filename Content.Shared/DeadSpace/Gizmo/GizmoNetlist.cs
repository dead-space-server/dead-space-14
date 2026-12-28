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
    InvalidRotation,
    InvalidName,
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
    public readonly HashSet<int> NegativeNets = new();
    public readonly HashSet<int> UsedNodes = new();
    public readonly bool[] Powered;
    private readonly Dictionary<int, List<(int Part, int Pin)>> _routes = new();
    private readonly HashSet<int> _linked = new();

    public IEnumerable<(int Part, int Pin)> Routes(int part)
    {
        if (_routes.TryGetValue(part, out var routes))
            return routes;
        return Array.Empty<(int, int)>();
    }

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

            var size = part.Size(proto);
            for (var dx = 0; dx < size.X; dx++)
            {
                for (var dy = 0; dy < size.Y; dy++)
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
                var (x, y) = part.PinPosition(proto, pin);
                if (!InBounds(x, y))
                    continue;

                var reference = new GizmoPinRef(i, p);
                if (joints is { Count: > 0 })
                {
                    var key = JointKey(part, pin);
                    var front = joints.GetValueOrDefault(key);
                    var back = joints.GetValueOrDefault(GizmoSolderPlan.Back(key));
                    var frontCold = front is > 0 and < ColdJoint;
                    var backCold = back is > 0 and < ColdJoint;
                    if (front is >= ColdJoint and < FlakyJoint || back is >= ColdJoint and < FlakyJoint)
                        FlakyPins.Add(reference);
                    if (frontCold || backCold)
                    {
                        if (front >= ColdJoint || back >= ColdJoint)
                            PinNet[reference] = Node(frontCold ? 1 : 0, x, y);
                        else
                            ColdPins.Add(reference);
                        continue;
                    }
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
                var (x, y) = part.PinPosition(proto, pin);
                if (!InBounds(x, y))
                    continue;

                PinNet[reference] = Find(PinNet.GetValueOrDefault(reference, Node(0, x, y)));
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
                NegativeNets.Add(net);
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

                ok = pin.Kind == GizmoPinKind.Positive ? PowerNets.Contains(net) : NegativeNets.Contains(net);
            }

            Powered[i] = ok && !ShortNets.Contains(PinNet.GetValueOrDefault(new GizmoPinRef(i, 0), -1));
        }

        foreach (var group in PinNet.Where(pair =>
                     Protos[pair.Key.Part]!.Pins[pair.Key.Pin].Kind == GizmoPinKind.Signal).GroupBy(pair => pair.Value))
        {
            var pins = group.Select(p => p.Key).ToArray();
            if (pins.Any(pin => Powered[pin.Part] && Protos[pin.Part]!.Role == GizmoPartRole.Processor))
            {
                foreach (var pin in pins)
                    if (Powered[pin.Part] && Protos[pin.Part]!.Role != GizmoPartRole.Processor)
                        _linked.Add(pin.Part);
                continue;
            }

            foreach (var source in pins)
            {
                var from = Protos[source.Part]!;
                if (from.IsLogic ? from.Pins[source.Pin].Name != "q" : !from.IsInput)
                    continue;
                foreach (var sink in pins)
                {
                    var to = Protos[sink.Part]!;
                    if (sink.Part == source.Part || !Powered[sink.Part] || to.IsInput ||
                        to.IsLogic && to.Pins[sink.Pin].Name == "q")
                        continue;
                    if (!_routes.TryGetValue(source.Part, out var targets))
                        _routes[source.Part] = targets = new();
                    targets.Add((sink.Part, sink.Pin));
                }
            }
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
        if (NegativeNets.Contains(net))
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

    public bool LinkedToProcessor(int part) => _linked.Contains(part);

    public IEnumerable<int> DirectOutputs(int input) => Routes(input).Select(r => r.Part).Distinct();

    public bool IsFlaky(int part) => FlakyPins.Any(p => p.Part == part);

    public static int CopperCost(GizmoBoardLayout layout) => layout.Traces.Count + layout.Vias.Count * ViaCost;

    public static bool ValidPartName(string name, string prefix)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 16 || string.IsNullOrEmpty(prefix) ||
            name.Length <= prefix.Length || !name.StartsWith(prefix, StringComparison.Ordinal) ||
            name[prefix.Length] == '0')
            return false;

        for (var i = prefix.Length; i < name.Length; i++)
            if (name[i] is < '0' or > '9')
                return false;

        return true;
    }

    public static GizmoLayoutError Validate(GizmoBoardLayout layout, int width, int height, int copper, int maxParts, IPrototypeManager protos)
    {
        if (layout.Contacts == null || layout.Contacts.Count > 64 ||
            layout.Contacts.Any(p => p.Key.Length is 0 or > 64 || p.Value == null || p.Value.Length is 0 or > 20 ||
                p.Key.Any(char.IsControl) || p.Value.Any(c => char.IsControl(c) || c is '[' or ']')))
            return GizmoLayoutError.InvalidName;
        if (layout.Parts.Count > maxParts)
            return GizmoLayoutError.TooManyParts;

        if (CopperCost(layout) > copper)
            return GizmoLayoutError.CopperBudget;

        var footprint = new int[width * height];
        Array.Fill(footprint, -1);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pins = new HashSet<Vector2i>();
        for (var i = 0; i < layout.Parts.Count; i++)
        {
            var part = layout.Parts[i];
            if (!protos.TryIndex<GizmoPartPrototype>(part.Part, out var proto))
                return GizmoLayoutError.UnknownPart;
            if (!ValidPartName(part.Name, proto.Prefix))
                return GizmoLayoutError.InvalidName;
            if (!names.Add(part.Name))
                return GizmoLayoutError.DuplicateName;
            if (part.QuarterTurns > 3)
                return GizmoLayoutError.InvalidRotation;

            var size = part.Size(proto);
            for (var dx = 0; dx < size.X; dx++)
            {
                for (var dy = 0; dy < size.Y; dy++)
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
            foreach (var pin in proto.Pins)
                pins.Add(part.PinPosition(proto, pin));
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
