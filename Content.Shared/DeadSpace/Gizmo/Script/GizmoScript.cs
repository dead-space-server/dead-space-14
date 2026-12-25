// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Text;

namespace Content.Shared.DeadSpace.Gizmo.Script;

public enum GizmoEventKind : byte
{
    Start,
    Tick,
    Press,
    Sense,
    Hear,
    Timer,
    Scan,
    Signal,
    Type,
    Change,
    Enter,
    Leave,
    Grabbed,
    Released,
    Rotated,
    Failed,
    Arrive,
    Lost,
    Ready,
    Pilot,
    Touch,
    Point,
}

public enum GizmoDriveMode : byte
{
    Stop,
    Wander,
    Follow,
    Flee,
    Home,
    Attack,
    Selected,
    Beacon,
    Patrol,
}

public sealed class GizmoArray
{
    public const int MaxCells = 64;

    public int Rows;
    public int Cols;
    public int Rank = 1;
    public GizmoValue[] Cells = Array.Empty<GizmoValue>();

    public GizmoArray(int rows, int cols, int rank)
    {
        Resize(rows, cols, rank);
    }

    public void Resize(int rows, int cols, int rank)
    {
        var nextRank = rank == 2 ? 2 : 1;
        if (rows < 0)
            rows = 0;
        if (cols < 0)
            cols = 0;
        if (nextRank == 1)
        {
            cols = 0;
            if (rows > MaxCells)
                rows = MaxCells;
        }
        else if (rows == 0 || cols == 0)
        {
            rows = 0;
            cols = 0;
        }
        else
        {
            if (rows > MaxCells)
                rows = MaxCells;
            if (cols > MaxCells / rows)
                cols = MaxCells / rows;
        }

        var count = nextRank == 1 ? rows : rows * cols;
        if (count < 0 || count > MaxCells)
            count = 0;
        var next = new GizmoValue[count];
        if (Rank == 2 && nextRank == 2 && Cols > 0 && cols > 0)
        {
            var copyRows = Math.Min(Rows, rows);
            var copyCols = Math.Min(Cols, cols);
            for (var r = 0; r < copyRows; r++)
            {
                for (var c = 0; c < copyCols; c++)
                    next[r * cols + c] = Cells[r * Cols + c];
            }
        }
        else
        {
            var n = Math.Min(Cells.Length, count);
            if (n > 0)
                Array.Copy(Cells, next, n);
        }

        Rank = nextRank;
        Rows = nextRank == 1 ? count : rows;
        Cols = nextRank == 1 ? 0 : cols;
        Cells = next;
    }

    public int Length => Cells.Length;

    public bool Same(GizmoArray other)
    {
        if (Rank != other.Rank || Rows != other.Rows || Cols != other.Cols || Cells.Length != other.Cells.Length)
            return false;
        for (var i = 0; i < Cells.Length; i++)
        {
            var left = Cells[i];
            var right = other.Cells[i];
            if (left.IsText || right.IsText)
            {
                if (left.ToString() != right.ToString())
                    return false;
            }
            else if (Math.Abs(left.Number - right.Number) >= 1e-9)
            {
                return false;
            }
        }

        return true;
    }
}

public readonly struct GizmoValue
{
    public readonly double Number;
    public readonly string? Text;
    public readonly GizmoArray? List;

    public GizmoValue(double number)
    {
        Number = double.IsFinite(number) ? number : 0;
        Text = null;
        List = null;
    }

    public GizmoValue(string text)
    {
        Number = 0;
        Text = text;
        List = null;
    }

    public GizmoValue(GizmoArray list)
    {
        Number = 0;
        Text = null;
        List = list;
    }

    public bool IsText => Text != null && List == null;

    public bool Truthy => List != null ? List.Length > 0 : Text != null ? Text.Length > 0 : Math.Abs(Number) > double.Epsilon;

    public double AsNumber()
    {
        if (List != null)
            return 0;
        if (Text == null)
            return Number;
        return double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed) ? parsed : 0;
    }

    public override string ToString()
    {
        if (List != null)
            return List.Rank == 1 ? $"array({List.Rows})" : $"array({List.Rows},{List.Cols})";
        return Text ?? Number.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static readonly GizmoValue Zero = new(0);
    public static readonly GizmoValue One = new(1);
}

public interface IGizmoHost
{
    double Time { get; }
    double Random(double min, double max);
    double ReadInput(string part);
    void Output(string part, GizmoValue value);
    void Say(string part, string text);
    void Show(string part, string text);
    void Beep(string part);
    void SetTimer(string name, double seconds);
    void Drive(string part, GizmoDriveMode mode);
    GizmoValue Read(string part, string field);
    void Send(string part, string text);
    void Tune(string part, double frequency);
    void Pulse(string part);
    void Play(string part, string sound);
    void Point(string part);
    void Pull(string part, bool start);
    void Door(string mode);
    void Dispense();
    void Write(string part, string key, GizmoValue value) { }
    void Fire();
    void Target(string mode);
    void Throw(string part);
}

public interface IGizmoGameHost
{
    void Sprite(string name, double x, double y, string picture);
    void Move(string name, double dx, double dy);
    void Place(string name, double x, double y);
    void Shown(string name, bool visible);
    void Label(double x, double y, string text);
    void ClearLabels();
    void AddScore(int amount);
    void Finish(bool won);
    bool Held(string key);
    bool Hit(string a, string b);
    double X(string name);
    double Y(string name);
    int Score { get; }
}

public sealed class GizmoScriptError
{
    public readonly int Line;
    public readonly string Message;

    public GizmoScriptError(int line, string message)
    {
        Line = line;
        Message = message;
    }

    public override string ToString() => $"{Line}: {Message}";
}

public sealed class GizmoScriptException : Exception
{
    public readonly int Line;

    public GizmoScriptException(int line, string message) : base(message)
    {
        Line = line;
    }
}

#region Tokens

public enum GizmoTokenKind : byte
{
    Ident,
    Number,
    Text,
    Symbol,
    End,
}

public readonly record struct GizmoToken(GizmoTokenKind Kind, string Value, int Line);

public static class GizmoLexer
{
    public const int MaxTokens = 8000;

    public static List<GizmoToken> Lex(string source)
    {
        var tokens = new List<GizmoToken>();
        var line = 1;
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '\n')
            {
                line++;
                i++;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '#')
            {
                while (i < source.Length && source[i] != '\n')
                    i++;
                continue;
            }

            if (char.IsDigit(c) || c == '.' && i + 1 < source.Length && char.IsDigit(source[i + 1]))
            {
                var start = i;
                while (i < source.Length && (char.IsDigit(source[i]) || source[i] == '.'))
                    i++;
                tokens.Add(new GizmoToken(GizmoTokenKind.Number, source[start..i], line));
            }
            else if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                    i++;
                var word = source[start..i].ToLowerInvariant();
                tokens.Add(new GizmoToken(GizmoTokenKind.Ident, word, line));
            }
            else if (c == '"')
            {
                var builder = new StringBuilder();
                i++;
                while (i < source.Length && source[i] != '"' && source[i] != '\n')
                {
                    builder.Append(source[i]);
                    i++;
                }

                if (i >= source.Length || source[i] != '"')
                    throw new GizmoScriptException(line, Loc.GetString("gizmo-script-error-string"));
                i++;
                tokens.Add(new GizmoToken(GizmoTokenKind.Text, builder.ToString(), line));
            }
            else
            {
                var two = i + 1 < source.Length ? source.Substring(i, 2) : "";
                if (two is "==" or "!=" or "<=" or ">=")
                {
                    tokens.Add(new GizmoToken(GizmoTokenKind.Symbol, two, line));
                    i += 2;
                }
                else if ("+-*/%<>=(),[]".IndexOf(c) >= 0)
                {
                    tokens.Add(new GizmoToken(GizmoTokenKind.Symbol, c.ToString(), line));
                    i++;
                }
                else
                {
                    throw new GizmoScriptException(line, Loc.GetString("gizmo-script-error-symbol", ("symbol", c.ToString())));
                }
            }

            if (tokens.Count > MaxTokens)
                throw new GizmoScriptException(line, Loc.GetString("gizmo-script-error-too-long"));
        }

        tokens.Add(new GizmoToken(GizmoTokenKind.End, "", line));
        return tokens;
    }
}

#endregion

#region Syntax tree

public abstract class GizmoExpr
{
    public int Line;
}

public sealed class GizmoLiteral : GizmoExpr
{
    public GizmoValue Value;
}

public sealed class GizmoVariable : GizmoExpr
{
    public string Name = "";
}

public sealed class GizmoIndex : GizmoExpr
{
    public string Name = "";
    public GizmoExpr Index = default!;
    public GizmoExpr? Index2;
}

public sealed class GizmoUnary : GizmoExpr
{
    public string Op = "";
    public GizmoExpr Operand = default!;
}

public sealed class GizmoBinary : GizmoExpr
{
    public string Op = "";
    public GizmoExpr Left = default!;
    public GizmoExpr Right = default!;
}

public sealed class GizmoCall : GizmoExpr
{
    public string Name = "";
    public List<GizmoExpr> Args = new();
    public string? PartArg;
    public string? Extra;
}

public abstract class GizmoStmt
{
    public int Line;
}

public sealed class GizmoAssign : GizmoStmt
{
    public string Name = "";
    public GizmoExpr? Index;
    public GizmoExpr? Index2;
    public GizmoExpr Value = default!;
}

public sealed class GizmoResize : GizmoStmt
{
    public string Name = "";
    public GizmoExpr Rows = default!;
    public GizmoExpr? Cols;
}

public sealed class GizmoIf : GizmoStmt
{
    public List<(GizmoExpr Condition, List<GizmoStmt> Body)> Branches = new();
    public List<GizmoStmt>? Else;
}

public sealed class GizmoWhile : GizmoStmt
{
    public GizmoExpr Condition = default!;
    public List<GizmoStmt> Body = new();
}

public sealed class GizmoRepeat : GizmoStmt
{
    public GizmoExpr Count = default!;
    public List<GizmoStmt> Body = new();
}

public sealed class GizmoBreak : GizmoStmt
{
}

public enum GizmoActionKind : byte
{
    Out,
    Say,
    Show,
    Beep,
    Timer,
    Drive,
    Send,
    Tune,
    Pulse,
    Play,
    Point,
    Pull,
    Release,
    Door,
    Dispense,
    Write,
    Fire,
    Target,
    Throw,
    Sprite,
    Move,
    Place,
    Shown,
    Label,
    ClearLabels,
    Score,
    Finish,
}

public sealed class GizmoAction : GizmoStmt
{
    public GizmoActionKind Kind;
    public string Target = "";
    public GizmoExpr? Value;
    public GizmoDriveMode Mode;
    public string Word = "";
    public GizmoExpr? Key;
}

public sealed class GizmoReturn : GizmoStmt
{
}

public sealed class GizmoGameStmt : GizmoStmt
{
    public GizmoActionKind Kind;
    public string Name = "";
    public string Picture = "";
    public GizmoExpr? X;
    public GizmoExpr? Y;
    public GizmoExpr? Value;
    public bool Flag;
}

public sealed class GizmoHandler
{
    public GizmoEventKind Event;
    public string Target = "";
    public int Line;
    public List<GizmoStmt> Body = new();
}

public sealed class GizmoProgram
{
    public readonly List<GizmoHandler> Handlers = new();
    public bool Harmful;
}

#endregion

public static class GizmoParser
{
    public static bool IsKeyword(string word)
    {
        return Reserved.Contains(word) || word is "sprite" or "move" or "place" or "hide" or "reveal" or "label" or "score" or "win" or "lose" or "clear" or "held";
    }

    private static readonly HashSet<string> Reserved = new()
    {
        "on", "end", "if", "then", "else", "elif", "while", "repeat", "break", "out", "say", "show", "beep", "timer", "drive", "stop",
        "and", "or", "not", "true", "false", "send", "tune", "pulse", "play", "point", "pull", "release",
        "door", "dispense", "write", "fire", "target", "throw",
    };

    public static readonly string[] DeviceEvents = { "change", "enter", "leave", "grabbed", "released", "rotated", "failed", "arrive", "lost", "ready", "pilot", "touch" };

    public static readonly string[] DoorModes = { "open", "close", "toggle", "bolt", "unbolt" };

    public static readonly string[] TargetModes = { "nearest", "holder", "none", "critical", "first", "next", "operator", "pointed" };

    public static readonly string[] Sounds = { "beep", "ding", "buzz", "alarm", "honk", "chime", "click", "boop" };

    public static readonly string[] GameKeys = { "left", "right", "up", "down", "act" };

    private static readonly HashSet<string> NoPictures = new();

    public static readonly string[] Functions =
    {
        "in", "read", "rand", "time", "abs", "round", "min", "max", "floor", "ceil", "sqrt", "sin", "cos", "atan2",
        "len", "upper", "lower", "contains", "replace", "sub", "num", "str", "split", "count", "item", "push",
        "find", "bin", "hex", "fromhex", "array", "rows", "cols", "rank", "resize",
    };

    public static GizmoProgram Parse(string source, IReadOnlyDictionary<string, GizmoPartRole> parts, IReadOnlyDictionary<string, bool> harmful, out List<GizmoScriptError> errors, bool game = false, IReadOnlySet<string>? pictures = null)
    {
        errors = new List<GizmoScriptError>();
        var program = new GizmoProgram();
        List<GizmoToken> tokens;
        try
        {
            tokens = GizmoLexer.Lex(source);
        }
        catch (GizmoScriptException e)
        {
            errors.Add(new GizmoScriptError(e.Line, e.Message));
            return program;
        }

        var state = new State(tokens, parts, harmful, program, game, pictures ?? NoPictures);
        try
        {
            while (!state.AtEnd)
                program.Handlers.Add(state.Handler());
        }
        catch (GizmoScriptException e)
        {
            errors.Add(new GizmoScriptError(e.Line, e.Message));
        }

        errors.AddRange(state.Errors);
        return program;
    }

    private sealed class State
    {
        private readonly List<GizmoToken> _tokens;
        private readonly IReadOnlyDictionary<string, GizmoPartRole> _parts;
        private readonly IReadOnlyDictionary<string, bool> _harmful;
        private readonly GizmoProgram _program;
        private readonly bool _game;
        private readonly IReadOnlySet<string> _pictures;
        private int _pos;
        private int _depth;
        public readonly List<GizmoScriptError> Errors = new();

        public State(List<GizmoToken> tokens, IReadOnlyDictionary<string, GizmoPartRole> parts, IReadOnlyDictionary<string, bool> harmful, GizmoProgram program, bool game, IReadOnlySet<string> pictures)
        {
            _tokens = tokens;
            _parts = parts;
            _harmful = harmful;
            _program = program;
            _game = game;
            _pictures = pictures;
        }

        public bool AtEnd => Peek.Kind == GizmoTokenKind.End;

        private GizmoToken Peek => _tokens[_pos];

        private GizmoToken Next()
        {
            var token = _tokens[_pos];
            if (token.Kind != GizmoTokenKind.End)
                _pos++;
            return token;
        }

        private bool IsWord(string word) => Peek.Kind == GizmoTokenKind.Ident && Peek.Value == word;

        private bool IsSymbol(string symbol) => Peek.Kind == GizmoTokenKind.Symbol && Peek.Value == symbol;

        private void Expect(string word)
        {
            var token = Next();
            if (token.Value != word || token.Kind is not (GizmoTokenKind.Ident or GizmoTokenKind.Symbol))
                throw Error(token, "gizmo-script-error-expected", ("expected", word));
        }

        private string Identifier()
        {
            var token = Next();
            if (token.Kind != GizmoTokenKind.Ident || Reserved.Contains(token.Value))
                throw Error(token, "gizmo-script-error-name");
            return token.Value;
        }

        private static GizmoScriptException Error(GizmoToken token, string key, params (string, object)[] args)
        {
            var found = token.Kind == GizmoTokenKind.End ? Loc.GetString("gizmo-script-eof") : token.Value;
            var list = new List<(string, object)>(args) { ("found", found) };
            return new GizmoScriptException(token.Line, Loc.GetString(key, list.ToArray()));
        }

        private string Part(GizmoToken at, params GizmoPartRole[] roles)
        {
            var name = Identifier();
            if (!_parts.TryGetValue(name, out var role))
            {
                Errors.Add(new GizmoScriptError(at.Line, Loc.GetString("gizmo-script-error-no-part", ("part", name))));
                return name;
            }

            MarkHarm(name);
            if (roles.Length > 0 && Array.IndexOf(roles, role) < 0)
                Errors.Add(new GizmoScriptError(at.Line, Loc.GetString("gizmo-script-error-wrong-part", ("part", name))));

            return name;
        }

        public GizmoHandler Handler()
        {
            var start = Next();
            if (start.Value != "on")
                throw Error(start, "gizmo-script-error-expected", ("expected", "on"));

            var handler = new GizmoHandler { Line = start.Line };
            var ev = Next();
            switch (ev.Value)
            {
                case "start":
                    handler.Event = GizmoEventKind.Start;
                    break;
                case "tick":
                    handler.Event = GizmoEventKind.Tick;
                    break;
                case "press":
                    handler.Event = GizmoEventKind.Press;
                    handler.Target = _game ? GameKey() : Part(ev, GizmoPartRole.Button);
                    break;
                case "sense":
                    handler.Event = GizmoEventKind.Sense;
                    handler.Target = Part(ev, GizmoPartRole.Sensor);
                    break;
                case "hear":
                    handler.Event = GizmoEventKind.Hear;
                    handler.Target = Part(ev, GizmoPartRole.Microphone, GizmoPartRole.Recorder);
                    break;
                case "timer":
                    handler.Event = GizmoEventKind.Timer;
                    handler.Target = Identifier();
                    break;
                case "point" when !_game:
                    handler.Event = GizmoEventKind.Point;
                    handler.Target = Part(ev, GizmoPartRole.Pointer);
                    break;
                case "scan":
                    handler.Event = GizmoEventKind.Scan;
                    break;
                case var name when !_game && Array.IndexOf(DeviceEvents, name) >= 0:
                    handler.Event = Enum.Parse<GizmoEventKind>(name, true);
                    handler.Target = Part(ev, GizmoPartPrototype.Readable);
                    break;
                case "signal":
                    handler.Event = GizmoEventKind.Signal;
                    handler.Target = Part(ev, GizmoPartRole.Radio, GizmoPartRole.Wireless, GizmoPartRole.StationRadio, GizmoPartRole.StationLink, GizmoPartRole.Peripheral);
                    break;
                case "type":
                    handler.Event = GizmoEventKind.Type;
                    handler.Target = Part(ev, GizmoPartRole.Keyboard);
                    break;
                default:
                    throw Error(ev, "gizmo-script-error-event");
            }

            handler.Body = Body("end");
            Expect("end");
            return handler;
        }

        private List<GizmoStmt> Body(params string[] terminators)
        {
            if (++_depth > 16)
                throw Error(Peek, "gizmo-script-error-depth");

            var list = new List<GizmoStmt>();
            while (!AtEnd && !(Peek.Kind == GizmoTokenKind.Ident && Array.IndexOf(terminators, Peek.Value) >= 0))
                list.Add(Statement());

            _depth--;
            return list;
        }

        private GizmoStmt Statement()
        {
            var token = Peek;
            if (token.Kind != GizmoTokenKind.Ident)
                throw Error(token, "gizmo-script-error-statement");

            if (_game && token.Value is "sprite" or "move" or "place" or "hide" or "reveal" or "label" or "score" or "win" or "lose" or "clear")
                return GameStatement();

            switch (token.Value)
            {
                case "if":
                {
                    Next();
                    var node = new GizmoIf { Line = token.Line };
                    var condition = Expression();
                    Expect("then");
                    node.Branches.Add((condition, Body("elif", "else", "end")));
                    while (IsWord("elif"))
                    {
                        Next();
                        var elif = Expression();
                        Expect("then");
                        node.Branches.Add((elif, Body("elif", "else", "end")));
                    }

                    if (IsWord("else"))
                    {
                        Next();
                        node.Else = Body("end");
                    }

                    Expect("end");
                    return node;
                }
                case "while":
                {
                    Next();
                    var node = new GizmoWhile { Line = token.Line, Condition = Expression() };
                    node.Body = Body("end");
                    Expect("end");
                    return node;
                }
                case "repeat":
                {
                    Next();
                    var node = new GizmoRepeat { Line = token.Line, Count = Expression() };
                    node.Body = Body("end");
                    Expect("end");
                    return node;
                }
                case "break":
                    Next();
                    return new GizmoBreak { Line = token.Line };
                case "resize":
                {
                    Next();
                    Expect("(");
                    var target = Identifier();
                    Expect(",");
                    var rows = Expression();
                    GizmoExpr? cols = null;
                    if (IsSymbol(","))
                    {
                        Next();
                        cols = Expression();
                    }

                    Expect(")");
                    return new GizmoResize { Line = token.Line, Name = target, Rows = rows, Cols = cols };
                }
                case "send":
                {
                    Next();
                    var target = Part(token, GizmoPartRole.Radio, GizmoPartRole.Wireless, GizmoPartRole.StationRadio);
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Send, Target = target, Value = Expression() };
                }
                case "tune":
                {
                    Next();
                    var target = Part(token, GizmoPartRole.Radio);
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Tune, Target = target, Value = Expression() };
                }
                case "pulse":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Pulse, Target = Part(token, GizmoPartRole.StationLink) };
                case "play":
                {
                    Next();
                    var target = Part(token, GizmoPartRole.SoundBank, GizmoPartRole.Recorder);
                    GizmoExpr? sound = null;
                    if (!_parts.TryGetValue(target, out var role) || role != GizmoPartRole.Recorder)
                        sound = Expression();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Play, Target = target, Value = sound };
                }
                case "throw":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Throw, Target = Part(token, GizmoPartRole.Puller) };
                case "point":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Point, Target = Part(token, GizmoPartRole.LaserPointer) };
                case "pull":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Pull, Target = Part(token, GizmoPartRole.Puller) };
                case "release":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Release, Target = Part(token, GizmoPartRole.Puller) };
                case "door":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Door, Word = Word(DoorModes) };
                case "dispense":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Dispense };
                case "write":
                    Next();
                    return new GizmoAction
                    {
                        Line = token.Line,
                        Kind = GizmoActionKind.Write,
                        Target = Part(token, GizmoPartPrototype.Writable),
                        Key = Expression(),
                        Value = Expression(),
                    };
                case "fire":
                    Next();
                    _program.Harmful = true;
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Fire };
                case "target":
                    Next();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Target, Word = Word(TargetModes) };
                case "out":
                {
                    Next();
                    var target = Part(token);
                    if (_parts.TryGetValue(target, out var output) && !_harmful.GetValueOrDefault(target) &&
                        Array.IndexOf(GizmoPartPrototype.Writable, output) < 0)
                        Errors.Add(new GizmoScriptError(token.Line, Loc.GetString("gizmo-script-error-wrong-part", ("part", target))));
                    MarkHarm(target);
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Out, Target = target, Value = Expression() };
                }
                case "say":
                {
                    Next();
                    var target = Part(token, GizmoPartRole.Speaker, GizmoPartRole.SpeechSynthesizer);
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Say, Target = target, Value = Expression() };
                }
                case "show":
                {
                    Next();
                    var target = Part(token, GizmoPartRole.Display);
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Show, Target = target, Value = Expression() };
                }
                case "beep":
                {
                    Next();
                    if (_game)
                        return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Beep };
                    var target = Part(token, GizmoPartRole.Speaker, GizmoPartRole.SpeechSynthesizer);
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Beep, Target = target };
                }
                case "timer":
                {
                    Next();
                    var name = Identifier();
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Timer, Target = name, Value = Expression() };
                }
                case "drive":
                {
                    Next();
                    var target = Part(token, GizmoPartRole.Motor);
                    var modeToken = Next();
                    var mode = modeToken.Value switch
                    {
                        "halt" or "stop" => GizmoDriveMode.Stop,
                        "wander" => GizmoDriveMode.Wander,
                        "follow" => GizmoDriveMode.Follow,
                        "flee" => GizmoDriveMode.Flee,
                        "home" => GizmoDriveMode.Home,
                        "selected" => GizmoDriveMode.Selected,
                        "beacon" => GizmoDriveMode.Beacon,
                        "patrol" => GizmoDriveMode.Patrol,
                        "attack" => GizmoDriveMode.Attack,
                        _ => throw Error(modeToken, "gizmo-script-error-drive"),
                    };
                    if (mode == GizmoDriveMode.Attack)
                        _program.Harmful = true;
                    return new GizmoAction { Line = token.Line, Kind = GizmoActionKind.Drive, Target = target, Mode = mode };
                }
                case "stop":
                    Next();
                    return new GizmoReturn { Line = token.Line };
            }

            var name2 = Identifier();
            GizmoExpr? index = null;
            GizmoExpr? index2 = null;
            if (IsSymbol("["))
            {
                Next();
                index = Expression();
                if (IsSymbol(","))
                {
                    Next();
                    index2 = Expression();
                }

                Expect("]");
            }

            Expect("=");
            return new GizmoAssign { Line = token.Line, Name = name2, Index = index, Index2 = index2, Value = Expression() };
        }

        private string Word(string[] allowed)
        {
            var token = Next();
            if (token.Kind != GizmoTokenKind.Ident || Array.IndexOf(allowed, token.Value) < 0)
                throw Error(token, "gizmo-script-error-word", ("options", string.Join(", ", allowed)));
            return token.Value;
        }

        private GizmoStmt GameStatement()
        {
            var token = Next();
            var stmt = new GizmoGameStmt { Line = token.Line, Kind = token.Value switch
            {
                "sprite" => GizmoActionKind.Sprite,
                "move" => GizmoActionKind.Move,
                "place" => GizmoActionKind.Place,
                "hide" or "reveal" => GizmoActionKind.Shown,
                "label" => GizmoActionKind.Label,
                "score" => GizmoActionKind.Score,
                "win" or "lose" => GizmoActionKind.Finish,
                _ => GizmoActionKind.ClearLabels,
            } };
            stmt.Flag = token.Value is "reveal" or "win";
            switch (token.Value)
            {
                case "sprite":
                    stmt.Name = GameName();
                    stmt.X = Expression();
                    stmt.Y = Expression();
                    stmt.Picture = Picture();
                    break;
                case "move":
                case "place":
                    stmt.Name = GameName();
                    stmt.X = Expression();
                    stmt.Y = Expression();
                    break;
                case "hide":
                case "reveal":
                    stmt.Name = GameName();
                    break;
                case "label":
                    stmt.X = Expression();
                    stmt.Y = Expression();
                    stmt.Value = Expression();
                    break;
                case "score":
                    stmt.Value = Expression();
                    break;
            }

            return stmt;
        }

        private string GameName()
        {
            var name = Identifier();
            if (name.Length > 24)
                Errors.Add(new GizmoScriptError(Peek.Line, Loc.GetString("gizmo-script-error-name", ("found", name))));
            return name;
        }

        private string GameKey()
        {
            var token = Next();
            if (token.Kind != GizmoTokenKind.Ident || Array.IndexOf(GameKeys, token.Value) < 0)
                throw Error(token, "gizmo-script-error-word", ("options", string.Join(", ", GameKeys)));
            return token.Value;
        }

        private string Picture()
        {
            var token = Next();
            if (token.Kind != GizmoTokenKind.Ident || token.Value.Length > 32 || !_pictures.Contains(token.Value))
            {
                var shown = token.Kind == GizmoTokenKind.Ident && token.Value.Length <= 32 ? token.Value : "?";
                throw new GizmoScriptException(token.Line, Loc.GetString("gizmo-script-error-picture", ("picture", shown)));
            }

            return token.Value;
        }

        private void MarkHarm(string part)
        {
            if (_harmful.TryGetValue(part, out var harm) && harm)
                _program.Harmful = true;
        }

        private GizmoExpr Expression() => Or();

        private GizmoExpr Or()
        {
            var left = And();
            while (IsWord("or"))
            {
                var line = Next().Line;
                left = new GizmoBinary { Line = line, Op = "or", Left = left, Right = And() };
            }

            return left;
        }

        private GizmoExpr And()
        {
            var left = Not();
            while (IsWord("and"))
            {
                var line = Next().Line;
                left = new GizmoBinary { Line = line, Op = "and", Left = left, Right = Not() };
            }

            return left;
        }

        private GizmoExpr Not()
        {
            if (!IsWord("not"))
                return Comparison();

            var line = Next().Line;
            return new GizmoUnary { Line = line, Op = "not", Operand = Not() };
        }

        private GizmoExpr Comparison()
        {
            var left = Sum();
            while (Peek.Kind == GizmoTokenKind.Symbol && Peek.Value is "==" or "!=" or "<" or ">" or "<=" or ">=")
            {
                var op = Next();
                left = new GizmoBinary { Line = op.Line, Op = op.Value, Left = left, Right = Sum() };
            }

            return left;
        }

        private GizmoExpr Sum()
        {
            var left = Product();
            while (IsSymbol("+") || IsSymbol("-"))
            {
                var op = Next();
                left = new GizmoBinary { Line = op.Line, Op = op.Value, Left = left, Right = Product() };
            }

            return left;
        }

        private GizmoExpr Product()
        {
            var left = Unary();
            while (IsSymbol("*") || IsSymbol("/") || IsSymbol("%"))
            {
                var op = Next();
                left = new GizmoBinary { Line = op.Line, Op = op.Value, Left = left, Right = Unary() };
            }

            return left;
        }

        private GizmoExpr Unary()
        {
            if (!IsSymbol("-"))
                return Primary();

            var line = Next().Line;
            return new GizmoUnary { Line = line, Op = "-", Operand = Unary() };
        }

        private GizmoExpr Primary()
        {
            if (++_depth > 32)
                throw Error(Peek, "gizmo-script-error-depth");

            try
            {
                var token = Next();
                switch (token.Kind)
                {
                    case GizmoTokenKind.Number:
                        if (!double.TryParse(token.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                            throw Error(token, "gizmo-script-error-number");
                        return new GizmoLiteral { Line = token.Line, Value = new GizmoValue(number) };
                    case GizmoTokenKind.Text:
                        return new GizmoLiteral { Line = token.Line, Value = new GizmoValue(token.Value) };
                    case GizmoTokenKind.Symbol when token.Value == "(":
                    {
                        var inner = Expression();
                        Expect(")");
                        return inner;
                    }
                    case GizmoTokenKind.Ident:
                        if (token.Value == "true")
                            return new GizmoLiteral { Line = token.Line, Value = GizmoValue.One };
                        if (token.Value == "false")
                            return new GizmoLiteral { Line = token.Line, Value = GizmoValue.Zero };
                        if (_game && token.Value == "held")
                            return new GizmoCall { Line = token.Line, Name = "held", PartArg = GameKey() };
                        if (_game && token.Value == "score")
                            return new GizmoCall { Line = token.Line, Name = "score" };
                        if (Reserved.Contains(token.Value))
                            throw Error(token, "gizmo-script-error-expression");
                        if (IsSymbol("("))
                            return Call(token);
                        if (!IsSymbol("["))
                            return new GizmoVariable { Line = token.Line, Name = token.Value };
                        Next();
                        var index = Expression();
                        GizmoExpr? index2 = null;
                        if (IsSymbol(","))
                        {
                            Next();
                            index2 = Expression();
                        }

                        Expect("]");
                        return new GizmoIndex { Line = token.Line, Name = token.Value, Index = index, Index2 = index2 };
                }

                throw Error(token, "gizmo-script-error-expression");
            }
            finally
            {
                _depth--;
            }
        }

        private GizmoExpr Call(GizmoToken name)
        {
            Expect("(");
            var call = new GizmoCall { Line = name.Line, Name = name.Value };
            if (_game && name.Value is "x" or "y")
            {
                call.PartArg = GameName();
                Expect(")");
                return call;
            }

            if (_game && name.Value == "hit")
            {
                call.PartArg = GameName();
                Expect(",");
                call.Extra = GameName();
                Expect(")");
                return call;
            }

            if (Array.IndexOf(Functions, name.Value) < 0)
                throw Error(name, "gizmo-script-error-function");

            if (name.Value is "in" or "read")
            {
                call.PartArg = Part(name, GizmoPartPrototype.Readable);
                if (IsSymbol(","))
                {
                    Next();
                    call.Args.Add(Expression());
                }
            }
            else if (!IsSymbol(")"))
            {
                call.Args.Add(Expression());
                while (IsSymbol(","))
                {
                    Next();
                    call.Args.Add(Expression());
                    if (call.Args.Count > 4)
                        throw Error(Peek, "gizmo-script-error-expression");
                }
            }

            Expect(")");
            return call;
        }
    }
}

public sealed class GizmoInterpreter
{
    public const int OpBudget = 4000;
    public const int MaxLoop = 64;
    public const int MaxVariables = 64;
    public const int MaxText = 256;

    private readonly IGizmoHost _host;
    public readonly Dictionary<string, GizmoValue> Variables = new();
    private int _budget;
    private readonly Dictionary<(GizmoEventKind, string), List<GizmoHandler>> _handlers = new();
    public int VariableLimit = MaxVariables;
    public int Spent => OpBudget - _budget;
    private int _loops;

    public GizmoInterpreter(GizmoProgram program, IGizmoHost host)
    {
        _host = host;
        foreach (var handler in program.Handlers)
        {
            var key = (handler.Event, handler.Target);
            if (!_handlers.TryGetValue(key, out var handlers))
                _handlers[key] = handlers = new();
            handlers.Add(handler);
        }
    }

    public bool Has(GizmoEventKind kind, string target = "") => _handlers.ContainsKey((kind, target));

    public GizmoScriptError? Fire(GizmoEventKind kind, string target = "", int budget = OpBudget)
    {
        _budget = Math.Min(budget, OpBudget);
        if (!_handlers.TryGetValue((kind, target), out var handlers))
            return null;

        foreach (var handler in handlers)
        {
            try
            {
                Run(handler.Body);
            }
            catch (ReturnSignal)
            {
            }
            catch (BreakSignal)
            {
                return new GizmoScriptError(0, Loc.GetString("gizmo-script-error-break"));
            }
            catch (GizmoScriptException e)
            {
                return new GizmoScriptError(e.Line, e.Message);
            }
        }

        return null;
    }

    private sealed class ReturnSignal : Exception
    {
    }

    private sealed class BreakSignal : Exception
    {
    }

    private void Spend(int line)
    {
        if (--_budget < 0)
            throw new GizmoScriptException(line, Loc.GetString("gizmo-script-error-budget"));
    }

    private void Run(List<GizmoStmt> body)
    {
        foreach (var stmt in body)
        {
            Spend(stmt.Line);
            switch (stmt)
            {
                case GizmoResize resize:
                    if (Variables.TryGetValue(resize.Name, out var resizing) && resizing.List is { } resized)
                    {
                        if (resize.Cols == null)
                            resized.Resize(Dim(Eval(resize.Rows).AsNumber()), 0, 1);
                        else
                            resized.Resize(Dim(Eval(resize.Rows).AsNumber()), Dim(Eval(resize.Cols).AsNumber()), 2);
                    }
                    break;
                case GizmoAssign assign when assign.Index != null:
                {
                    double? column = null;
                    if (assign.Index2 != null)
                        column = Eval(assign.Index2).AsNumber();
                    if (Variables.TryGetValue(assign.Name, out var box) && box.List is { } list &&
                        TrySlot(list, Eval(assign.Index).AsNumber(), column, out var slot))
                        list.Cells[slot] = Scalar(Eval(assign.Value));
                    break;
                }
                case GizmoAssign assign:
                    if (!Variables.ContainsKey(assign.Name) && Variables.Count >= VariableLimit)
                        throw new GizmoScriptException(stmt.Line, Loc.GetString("gizmo-script-error-variables"));
                    Variables[assign.Name] = Eval(assign.Value);
                    break;
                case GizmoIf branch:
                {
                    var taken = false;
                    foreach (var (condition, list) in branch.Branches)
                    {
                        if (!Eval(condition).Truthy)
                            continue;
                        Run(list);
                        taken = true;
                        break;
                    }

                    if (!taken && branch.Else != null)
                        Run(branch.Else);
                    break;
                }
                case GizmoAction action:
                    Act(action);
                    break;
                case GizmoGameStmt game:
                    ActGame(game);
                    break;
                case GizmoWhile loop:
                    RunWhile(loop);
                    break;
                case GizmoRepeat loop:
                    RunRepeat(loop);
                    break;
                case GizmoBreak:
                    if (_loops == 0)
                        throw new GizmoScriptException(stmt.Line, Loc.GetString("gizmo-script-error-break"));
                    throw new BreakSignal();
                case GizmoReturn:
                    throw new ReturnSignal();
            }
        }
    }

    private void RunWhile(GizmoWhile loop)
    {
        _loops++;
        try
        {
            var spins = 0;
            while (Eval(loop.Condition).Truthy)
            {
                if (++spins > MaxLoop)
                    throw new GizmoScriptException(loop.Line, Loc.GetString("gizmo-script-error-loop", ("max", MaxLoop)));
                try
                {
                    Run(loop.Body);
                }
                catch (BreakSignal)
                {
                    break;
                }
            }
        }
        finally
        {
            _loops--;
        }
    }

    private void RunRepeat(GizmoRepeat loop)
    {
        var raw = Eval(loop.Count).AsNumber();
        var times = double.IsFinite(raw) ? (int) Math.Clamp(Math.Floor(raw), 0, MaxLoop) : 0;
        _loops++;
        try
        {
            for (var i = 0; i < times; i++)
            {
                try
                {
                    Run(loop.Body);
                }
                catch (BreakSignal)
                {
                    break;
                }
            }
        }
        finally
        {
            _loops--;
        }
    }

    private void Act(GizmoAction action)
    {
        switch (action.Kind)
        {
            case GizmoActionKind.Out:
                _host.Output(action.Target, Eval(action.Value!));
                break;
            case GizmoActionKind.Say:
                _host.Say(action.Target, Clip(Eval(action.Value!).ToString()));
                break;
            case GizmoActionKind.Show:
                _host.Show(action.Target, Clip(Eval(action.Value!).ToString()));
                break;
            case GizmoActionKind.Beep:
                _host.Beep(action.Target);
                break;
            case GizmoActionKind.Timer:
                _host.SetTimer(action.Target, Math.Clamp(Eval(action.Value!).AsNumber(), 0.1, 3600));
                break;
            case GizmoActionKind.Drive:
                _host.Drive(action.Target, action.Mode);
                break;
            case GizmoActionKind.Send:
                _host.Send(action.Target, Clip(Eval(action.Value!).ToString()));
                break;
            case GizmoActionKind.Tune:
                _host.Tune(action.Target, Eval(action.Value!).AsNumber());
                break;
            case GizmoActionKind.Pulse:
                _host.Pulse(action.Target);
                break;
            case GizmoActionKind.Play:
                _host.Play(action.Target, action.Value == null ? "" : Eval(action.Value).ToString());
                break;
            case GizmoActionKind.Throw:
                _host.Throw(action.Target);
                break;
            case GizmoActionKind.Point:
                _host.Point(action.Target);
                break;
            case GizmoActionKind.Pull:
                _host.Pull(action.Target, true);
                break;
            case GizmoActionKind.Release:
                _host.Pull(action.Target, false);
                break;
            case GizmoActionKind.Door:
                _host.Door(action.Word);
                break;
            case GizmoActionKind.Dispense:
                _host.Dispense();
                break;
            case GizmoActionKind.Write:
                _host.Write(action.Target, Eval(action.Key!).ToString(), Eval(action.Value!));
                break;
            case GizmoActionKind.Fire:
                _host.Fire();
                break;
            case GizmoActionKind.Target:
                _host.Target(action.Word);
                break;
        }
    }

    private void ActGame(GizmoGameStmt action)
    {
        if (_host is not IGizmoGameHost game)
            return;

        double Axis(GizmoExpr? expr) => expr == null ? 0 : Eval(expr).AsNumber();
        switch (action.Kind)
        {
            case GizmoActionKind.Sprite:
                game.Sprite(action.Name, Axis(action.X), Axis(action.Y), action.Picture);
                break;
            case GizmoActionKind.Move:
                game.Move(action.Name, Axis(action.X), Axis(action.Y));
                break;
            case GizmoActionKind.Place:
                game.Place(action.Name, Axis(action.X), Axis(action.Y));
                break;
            case GizmoActionKind.Shown:
                game.Shown(action.Name, action.Flag);
                break;
            case GizmoActionKind.Label:
                game.Label(Axis(action.X), Axis(action.Y), Clip(Eval(action.Value!).ToString()));
                break;
            case GizmoActionKind.ClearLabels:
                game.ClearLabels();
                break;
            case GizmoActionKind.Score:
                game.AddScore((int) Math.Clamp(Axis(action.Value), -100, 100));
                break;
            case GizmoActionKind.Finish:
                game.Finish(action.Flag);
                break;
        }
    }

    private static string Clip(string text) => text.Length > MaxText ? text[..MaxText] : text;

    private const double MaxNumber = 1000000;

    private GizmoValue Eval(GizmoExpr expr)
    {
        return Limit(EvalRaw(expr));
    }

    private static GizmoValue Limit(GizmoValue value)
    {
        if (value.List != null)
            return value;

        if (value.IsText)
        {
            var text = value.Text ?? "";
            if (text.Length > MaxText)
                text = text[..MaxText];
            return new GizmoValue(text);
        }

        var number = value.Number;
        if (!double.IsFinite(number))
            return GizmoValue.Zero;
        if (number > MaxNumber)
            number = MaxNumber;
        if (number < -MaxNumber)
            number = -MaxNumber;
        return new GizmoValue(number);
    }

    private GizmoValue EvalRaw(GizmoExpr expr)
    {
        Spend(expr.Line);
        switch (expr)
        {
            case GizmoLiteral literal:
                return literal.Value;
            case GizmoVariable variable:
                if (Variables.TryGetValue(variable.Name, out var stored))
                    return stored;
                return variable.Name is "heard" or "signal" or "typed" or "scanned" ? new GizmoValue("") : GizmoValue.Zero;
            case GizmoIndex index:
            {
                if (!Variables.TryGetValue(index.Name, out var box) || box.List is not { } list)
                    return GizmoValue.Zero;
                var column = index.Index2 == null ? (double?) null : Eval(index.Index2).AsNumber();
                return TrySlot(list, Eval(index.Index).AsNumber(), column, out var slot) ? list.Cells[slot] : GizmoValue.Zero;
            }
            case GizmoUnary unary:
            {
                var value = Eval(unary.Operand);
                return unary.Op == "not" ? Bool(!value.Truthy) : new GizmoValue(-value.AsNumber());
            }
            case GizmoBinary binary:
                return Binary(binary);
            case GizmoCall call:
                return Call(call);
        }

        return GizmoValue.Zero;
    }

    private GizmoValue Binary(GizmoBinary binary)
    {
        if (binary.Op == "and")
            return Bool(Eval(binary.Left).Truthy && Eval(binary.Right).Truthy);
        if (binary.Op == "or")
            return Bool(Eval(binary.Left).Truthy || Eval(binary.Right).Truthy);

        var left = Eval(binary.Left);
        var right = Eval(binary.Right);
        if (binary.Op == "+" && (left.IsText || right.IsText))
            return new GizmoValue(Clip(left + right.ToString()));

        if (binary.Op is "==" or "!=")
        {
            var equal = left.List != null || right.List != null
                ? left.List != null && right.List != null && left.List.Same(right.List)
                : left.IsText || right.IsText
                    ? left.ToString() == right.ToString()
                    : Math.Abs(left.Number - right.Number) < 1e-9;
            return Bool(binary.Op == "==" ? equal : !equal);
        }

        var a = left.AsNumber();
        var b = right.AsNumber();
        return binary.Op switch
        {
            "+" => new GizmoValue(a + b),
            "-" => new GizmoValue(a - b),
            "*" => new GizmoValue(a * b),
            "/" => Math.Abs(b) < double.Epsilon ? GizmoValue.Zero : new GizmoValue(a / b),
            "%" => Math.Abs(b) < double.Epsilon ? GizmoValue.Zero : new GizmoValue(a % b),
            "<" => Bool(a < b),
            ">" => Bool(a > b),
            "<=" => Bool(a <= b),
            ">=" => Bool(a >= b),
            _ => GizmoValue.Zero,
        };
    }

    private GizmoValue Call(GizmoCall call)
    {
        var args = call.Args.Count == 0 ? Array.Empty<GizmoValue>() : new GizmoValue[call.Args.Count];
        for (var i = 0; i < args.Length; i++)
            args[i] = Eval(call.Args[i]);

        double N(int i) => i < args.Length ? args[i].AsNumber() : 0;
        string S(int i) => i < args.Length ? args[i].ToString() : "";
        GizmoValue T(string text) => new(Clip(text));
        List<string> L(int i) => S(i).Length == 0 ? new List<string>() : new List<string>(S(i).Split(','));

        switch (call.Name)
        {
            case "held":
                return _host is IGizmoGameHost held && held.Held(call.PartArg ?? "") ? GizmoValue.One : GizmoValue.Zero;
            case "hit":
                return _host is IGizmoGameHost hit && hit.Hit(call.PartArg ?? "", call.Extra ?? "") ? GizmoValue.One : GizmoValue.Zero;
            case "x":
                return new GizmoValue(_host is IGizmoGameHost px ? px.X(call.PartArg ?? "") : 0);
            case "y":
                return new GizmoValue(_host is IGizmoGameHost py ? py.Y(call.PartArg ?? "") : 0);
            case "score":
                return new GizmoValue(_host is IGizmoGameHost scored ? scored.Score : 0);
            case "in":
                return new GizmoValue(_host.ReadInput(call.PartArg ?? ""));
            case "read":
                return _host.Read(call.PartArg ?? "", S(0));
            case "rand":
                return new GizmoValue(args.Length >= 2 ? _host.Random(N(0), N(1)) : _host.Random(0, 1));
            case "time":
                return new GizmoValue(_host.Time);
            case "abs":
                return new GizmoValue(Math.Abs(N(0)));
            case "round":
                return new GizmoValue(Math.Round(N(0)));
            case "floor":
                return new GizmoValue(Math.Floor(N(0)));
            case "ceil":
                return new GizmoValue(Math.Ceiling(N(0)));
            case "sqrt":
                return new GizmoValue(Math.Sqrt(Math.Max(0, N(0))));
            case "sin":
                return new GizmoValue(Math.Sin(N(0) * Math.PI / 180));
            case "cos":
                return new GizmoValue(Math.Cos(N(0) * Math.PI / 180));
            case "atan2":
                return new GizmoValue(Math.Atan2(N(0), N(1)) * 180 / Math.PI);
            case "min":
                return new GizmoValue(Math.Min(N(0), N(1)));
            case "max":
                return new GizmoValue(Math.Max(N(0), N(1)));
            case "len":
                if (args.Length > 0 && args[0].List is { } counted)
                    return new GizmoValue(counted.Length);
                return new GizmoValue(S(0).Length);
            case "array":
            {
                var rows = Dim(N(0));
                if (args.Length < 2)
                    return new GizmoValue(new GizmoArray(rows, 0, 1));
                return new GizmoValue(new GizmoArray(rows, Dim(N(1)), 2));
            }
            case "rows":
                return new GizmoValue(args.Length > 0 && args[0].List is { } rowList ? rowList.Rows : 0);
            case "cols":
                return new GizmoValue(args.Length > 0 && args[0].List is { } colList ? colList.Cols : 0);
            case "rank":
                return new GizmoValue(args.Length > 0 && args[0].List is { } ranked ? ranked.Rank : 0);
            case "resize":
            {
                if (args.Length == 0 || args[0].List is not { } list)
                    return GizmoValue.Zero;
                if (args.Length < 3)
                    list.Resize(Dim(N(1)), 0, 1);
                else
                    list.Resize(Dim(N(1)), Dim(N(2)), 2);
                return args[0];
            }
            case "upper":
                return T(S(0).ToUpperInvariant());
            case "lower":
                return T(S(0).ToLowerInvariant());
            case "contains":
                return Bool(S(1).Length > 0 && S(0).Contains(S(1), StringComparison.OrdinalIgnoreCase));
            case "replace":
                return S(1).Length == 0 ? T(S(0)) : T(S(0).Replace(S(1), S(2)));
            case "sub":
            {
                var text = S(0);
                var start = Math.Clamp((int) N(1), 0, text.Length);
                var length = args.Length >= 3 ? Math.Clamp((int) N(2), 0, text.Length - start) : text.Length - start;
                return T(text.Substring(start, length));
            }
            case "num":
                return new GizmoValue(args.Length > 0 ? args[0].AsNumber() : 0);
            case "str":
                return T(S(0));
            case "split":
            {
                var separator = S(1).Length > 0 ? S(1) : " ";
                var parts = S(0).Split(separator);
                var index = (int) N(2);
                return index >= 0 && index < parts.Length ? T(parts[index]) : new GizmoValue("");
            }
            case "count":
                return new GizmoValue(L(0).Count);
            case "item":
            {
                var list = L(0);
                var index = (int) N(1);
                return index >= 0 && index < list.Count ? T(list[index]) : new GizmoValue("");
            }
            case "push":
            {
                var list = L(0);
                if (list.Count < 64)
                    list.Add(S(1).Replace(",", ""));
                return T(string.Join(",", list));
            }
            case "find":
                return new GizmoValue(L(0).IndexOf(S(1)));
            case "bin":
                return T(ToBinary((long) Math.Clamp(N(0), 0, int.MaxValue)));
            case "hex":
                return T(((long) Math.Clamp(N(0), 0, int.MaxValue)).ToString("X"));
            case "fromhex":
                return new GizmoValue(long.TryParse(S(0), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) ? hex : 0);
        }

        return GizmoValue.Zero;
    }

    private static GizmoValue Scalar(GizmoValue value)
    {
        return value.List != null ? GizmoValue.Zero : Limit(value);
    }

    private static int Dim(double value)
    {
        if (!double.IsFinite(value) || value <= 0)
            return 0;
        if (value > GizmoArray.MaxCells)
            return GizmoArray.MaxCells;
        return (int) Math.Floor(value);
    }

    private static int Coord(double value)
    {
        if (!double.IsFinite(value) || value < 0 || value >= GizmoArray.MaxCells)
            return -1;
        return (int) Math.Floor(value);
    }

    private static bool TrySlot(GizmoArray list, double rowValue, double? columnValue, out int slot)
    {
        slot = 0;
        var row = Coord(rowValue);
        if (list.Rank != 2)
        {
            if (columnValue != null || row < 0 || row >= list.Cells.Length)
                return false;
            slot = row;
            return true;
        }

        var col = columnValue == null ? -1 : Coord(columnValue.Value);
        if (row < 0 || col < 0 || row >= list.Rows || col >= list.Cols)
            return false;
        slot = row * list.Cols + col;
        return slot >= 0 && slot < list.Cells.Length;
    }

    private static GizmoValue Bool(bool value) => value ? GizmoValue.One : GizmoValue.Zero;

    private static string ToBinary(long value)
    {
        if (value <= 0)
            return "0";

        var text = "";
        var bits = (ulong) value;
        while (bits > 0)
        {
            text = ((bits & 1) == 1 ? "1" : "0") + text;
            bits >>= 1;
        }

        return text;
    }
}
