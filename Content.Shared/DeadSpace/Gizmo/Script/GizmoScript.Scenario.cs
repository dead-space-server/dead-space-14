// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Arcade;

namespace Content.Shared.DeadSpace.Gizmo.Script;

public sealed partial class GizmoInterpreter
{
    internal sealed record ArcadeState(string State, Dictionary<string, string> Systems,
        Dictionary<string, double> Delayed, Dictionary<int, string> Previous,
        Dictionary<int, double> LastReadings, Dictionary<int, double> NextWatch);

    internal ArcadeState SaveArcadeState() => new(ActiveState, new(_systems), new(_delayed), new(_previous),
        new(_lastReading), new(_nextWatch));

    internal void RestoreArcadeState(ArcadeState state)
    {
        ActiveState = state.State;
        foreach (var (id, value) in state.Systems)
            _systems[id] = value;
        foreach (var (id, value) in state.Delayed)
            _delayed[id] = value;
        foreach (var (id, value) in state.Previous)
            _previous[id] = value;
        foreach (var (id, value) in state.LastReadings)
            _lastReading[id] = value;
        foreach (var (id, value) in state.NextWatch)
            _nextWatch[id] = value;
    }
}

internal sealed class GizmoScenarioAction : GizmoStmt
{
    public string Verb = "";
    public string Pattern = "";
    public string Target = "";
    public GizmoExpr? Value;
    public GizmoExpr? Y;
    public GizmoExpr? Third;
    public GizmoExpr? Fourth;
    public bool IsBoard;
}

public static partial class GizmoParser
{
    private sealed partial class State
    {
        private GizmoStmt? ScenarioStatement(GizmoToken token)
        {
            if (_tokens[_pos + 1].Value == "=")
                return null;
            var instruction = new GizmoScenarioAction { Line = token.Line, Verb = token.Value };
            switch (token.Value)
            {
                case "construct" or "choose" or "demolish" or "turn" or "terrain" or "putcargo" or "sendcargo"
                    or "pathto" or "halt" or "moveunit" or "focus" or "funds" or "setvalue" when Scenario?.Top != null:
                    Next();
                    instruction.IsBoard = true;
                    if (token.Value is "construct" or "choose")
                    {
                        var type = Next();
                        if (!Scenario.Top.Names.ContainsKey(type.Value))
                            throw Error(type, "gizmo-map-error-symbol");
                        instruction.Target = type.Value;
                        if (token.Value == "choose")
                            return instruction;
                    }
                    instruction.Value = Expression();
                    if (token.Value != "funds")
                        instruction.Y = Expression();
                    if (token.Value is not ("demolish" or "focus" or "funds" or "halt"))
                        instruction.Third = Expression();
                    if (token.Value == "pathto")
                        instruction.Fourth = Expression();
                    return instruction;
                case "sound":
                    Next();
                    var audio = Next();
                    if (audio.Kind != GizmoTokenKind.Ident || GizmoAudioCatalog.Find(audio.Value) == 0)
                        throw Error(audio, "gizmo-audio-invalid");
                    instruction.Target = audio.Value;
                    instruction.Value = Peek.Kind == GizmoTokenKind.Number || IsSymbol("(") || IsSymbol("-")
                        ? Expression()
                        : new GizmoLiteral { Line = token.Line, Value = new GizmoValue(80) };
                    return instruction;
                case "travel":
                    Next();
                    var stage = Next();
                    if (stage.Kind is not (GizmoTokenKind.Ident or GizmoTokenKind.Number))
                        throw Error(stage, "gizmo-campaign-route");
                    Scenario!.Routes.TryAdd(stage.Value, stage.Line);
                    instruction.Target = stage.Value;
                    return instruction;
                case "checkpoint":
                    Next();
                    return instruction;
                case "ending" or "message" or "damage" or "heal" or "score" or "armor" or "ammo":
                    Next();
                    instruction.Value = Expression();
                    return instruction;
                case "win" or "lose":
                    Next();
                    return instruction;
                case "behave":
                    Next();
                    var unit = Next();
                    Scenario!.Check("behave", unit.Value, unit.Line);
                    var mode = Next();
                    if (mode.Value is not ("hunt" or "guard" or "flee" or "passive" or "patrol"))
                        throw Error(mode, "gizmo-map-error-format");
                    instruction.Target = unit.Value;
                    instruction.Value = new GizmoLiteral { Line = mode.Line, Value = new GizmoValue(mode.Value) };
                    return instruction;
                case "attack" or "dash":
                    Next();
                    var attacker = Next();
                    Scenario!.Check(token.Value, attacker.Value, attacker.Line);
                    instruction.Target = attacker.Value;
                    instruction.Pattern = token.Value == "dash" ? "dash" : Next().Value;
                    if (instruction.Pattern is not ("projectile" or "beam" or "shockwave" or "blast" or "dash"))
                        throw Error(token, "gizmo-map-error-format");
                    instruction.Value = Expression();
                    instruction.Y = Expression();
                    return instruction;
                case "jump" or "shield" or "scale" or "summon" or "destroy":
                case "speed" or "power" or "reach" or "delay" or "steer":
                case "fx" or "light" or "lock" or "unlock" or "open" or "close" or "spawn" or "hide" or "give" or "take":
                    Next();
                    var key = Next();
                    Scenario!.Check(token.Value, key.Value, key.Line);
                    instruction.Target = key.Value;
                    if (token.Value is "jump" or "shield" or "scale" or "light" or "fx" or "speed" or "power" or "reach" or "delay" or "steer")
                        instruction.Value = Expression();
                    if (token.Value is "fx" or "steer")
                        instruction.Y = Expression();
                    return instruction;
                case "sprite" or "move" or "place" or "reveal" or "label" or "clear":
                    throw Error(token, "gizmo-script-error-statement");
                default:
                    return null;
            }
        }
    }
}
