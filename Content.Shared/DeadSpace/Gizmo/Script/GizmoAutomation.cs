// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;

namespace Content.Shared.DeadSpace.Gizmo.Script;

public interface IGizmoAutomation
{
    bool Exists(EntityUid id);
    V Execute(string command, V[] args);
}

public sealed partial class GizmoProgram
{
    public readonly Dictionary<string, List<string>> Records = new();
    public readonly Dictionary<string, string> Subsystems = new();
    public readonly Dictionary<string, V> Defaults = new();
    public readonly HashSet<string> Config = new();
    public readonly HashSet<string> Flags = new();
    public readonly Dictionary<string, List<GizmoStmt>> States = new();
    public readonly List<(string Part, string Field, string Test, double Level, double Delta, double Cooldown, List<GizmoStmt> Body)> Watches = new();
    public string Initial = "";
}

internal sealed class GizmoFlow(string command, string name = "") : GizmoStmt
{
    public readonly string Command = command;
    public readonly string Name = name;
    public List<GizmoExpr> Arguments = new();
    public List<GizmoStmt>? Recovery;
    public GizmoExpr? Value;
    public List<GizmoStmt> Body = new();
    public readonly List<(GizmoExpr, List<GizmoStmt>)> Cases = new();
}

public static partial class GizmoParser
{
    public static readonly IReadOnlySet<string> Extra = new HashSet<string>
    {
        "sleep", "notify", "music", "eventitem", "eventuser", "rotate", "direction", "normalize", "project", "inside", "localpos", "worldpos", "length", "raise",
        "atomic", "compare", "emote", "eyes", "mood", "pet", "note", "siren", "rhythm", "magnet", "shield", "beaconalert",
        "offer", "equip", "cancel", "touch", "alternate", "actions", "verb", "strap", "unstrap", "hitch", "unhitch",
        "station", "machine", "lightgroup", "paint", "zone", "finish", "stage", "pilot", "bay", "port", "child",
        "set", "dict", "add", "remove", "union", "intersection", "difference", "sort", "keys",
        "scan", "filter", "reserve", "unreserve", "select", "move", "turn", "position", "vector",
        "distance", "valid", "property", "actor", "access", "page", "face", "speed", "task", "schedule",
        "network", "publish", "fetch", "call", "reply", "attach", "queue", "dock", "pda", "divert", "alarm", "remember", "recall",
        "lidar", "weigh", "inspect", "openbox", "stow", "retrieve", "charge", "tone", "picture",
        "screen", "led", "beacon", "mark", "tag", "listen", "profile", "bus", "wire", "seek", "input",
    };

    private static bool Portable(string name) => name is
        "set" or "dict" or "add" or "remove" or "union" or "intersection" or "difference" or "sort" or "keys" or
        "filter" or "rotate" or "direction" or "normalize" or "project" or "inside" or "length" or "vector" or
        "distance" or "raise" or "profile";

    private sealed partial class State
    {
        private string Label()
        {
            var token = Next();
            if (token.Kind is not (GizmoTokenKind.Text or GizmoTokenKind.Ident) || token.Value.Length is < 1 or > 32)
                throw Error(token, "gizmo-script-flow");
            return token.Value;
        }

        private double Number()
        {
            var sign = IsSymbol("-") ? -1 : 1;
            if (sign < 0)
                Next();
            var token = Next();
            if (token.Kind != GizmoTokenKind.Number ||
                !double.TryParse(token.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                !double.IsFinite(value) || value > 1000000)
                throw Error(token, "gizmo-script-error-number");
            return value * sign;
        }

        private bool Declaration()
        {
            if (DeclareType())
                return true;
            if (_game && !IsWord("state") && !IsWord("const"))
                return false;
            if (IsWord("on") && _tokens[_pos + 1].Value is "above" or "below" or "change" &&
                _pos + 3 < _tokens.Count && _tokens[_pos + 3].Value == ".")
            {
                var token = Next();
                var test = Next().Value;
                var part = Part(token, GizmoPartPrototype.Readable);
                Expect(".");
                var field = Label();
                if (_program.Watches.Count >= 12)
                    throw Error(token, "gizmo-script-limit");
                var level = test == "change" ? 0 : Number();
                var delta = 0d;
                var cooldown = 0d;
                if (IsWord("delta"))
                {
                    Next();
                    delta = Number();
                }
                if (IsWord("cooldown"))
                {
                    Next();
                    cooldown = Number();
                }
                if (delta < 0 || cooldown is < 0 or > 3600)
                    throw Error(token, "gizmo-script-limit");
                _program.Watches.Add((part, field, test, level, delta, cooldown, Body("end")));
                Expect("end");
                return true;
            }
            if (IsWord("state") && _tokens[_pos + 1].Kind == GizmoTokenKind.Ident)
            {
                var start = Next();
                var name = StateName();
                if (_program.States.Count >= 16 || !_program.States.TryAdd(name, Body("end")))
                    throw Error(start, "gizmo-script-flow");
                if (name.Contains('.'))
                    _program.Subsystems.TryAdd(name.Split('.')[0], name);
                else if (_program.Initial == "")
                    _program.Initial = name;
                Expect("end");
                return true;
            }
            if (!IsWord("config") && !IsWord("const"))
                return false;
            var at = Next();
            var type = at.Value == "config" ? Word(["number", "text", "bool"]) : "";
            var id = Identifier();
            Expect("=");
            var v = Peek;
            V value;
            if (v.Kind == GizmoTokenKind.Text && type is "text" or "" && v.Value.Length <= 80)
                value = new V(Next().Value);
            else if ((IsWord("true") || IsWord("false")) && type is "bool" or "")
                value = Next().Value == "true" ? V.One : V.Zero;
            else if (type is "" or "number")
                value = new V(Number());
            else
                throw Error(v, "gizmo-script-flow");
            if (_program.Defaults.Count >= 24 || !_program.Defaults.TryAdd(id, value) || _parts.ContainsKey(id))
                throw Error(at, "gizmo-script-flow");
            if (type == "bool")
                _program.Flags.Add(id);
            if (type != "")
                _program.Config.Add(id);
            return true;
        }

        private GizmoStmt? ExtraStatement(GizmoToken token)
        {
            if (_tokens[_pos + 1].Value == "=")
                return null;
            switch (token.Value)
            {
                case "try" when !_function:
                    Next();
                    var attempt = new GizmoFlow("try") { Line = token.Line, Body = Body("catch") };
                    Expect("catch");
                    attempt.Recovery = Body("end");
                    Expect("end");
                    return attempt;
                case "for":
                    Next();
                    var key = Identifier();
                    Expect("in");
                    var loop = new GizmoFlow("for", key) { Line = token.Line, Value = Expression(), Body = Body("end") };
                    Expect("end");
                    return loop;
                case "switch":
                    Next();
                    var select = new GizmoFlow("switch") { Line = token.Line, Value = Expression() };
                    while (IsWord("case"))
                    {
                        Next();
                        select.Cases.Add((Expression(), Body("case", "else", "end")));
                    }
                    if (IsWord("else"))
                    {
                        Next();
                        select.Body = Body("end");
                    }
                    Expect("end");
                    return select;
                case "continue":
                    Next();
                    return new GizmoFlow(token.Value) { Line = token.Line };
                case "goto" or "emit" or "await" or "after":
                    Next();
                    var name = token.Value == "goto" ? StateName() : Label();
                    if (token.Value == "await" && _game && name is not ("tick" or "timer" or "click" or "event" or "press"))
                        throw Error(token, "gizmo-script-flow");
                    if (token.Value == "await" && (_function || !name.All(char.IsLetter) || !Enum.TryParse<Ev>(name == "arrived" ? "arrive" : name, true, out _)))
                        throw Error(token, "gizmo-script-flow");
                    var flow = new GizmoFlow(token.Value, name)
                    {
                        Line = token.Line,
                        Value = token.Value == "after" ? Expression() : null,
                    };
                    if (token.Value == "emit" && IsSymbol("("))
                    {
                        Next();
                        while (!IsSymbol(")"))
                        {
                            if (flow.Arguments.Count >= 4)
                                throw Error(token, "gizmo-script-flow");
                            flow.Arguments.Add(Expression());
                            if (!IsSymbol(","))
                                break;
                            Next();
                        }
                        Expect(")");
                    }
                    return flow;
                case "move" when !_game && _tokens[_pos + 1].Kind == GizmoTokenKind.Ident:
                    Next();
                    var dir = Word(["forward", "back", "left", "right"]);
                    return new GizmoInvocation { Line = token.Line, Call = new GizmoCall
                    {
                        Line = token.Line, Name = "move", Args = { new GizmoLiteral { Value = new V(dir) }, Expression() },
                    }};
            }
            return null;
        }
    }
}

public sealed partial class GizmoInterpreter
{
    private readonly GizmoProgram _program;
    private readonly Dictionary<int, string> _previous = new();
    private readonly Dictionary<string, double> _delayed = new();
    private readonly Queue<(string Name, V[] Args)> _events = new();
    private Stack<Frame>? _pending;
    private Ev? _waiting;
    private double _deadline;
    private readonly Dictionary<int, double> _lastReading = new();
    private readonly Dictionary<int, double> _nextWatch = new();
    private int _waitLevel;
    private readonly Stack<(Stack<Frame>? Frames, Ev? Event, double Seconds, int Level)> _interrupts = new();
    public string ActiveState { get; private set; }
    public bool NeedsClock => _waiting != null || _delayed.Count > 0;
    public IReadOnlySet<string> Config => _program.Config;
    public static bool ValidConfig(GizmoProgram program, string name, string text) =>
        TryConfig(program, name, text, out _);

    private static bool TryConfig(GizmoProgram program, string name, string text, out V value)
    {
        value = V.Zero;
        if (!program.Config.Contains(name) || text.Length > 80 || text.Any(char.IsControl))
            return false;
        if (program.Flags.Contains(name))
        {
            if (text is not ("0" or "1" or "true" or "false"))
                return false;
            value = text is "1" or "true" ? V.One : V.Zero;
        }
        else if (program.Defaults[name].IsText)
            value = new V(text);
        else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) &&
                 double.IsFinite(n) && Math.Abs(n) <= MaxNumber)
            value = new V(n);
        else
            return false;
        return true;
    }

    public bool SetConfig(string name, string text)
    {
        if (!TryConfig(_program, name, text, out var value))
            return false;
        Variables[name] = value;
        return true;
    }

    private sealed class Frame(List<GizmoStmt> body)
    {
        public readonly List<GizmoStmt> Body = body;
        public int Index;
        public List<GizmoStmt>? Recovery;
        public GizmoStmt? Loop;
        public int Iteration;
        public int Count;
        public V[]? Items;
    }

    private static GizmoScriptException Fault(int line) => new(line, Loc.GetString("gizmo-script-flow"));

    private void Store(string name, V value, int line)
    {
        if (_locals == null && _program.Defaults.ContainsKey(name))
            throw Fault(line);
        if (!Scope.ContainsKey(name) && Scope.Count >= VariableLimit)
            throw new GizmoScriptException(line, Loc.GetString("gizmo-script-error-variables"));
        Scope[name] = value;
    }

    private void BeginLoop(GizmoStmt stmt, Stack<Frame> stack)
    {
        Frame frame;
        switch (stmt)
        {
            case GizmoWhile w:
                frame = new Frame(w.Body);
                break;
            case GizmoRepeat r:
                frame = new Frame(r.Body) { Count = (int) Math.Clamp(Eval(r.Count).AsNumber(), 0, MaxLoop) };
                break;
            case GizmoFlow f:
                var v = Eval(f.Value!);
                var items = v.Group?.Values.ToArray() ?? v.List?.Cells.Take(v.List.Length).ToArray() ?? [];
                frame = new Frame(f.Body) { Count = items.Length, Items = items };
                break;
            default:
                throw Fault(stmt.Line);
        }
        frame.Loop = stmt;
        if (NextIteration(frame))
            stack.Push(frame);
    }

    private bool NextIteration(Frame frame)
    {
        if (frame.Loop is not { } loop ||
            (loop is GizmoWhile condition ? !Eval(condition.Condition).Truthy : frame.Iteration >= frame.Count))
            return false;
        if (frame.Iteration >= MaxLoop)
            throw new GizmoScriptException(loop.Line, Loc.GetString("gizmo-script-error-loop", ("max", MaxLoop)));
        Spend(loop.Line);
        if (loop is GizmoFlow f)
            Store(f.Name, frame.Items![frame.Iteration], loop.Line);
        frame.Iteration++;
        frame.Index = 0;
        return true;
    }

    private bool Control(GizmoFlow f, Stack<Frame> stack)
    {
        switch (f.Command)
        {
            case "try":
                stack.Push(new Frame(f.Body) { Recovery = f.Recovery });
                break;
            case "switch":
                var value = Eval(f.Value!);
                var branch = f.Body;
                foreach (var (expr, body) in f.Cases)
                {
                    if (!Eval(expr).Equals(value))
                        continue;
                    branch = body;
                    break;
                }
                stack.Push(new Frame(branch));
                break;
            case "goto":
                if (!_program.States.ContainsKey(f.Name))
                    throw Fault(f.Line);
                if (f.Name.Contains('.'))
                    _systems[f.Name.Split('.')[0]] = f.Name;
                else
                    ActiveState = f.Name;
                break;
            case "emit":
                if (_events.Count >= 16)
                    throw Fault(f.Line);
                _events.Enqueue((f.Name, f.Arguments.Select(Eval).ToArray()));
                break;
            case "after":
                if (_delayed.Count >= 16 && !_delayed.ContainsKey(f.Name))
                    throw Fault(f.Line);
                _delayed[f.Name] = _host.Time + Math.Clamp(Eval(f.Value!).AsNumber(), 0.1, 3600);
                break;
            case "await":
                if (_pending != null || _callDepth != 0)
                    throw Fault(f.Line);
                _pending = stack;
                _waiting = Enum.Parse<Ev>(f.Name == "arrived" ? "arrive" : f.Name, true);
                _deadline = _host.Time + 30;
                return true;
        }
        return false;
    }

    public void CancelWait()
    {
        _interrupts.Clear();
        _waitLevel = 0;
        _pending = null;
        _waiting = null;
        _events.Clear();
    }

    private void CompleteWait()
    {
        _pending = null;
        _waiting = null;
    }

    private void Dispatch(Ev kind, string target)
    {
        void Execute(List<GizmoStmt> body, Stack<Frame>? frames = null)
        {
            try { Run(body, frames); }
            catch (ReturnSignal) { }
        }
        void Handle(Ev ev, string key, V[]? arguments = null)
        {
            if (_handlers.TryGetValue((ev, key), out var list))
                foreach (var handler in list)
                {
                    if (handler.Priority > _waitLevel && _waiting != null && _interrupts.Count < 3)
                    {
                        _interrupts.Push((_pending, _waiting, Math.Max(0, _deadline - _host.Time), _waitLevel));
                        CompleteWait();
                    }
                    if (_waiting == null)
                        _waitLevel = handler.Priority;
                    for (var i = 0; i < handler.Parameters.Count; i++)
                        Store(handler.Parameters[i], arguments?.ElementAtOrDefault(i) ?? V.Zero, handler.Line);
                    Execute(handler.Body);
                }
        }

        if (_waiting != null)
        {
            if (_waiting == kind)
            {
                var frames = _pending;
                CompleteWait();
                Execute([], frames);
            }
            else if (kind is Ev.Lost or Ev.Failed || _host.Time >= _deadline)
            {
                var frames = _pending;
                var expired = _host.Time >= _deadline;
                CompleteWait();
                if (frames != null && Recover(frames, expired ? "TIMEOUT" : kind.ToString()))
                    Execute([], frames);
                else if (expired)
                    throw new GizmoScriptException(0, Loc.GetString("gizmo-script-wait"));
            }
        }
        if (kind == Ev.Tick)
        {
            if (_delayed.Count > 0)
                foreach (var (name, time) in _delayed.ToArray())
                    if (time <= _host.Time && _delayed.Remove(name))
                        Handle(Ev.Event, name);
            for (var i = 0; i < _program.Watches.Count; i++)
            {
                var (part, field, test, level, delta, cooldown, body) = _program.Watches[i];
                if (_host.Time < _nextWatch.GetValueOrDefault(i))
                    continue;
                RecordRead(part);
                var reading = _host.Read(part, field);
                var n = reading.AsNumber();
                var old = _previous.GetValueOrDefault(i);
                if (test == "change" && old != null && delta > 0 && Math.Abs(n - _lastReading[i]) < delta)
                    continue;
                var band = old == "1" ? -delta : 0;
                var current = test == "change" ? reading.ToString() :
                    (test == "above" ? n > level + band : n < level - band) ? "1" : "0";
                _previous[i] = current;
                _lastReading[i] = n;
                if (old != current && (test == "change" ? old != null : current == "1"))
                {
                    _nextWatch[i] = _host.Time + cooldown;
                    Execute(body);
                }
            }
            if (_waiting == null && _program.States.TryGetValue(ActiveState, out var state))
                Execute(state);
            if (_systems.Count != 0)
                foreach (var system in _systems.Values.ToArray())
                    Execute(_program.States[system]);
        }
        Handle(kind, target);
        var count = 0;
        while (_events.TryDequeue(out var name))
        {
            if (++count > 16)
                throw Fault(0);
            Handle(Ev.Event, name.Name, name.Args);
        }
        if (_waiting == null)
        {
            _waitLevel = 0;
            if (_interrupts.TryPop(out var saved))
            {
                _pending = saved.Frames;
                _waiting = saved.Event;
                _deadline = _host.Time + saved.Seconds;
                _waitLevel = saved.Level;
            }
        }
    }

    private V ExtraCall(GizmoCall call, V[] args)
    {
        var a = args.ElementAtOrDefault(0);
        var b = args.ElementAtOrDefault(1);
        var data = a.Group;
        static string Key(V v) => v.Object is { } id ? "e" + id : v.IsText ? "s" + v.Text : "n" + v.Number.ToString("R", CultureInfo.InvariantCulture);
        V Set(IEnumerable<V> items)
        {
            var set = new Dictionary<string, V>();
            foreach (var item in items)
            {
                Spend(call.Line);
                if (item.Group != null || item.List != null)
                    throw Fault(call.Line);
                set[Key(item)] = item;
                if (set.Count > MaxLoop)
                    throw Fault(call.Line);
            }
            return new V(set);
        }
        switch (call.Name)
        {
            case "raise": throw new GizmoScriptException(call.Line, a.ToString());
            case "vector" or "distance" when _host is not IGizmoAutomation:
            case "rotate" or "direction" or "normalize" or "project" or "inside" or "length":
                return Geometry(call.Name, args);
            case "dict": return new V(new Dictionary<string, V>());
            case "set": return Set(args);
            case "keys" when data != null: return Set(data.Keys.Select(k => new V(k)));
            case "contains" when data != null: return Bool(data.ContainsKey(Key(b)) || data.ContainsKey(b.ToString()));
            case "item" when data != null: return data.Values.ElementAtOrDefault((int) b.AsNumber());
            case "count" or "len" when data != null: return new V(data.Count);
            case "add" when data != null:
                if (data.Count >= MaxLoop || b.Group != null || b.List != null)
                    return V.Zero;
                return Bool(data.TryAdd(Key(b), b));
            case "remove" when data != null: return Bool(data.Remove(Key(b)) || data.Remove(b.ToString()));
            case "union" when data != null && b.Group != null: return Set(data.Values.Concat(b.Group.Values));
            case "intersection" when data != null && b.Group != null: return Set(data.Values.Intersect(b.Group.Values));
            case "difference" when data != null && b.Group != null: return Set(data.Values.Except(b.Group.Values));
            case "sort" when data != null:
                return Set(data.Values.OrderBy(v => v.AsNumber()).ThenBy(v => v.ToString(), StringComparer.Ordinal));
            case "profile":
                if (_systems.TryGetValue(a.ToString(), out var current))
                    return new V(current);
                if (_program.States.ContainsKey(a.ToString()) && !a.ToString().Contains('.'))
                    ActiveState = a.ToString();
                return new V(ActiveState);
        }
        return _host is IGizmoAutomation host ? host.Execute(call.Name, args) : V.Zero;
    }
}
