// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DeadSpace.Gizmo.Components;
using NUnit.Framework;
using Robust.Shared.Analyzers;
using Robust.Shared.IoC;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
[TestOf(typeof(GizmoParser))]
[TestOf(typeof(GizmoNetlist))]
public sealed class GizmoScriptTest : ContentUnitTest
{
    private const string Prototypes = @"
- type: gizmoPart
  id: TestBattery
  name: test
  prefix: bat
  item: Nothing
  role: Battery
  width: 2
  height: 1
  pins:
  - { name: ""+"", kind: Positive, x: 0, y: 0 }
  - { name: ""-"", kind: Negative, x: 1, y: 0 }

- type: gizmoPart
  id: TestLight
  name: test
  prefix: light
  item: Nothing
  role: Light
  width: 3
  height: 1
  pins:
  - { name: s, kind: Signal, x: 0, y: 0 }
  - { name: ""+"", kind: Positive, x: 1, y: 0 }
  - { name: ""-"", kind: Negative, x: 2, y: 0 }

- type: gizmoPart
  id: TestButton
  name: test
  prefix: button
  item: Nothing
  role: Button
  width: 2
  height: 2
  pins:
  - { name: ""+"", kind: Positive, x: 0, y: 0 }
  - { name: s, kind: Signal, x: 1, y: 1 }

- type: gizmoPart
  id: TestDisplay
  name: test
  prefix: display
  item: Nothing
  role: Display
  width: 3
  height: 2
  pins:
  - { name: s, kind: Signal, x: 0, y: 1 }
";

    private static readonly ProtoId<GizmoPartPrototype> TestLightId = "TestLight";
    private IPrototypeManager _proto;

    [Virtual]
    private class Host : IGizmoHost
    {
        public readonly List<string> Log = new();
        public readonly Dictionary<string, double> Inputs = new();

        public double Time { get; set; }
        public double Random(double min, double max) => min;
        public double ReadInput(string part) => Inputs.GetValueOrDefault(part);
        public void Output(string part, GizmoValue value) => Log.Add($"out {part} {value}");
        public void Say(string part, string text) => Log.Add($"say {part} {text}");
        public void Show(string part, string text) => Log.Add($"show {part} {text}");
        public void Beep(string part) => Log.Add($"beep {part}");
        public void SetTimer(string name, double seconds) => Log.Add($"timer {name} {seconds}");
        public void Drive(string part, GizmoDriveMode mode) => Log.Add($"drive {part} {mode}");
        public GizmoValue Read(string part, string field) => Inputs.TryGetValue(part, out var value) ? new(value) : new($"{part}:{field}");
        public void Send(string part, string text) => Log.Add($"send {part} {text}");
        public void Tune(string part, double frequency) => Log.Add($"tune {part} {frequency}");
        public void Pulse(string part) => Log.Add($"pulse {part}");
        public void Play(string part, string sound) => Log.Add($"play {part} {sound}");
        public void Point(string part) => Log.Add($"point {part}");
        public void Pull(string part, bool start) => Log.Add($"pull {part} {start}");
        public void Door(string mode) => Log.Add($"door {mode}");
        public void Dispense() => Log.Add("dispense");
        public void Fire() => Log.Add("fire");
        public void Target(string mode) => Log.Add($"target {mode}");
        public void Throw(string part) => Log.Add($"throw {part}");
    }

    private sealed class LineHost : Host, IGizmoAutomation
    {
        public string State = "missing:Steel";
        public int Batches;
        public bool Exists(Robust.Shared.GameObjects.EntityUid id) => false;

        public GizmoValue Execute(string command, GizmoValue[] args)
        {
            if (command != "machine")
                return GizmoValue.Zero;
            switch (args[0].ToString())
            {
                case "state":
                    return new GizmoValue(State);
                case "batch":
                    Assert.That(args[1].ToString(), Is.EqualTo("Wrench"));
                    Assert.That(State, Is.EqualTo("idle"));
                    Batches++;
                    State = "running";
                    return GizmoValue.One;
                default:
                    return GizmoValue.Zero;
            }
        }
    }

    [Test]
    public void ProductionPanelWaitsForMaterialsAndDoesNotRepeatAnOrder()
    {
        var program = GizmoParser.Parse(GizmoExamples.Library["line"].Source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty, string.Join("\n", errors));
        var host = new LineHost();
        var vm = new GizmoInterpreter(program, host);
        void Run(string state)
        {
            host.State = state;
            for (var i = 0; i < 9; i++)
            {
                host.Time++;
                Assert.That(vm.Fire(GizmoEventKind.Tick, ""), Is.Null);
            }
        }
        Assert.That(vm.Fire(GizmoEventKind.Start, ""), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Click, "request"), Is.Null);
        Run("missing:Steel");
        Assert.That(host.Batches, Is.Zero);
        Assert.That(vm.Variables["status"].ToString(), Is.EqualTo("Нужна сталь"));
        Run("blocked");
        Assert.That(host.Batches, Is.Zero);
        Run("idle");
        Assert.That(host.Batches, Is.EqualTo(1));
        Assert.That(vm.Fire(GizmoEventKind.Click, "request"), Is.Null);
        Run("blocked");
        Run("idle");
        Assert.That(host.Batches, Is.EqualTo(1));
        Assert.That(vm.Fire(GizmoEventKind.Click, "request"), Is.Null);
        Run("idle");
        Assert.That(host.Batches, Is.EqualTo(2));
    }

    [OneTimeSetUp]
    public void Setup()
    {
        IoCManager.Resolve<ISerializationManager>().Initialize();
        _proto = IoCManager.Resolve<IPrototypeManager>();
        _proto.Initialize();
        _proto.LoadString(Prototypes);
        _proto.ResolveResults();
    }

    private static readonly Dictionary<string, GizmoPartRole> Parts = new()
    {
        ["button1"] = GizmoPartRole.Button,
        ["light1"] = GizmoPartRole.Light,
        ["speaker1"] = GizmoPartRole.Speaker,
        ["motor1"] = GizmoPartRole.Motor,
        ["shock1"] = GizmoPartRole.Shocker,
        ["radio1"] = GizmoPartRole.Radio,
        ["gps1"] = GizmoPartRole.Gps,
        ["link1"] = GizmoPartRole.StationLink,
        ["kb1"] = GizmoPartRole.Keyboard,
    };

    [TestCase("on start\n  n = num(read(mem1, \"issues\"))\n  show display1 n\nend\n\non press button1\n  n = n + 1\n  write mem1 \"issues\" n\n  show display1 n\nend")]
    [TestCase("on start\n  write atmos1 \"field\" \"pressure\"\n  write atmos1 \"low\" 70\n  write atmos1 \"high\" 90\n  write light1 \"color\" \"#ff8040\"\nend\non change atmos1\n  out light1 value\n  if value then\n    send radio1 \"LOW\"\n  else\n    send radio1 \"OK\"\n  end\nend")]
    [TestCase("on start\n  write radio1 \"address\" \"desk\"\nend\non signal radio1\n  who = read(radio1, \"sender\")\n  show display1 who + \" \" + signal\n  if signal == \"LOW\" then\n    write radio1 \"to\" who\n    send radio1 \"ACK\"\n    write radio1 \"to\" \"\"\n  end\nend")]
    [TestCase("on start\n  out arm1 \"west\"\nend\non tick\n  if not read(arm1,\"busy\") then\n    if read(arm1,\"holding\") then\n      if read(arm1,\"direction\") == \"east\" then\n        out arm1 \"drop\"\n      else\n        out arm1 \"east\"\n      end\n    elif read(arm1,\"direction\") == \"west\" then\n      if read(detect1,\"occupied\") then\n        out arm1 \"take\"\n      end\n    else\n      out arm1 \"west\"\n    end\n  end\nend\non grabbed arm1\n  out light1 0\n  out arm1 \"east\"\nend\non released arm1\n  out arm1 \"west\"\nend\non failed arm1\n  out light1 1\nend")]
    [TestCase("on start\n  out arm1 \"west\"\nend\non enter detect1\n  if read(arm1,\"direction\") == \"west\" then\n    out belt1 \"stop\"\n    out arm1 \"grab\"\n  end\nend\non grabbed arm1\n  out arm1 \"east\"\nend\non rotated arm1\n  if read(arm1,\"holding\") then\n    out arm1 \"insert\"\n  else\n    out belt1 \"forward\"\n  end\nend\non released arm1\n  out arm1 \"west\"\nend\non failed arm1\n  show display1 read(arm1,\"error\")\nend")]
    [TestCase("on press button1\n  target critical\n  if read(health1,\"crit\") then\n    drive motor1 selected\n  else\n    show display1 \"No patient\"\n  end\nend\non arrive motor1\n  drive motor1 stop\n  beep speaker1\nend\non lost motor1\n  show display1 \"Target lost\"\nend")]
    [TestCase("on start\n  show display1 \"WAIT\"\nend\non change gateand1\n  out light1 value\n  if value then\n    show display1 \"READY\"\n  else\n    show display1 \"WAIT\"\n  end\nend")]
    public void TextbookExamplesCompile(string source)
    {
        var roles = new Dictionary<string, GizmoPartRole>
        {
            ["arm1"] = GizmoPartRole.Arm,
            ["atmos1"] = GizmoPartRole.AtmosSensor,
            ["belt1"] = GizmoPartRole.Conveyor,
            ["button1"] = GizmoPartRole.Button,
            ["detect1"] = GizmoPartRole.Presence,
            ["display1"] = GizmoPartRole.Display,
            ["gateand1"] = GizmoPartRole.AndGate,
            ["health1"] = GizmoPartRole.HealthScanner,
            ["light1"] = GizmoPartRole.Light,
            ["mem1"] = GizmoPartRole.Eeprom,
            ["motor1"] = GizmoPartRole.Motor,
            ["radio1"] = GizmoPartRole.Radio,
            ["speaker1"] = GizmoPartRole.Speaker,
        };
        GizmoParser.Parse(source, roles, new Dictionary<string, bool>(), out var errors);
        Assert.That(errors, Is.Empty, string.Join("\n", errors));
    }

    [Test]
    public void FunctionalPanelChecksLiveConditionsAndChoices()
    {
        const string layout = """
            <screen>
              <grid cols="3">
                <readout value="{p}" unit="kPa"/>
                <lamp value="{alarm}" equals="red">SOS</lamp>
                <log lines="4" value="{event}"/>
              </grid>
              <when value="{open}">
                <when value="{mode}" equals="auto">
                  <list id="pick" value="{jobs}"/>
                </when>
              </when>
              <row weights="2,1">
                <number id="depth" min="-50" max="40"/>
                <stepper id="rate" min="1" step="3" max="9"/>
              </row>
              <tabs id="tab" options="A|B"/>
              <keypad id="code"/>
              <dpad id="pilot"/>
            </screen>
            """;
        Assert.That(GizmoLayout.TryParse(layout, out var panel, out _), Is.True);
        var values = new Dictionary<string, string>
        {
            ["jobs"] = "One|Two|Two", ["open"] = "0", ["mode"] = "auto",
            ["p"] = "20", ["alarm"] = "red",
        };
        string Read(string key) => values.GetValueOrDefault(key, "");
        bool Accept(string id, string text) => panel.Inputs[id].Accepts(text, Read);
        Assert.That(GizmoWallFace.Read(panel, "", Read)?.Value, Is.EqualTo("20 kPa"));
        Assert.That(Accept("pick", "One"), Is.False);
        values["open"] = "1";
        Assert.That(Accept("pick", "One"), Is.True);
        values["jobs"] = "Two";
        Assert.That(Accept("pick", "One"), Is.False);
        Assert.That(Accept("pick", "Two"), Is.True);
        values["mode"] = "manual";
        Assert.That(Accept("pick", "Two"), Is.False);
        Assert.That(Accept("tab", "B"), Is.True);
        Assert.That(Accept("tab", "C"), Is.False);
        Assert.That(Accept("pilot", "stop"), Is.True);
        Assert.That(Accept("pilot", "halt"), Is.False);
        Assert.That(Accept("code", "enter"), Is.True);
        Assert.That(Accept("code", "99"), Is.False);
        Assert.That(Accept("depth", "-50"), Is.True);
        Assert.That(Accept("depth", "-51"), Is.False);
        Assert.That(Accept("rate", "7"), Is.True);
        Assert.That(Accept("rate", "8"), Is.False);
        Assert.That(Accept("rate", "10"), Is.False);
        Assert.That(GizmoWidget.Items("1|2|3|4|5|6|7|8|9"), Has.Length.EqualTo(8));
        Assert.That(GizmoWidget.Items("A|A||B"), Is.EqualTo(new[] { "A", "B" }));
    }

    [TestCase("""<grid cols="7"/>""")]
    [TestCase("""<row weights="2,1"><text>A</text></row>""")]
    [TestCase("""<log lines="13" value="{x}"/>""")]
    [TestCase("""<scroll height="9999"/>""")]
    [TestCase("""<when equals="a"/>""")]
    [TestCase("""<tabs id="tab" options="X|X"/>""")]
    [TestCase("""<number id="n" min="5" max="4"/>""")]
    [TestCase("""<stepper id="n" step="0"/>""")]
    [TestCase("""<list id="job"/>""")]
    public void RejectsInvalidPanelOptions(string tag)
    {
        Assert.That(GizmoLayout.TryParse("<screen>" + tag + "</screen>", out _, out _), Is.False);
    }

    [Test]
    public void SolderRequiresBothHeatAndFeed()
    {
        Assert.That(GizmoSolder.Quality("button1.s", 0.6f, 0.4f), Is.EqualTo(1));
        Assert.That(GizmoSolder.Quality("button1.s", 0f, 0.4f), Is.LessThan(GizmoNetlist.ColdJoint));
        Assert.That(GizmoSolder.Quality("light1.+", 2.5f, 0.8f), Is.LessThan(GizmoNetlist.ColdJoint));
        Assert.That(GizmoSolder.Quality("light1.-", 0.8f, 0.4f), Is.EqualTo(1));
        Assert.That(GizmoSolder.Quality("light1.-", 0.8f, 0f), Is.LessThan(GizmoNetlist.ColdJoint));
    }

    [Test]
    public void SharedHandlerBudget()
    {
        const string tick = "on tick repeat 20 repeat 64 x = 1 end end end ";
        var program = GizmoParser.Parse(tick + tick, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Not.Null);
    }

    [Test]
    public void ManipulatorAndMemoryBlocks()
    {
        var devices = new Dictionary<string, GizmoPartRole>
        {
            ["arm1"] = GizmoPartRole.Arm,
            ["mem1"] = GizmoPartRole.Eeprom,
            ["grab1"] = GizmoPartRole.Puller,
            ["rec1"] = GizmoPartRole.Recorder,
        };
        var source = GizmoBlocks.Generate(new List<GizmoBlock>
        {
            new() { Kind = GizmoBlockKind.Event, A = "grabbed", B = "arm1" },
            new() { Kind = GizmoBlockKind.Throw, A = "grab1", Depth = 1 },
            new() { Kind = GizmoBlockKind.Replay, A = "rec1", Depth = 1 },
            new() { Kind = GizmoBlockKind.Write, A = "mem1", B = "count", C = "1", Depth = 1 },
            new() { Kind = GizmoBlockKind.Out, A = "arm1", B = "\"east\"", Depth = 1 },
        });
        var program = GizmoParser.Parse(source, devices, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var host = new Host();
        var vm = new GizmoInterpreter(program, host);
        Assert.That(vm.Fire(GizmoEventKind.Grabbed, "arm1"), Is.Null);
        Assert.That(host.Log, Does.Contain("out arm1 east"));
    }

    [Test]
    public void DevicesAndFunctions()
    {
        const string source = @"
on signal radio1
  send radio1 upper(signal) + "" "" + read(gps1, ""x"")
  door toggle
end
on type kb1
  say speaker1 item(push(""a,b"", typed), 2) + len(typed)
  pulse link1
end
on scan
  target nearest
  dispense
end";

        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        Assert.That(program.Harmful, Is.False);

        var host = new Host();
        var vm = new GizmoInterpreter(program, host);
        vm.Variables["signal"] = new GizmoValue("hi");
        vm.Fire(GizmoEventKind.Signal, "radio1");
        vm.Variables["typed"] = new GizmoValue("cd");
        vm.Fire(GizmoEventKind.Type, "kb1");
        vm.Fire(GizmoEventKind.Scan);
        Assert.That(host.Log, Is.EqualTo(new[]
        {
            "send radio1 HI gps1:x", "door toggle", "say speaker1 cd2", "pulse link1", "target nearest", "dispense",
        }));

        GizmoParser.Parse("on start\n  fire\nend", Parts, Harmful, out errors);
        Assert.That(errors, Is.Empty);
        Assert.That(GizmoParser.Parse("on start\n  fire\nend", Parts, Harmful, out _).Harmful, Is.True);
    }

    [Test]
    public void ArraysStayBounded()
    {
        var longText = new string('x', 300);
        var source = @"
on start
  row = array(3)
  row[0] = 2
  row[1] = ""hi""
  row[2] = """ + longText + @"""
  row[9] = 5
  say speaker1 row[0]
  say speaker1 row[1]
  say speaker1 len(row[2])
  say speaker1 row[9]
  say speaker1 len(row)
  wide = array(1000)
  say speaker1 len(wide)
  grid = array(100, 100)
  grid[0, 0] = 7
  grid[0, 0] = wide
  say speaker1 len(grid)
  say speaker1 grid[0, 0]
  say speaker1 grid[0]
  say speaker1 rows(grid)
  say speaker1 cols(grid)
  say speaker1 row[0, 0]
  say speaker1 rank(row)
  say speaker1 rank(grid)
  resize(row, 5)
  row[3] = 4
  say speaker1 len(row)
  say speaker1 row[0]
  say speaker1 row[3]
  resize(wide, 1000)
  say speaker1 len(wide)
  grid[0, 0] = 7
  resize(grid, 2, 2)
  say speaker1 rank(grid)
  say speaker1 rows(grid)
  say speaker1 cols(grid)
  say speaker1 grid[0, 0]
  resize(grid, 3)
  say speaker1 rank(grid)
  say speaker1 grid[0]
end
";
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var host = new Host();
        new GizmoInterpreter(program, host).Fire(GizmoEventKind.Start);
        Assert.That(host.Log, Is.EqualTo(new[]
        {
            "say speaker1 2",
            "say speaker1 hi",
            "say speaker1 256",
            "say speaker1 0",
            "say speaker1 3",
            "say speaker1 64",
            "say speaker1 64",
            "say speaker1 0",
            "say speaker1 0",
            "say speaker1 64",
            "say speaker1 1",
            "say speaker1 0",
            "say speaker1 1",
            "say speaker1 2",
            "say speaker1 5",
            "say speaker1 2",
            "say speaker1 4",
            "say speaker1 64",
            "say speaker1 2",
            "say speaker1 2",
            "say speaker1 2",
            "say speaker1 7",
            "say speaker1 1",
            "say speaker1 7",
        }));
    }

    [Test]
    public void BlockOperandsAllowOnlyKnownFunctions()
    {
        Assert.That(GizmoBlocks.ValidOperand("read(gps1, \"x\")"), Is.True);
        Assert.That(GizmoBlocks.ValidOperand("upper(name)"), Is.True);
        Assert.That(GizmoBlocks.ValidOperand("evil(1)"), Is.False);
        Assert.That(GizmoBlocks.ValidOperand("1 fire"), Is.False);
    }

    private static readonly Dictionary<string, bool> Harmful = new() { ["shock1"] = true };

    [Test]
    public void LoopsStopThemselves()
    {
        const string source = @"
on start
  i = 0
  while i < 3
    i = i + 1
  end
  n = 0
  repeat 5
    n = n + 1
    if n == 2 then
      break
    end
  end
end
on tick
  while true
    i = 1
  end
end";

        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        Assert.That(vm.Variables["i"].AsNumber(), Is.EqualTo(3));
        Assert.That(vm.Variables["n"].AsNumber(), Is.EqualTo(2));
        var stuck = vm.Fire(GizmoEventKind.Tick);
        Assert.That(stuck, Is.Not.Null);
        Assert.That(stuck.Message, Is.EqualTo(Loc.GetString("gizmo-script-error-loop", ("max", GizmoInterpreter.MaxLoop))));
    }

    [Test]
    public void RunsIfElse()
    {
        const string source = @"
on press button1
  count = count + 1
  if count > 1 then
    say speaker1 ""two "" + count
  else
    out light1 1
  end
end";

        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        Assert.That(program.Harmful, Is.False);

        var host = new Host();
        var vm = new GizmoInterpreter(program, host);
        Assert.That(vm.Fire(GizmoEventKind.Press, "button1"), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Press, "button1"), Is.Null);
        Assert.That(host.Log, Is.EqualTo(new[] { "out light1 1", "say speaker1 two 2" }));
    }

    [Test]
    public void FlagsHarmfulOutputs()
    {
        var program = GizmoParser.Parse("on start\n  out shock1 1\nend", Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        Assert.That(program.Harmful, Is.True);

        program = GizmoParser.Parse("on start\n  drive motor1 attack\nend", Parts, Harmful, out errors);
        Assert.That(errors, Is.Empty);
        Assert.That(program.Harmful, Is.True);
    }

    [Test]
    public void BlocksGenerateValidCode()
    {
        var blocks = new List<GizmoBlock>
        {
            new() { Kind = GizmoBlockKind.Event, A = "press", B = "button1" },
            new() { Depth = 1, Kind = GizmoBlockKind.If, A = "mode", B = "==", C = "0" },
            new() { Depth = 2, Kind = GizmoBlockKind.Set, A = "mode", B = "1" },
            new() { Depth = 2, Kind = GizmoBlockKind.Drive, A = "motor1", B = "follow" },
            new() { Depth = 1, Kind = GizmoBlockKind.Else },
            new() { Depth = 2, Kind = GizmoBlockKind.Set, A = "mode", B = "0 out shock1 1" },
            new() { Depth = 1, Kind = GizmoBlockKind.Toggle, A = "light1" },
        };

        var restored = GizmoBlocks.Deserialize(GizmoBlocks.Serialize(blocks));
        var source = GizmoBlocks.Generate(restored);
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty, source);
        Assert.That(program.Harmful, Is.False, source);

        var host = new Host();
        var vm = new GizmoInterpreter(program, host);
        vm.Fire(GizmoEventKind.Press, "button1");
        vm.Fire(GizmoEventKind.Press, "button1");
        Assert.That(host.Log, Is.EqualTo(new[] { "drive motor1 Follow", "out light1 1", "out light1 1" }));
    }

    [Test]
    public void LoopsAreImpossibleAndBudgetHolds()
    {
        var program = GizmoParser.Parse("on tick\n  x = 1 + 1 + 1 + 1\nend", Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        for (var i = 0; i < 100; i++)
            Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
    }

    [Test]
    public void FunctionFramesShareBudgetAndKeepLocalsPrivate()
    {
        const string source = """
            on start
              x = 20
              answer = doubleit(sum(1, x))
              ring()
            end
            function sum(a, b)
              x = a + b
              return x
            end
            function doubleit(n)
              return 2 * n
            end
            function ring()
              answer = 7
            end
            """;
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        Assert.That(vm.Variables["answer"].AsNumber(), Is.EqualTo(42));
        Assert.That(vm.Variables["x"].AsNumber(), Is.EqualTo(20));
        Assert.That(vm.Variables.ContainsKey("a"), Is.False);
        Assert.That(vm.Trace.Count, Is.GreaterThan(4));
        Assert.That(vm.Fire(GizmoEventKind.Start, budget: 5), Is.Not.Null);
    }

    [Test]
    public void DisplayCountsClicksWithoutLosingState()
    {
        const string layout = """
            <screen theme="engineering" mode="shared">
              <column>
                <text size="22">Готовых заказов</text>
                <text value="{orders}"/>
                <button id="done">Заказ собран</button>
              </column>
            </screen>
            """;
        const string source = """
            on start
              orders = 0
            end
            on click "done"
              orders = orders + 1
            end
            """;
        Assert.That(GizmoLayout.TryParse(layout, out var panel, out _), Is.True);
        Assert.That(panel.Bindings, Does.Contain("orders"));
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Click, "done"), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Click, "other"), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Click, "done"), Is.Null);
        Assert.That(vm.Variables["orders"].AsNumber(), Is.EqualTo(2));
    }

    [TestCase("await \"999\"")]
    [TestCase("await \"press,tick\"")]
    [TestCase("await unknown")]
    public void WaitOnlyAcceptsNamedEvents(string command)
    {
        GizmoParser.Parse($"on start {command} end", Parts, Harmful, out var errors);
        Assert.That(errors, Is.Not.Empty);
    }

    [Test]
    public void LargeReplacementStaysWithinStringLimits()
    {
        var input = new string('a', GizmoInterpreter.MaxText);
        var source = $"on start word = \"{input}\" result = replace(word,\"a\",word) end";
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        Assert.That(vm.Variables["result"].ToString(), Is.EqualTo(input));
    }

    [Test]
    public void RecordsCallbacksImportsAndEventsShareOneBudget()
    {
        const string src = """
            import helpers v2
            enum mode idle work end
            struct job name rank end
            state nav.idle
              goto nav.work
            end
            state nav.work
              active = 1
            end
            state sensor.watch
              seen = seen + 1
            end
            on start
              j = job("cargo", 2)
              j.rank = j.rank + mode.work
              ids = sort(filter(set(1,2,3),high),reverse)
              emit deliver(j.name, item(ids,0))
              try
                raise("fault")
              catch
                recovered = error
              end
            end
            on event deliver(label, number) priority 2
              output = label + str(number)
            end
            """;
        Assert.That(GizmoLibrary.Resolve(src, name => name == "helpers_v2"
            ? "function high(x) return x>1 end function reverse(x) return -x end" : "", out var linked, out _), Is.True);
        Assert.That(GizmoLibrary.Resolve(src, _ => src, out _, out _), Is.False);
        var program = GizmoParser.Parse(linked, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        Assert.That(vm.Variables["active"].AsNumber(), Is.EqualTo(1));
        Assert.That(vm.Variables["seen"].AsNumber(), Is.EqualTo(2));
        Assert.That(vm.Variables["output"].ToString(), Is.EqualTo("cargo3"));
        Assert.That(vm.Variables["recovered"].ToString(), Is.EqualTo("fault"));
        Assert.That(vm.Heat, Is.Not.Empty);
        Assert.That(vm.Priority(GizmoEventKind.Event, "deliver"), Is.EqualTo(2));
    }

    [Test]
    public void ConfigSetsAndStatesSurviveAwait()
    {
        const string source = """
            config number speedlimit = 2
            config bool enabled = true
            const basevalue = 1
            state idle
              goto work
            end
            state work
              emit "go"
              goto idle
            end
            on event "go"
              total = basevalue
              items = union(set(1,2,2), set(3))
              for n in items
                if n == 2 then
                  continue
                end
                total = total + n
              end
              await grabbed
              switch total
                case 5
                  result = speedlimit
                else
                  result = 0
              end
            end
            """;
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.SetConfig("speedlimit", "3"), Is.True);
        Assert.That(vm.SetConfig("speedlimit", "NaN"), Is.False);
        Assert.That(vm.SetConfig("enabled", "12"), Is.False);
        Assert.That(vm.SetConfig("basevalue", "2"), Is.False);
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        Assert.That(vm.ActiveState, Is.EqualTo("work"));
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        Assert.That(vm.NeedsClock, Is.True);
        Assert.That(vm.Variables.ContainsKey("result"), Is.False);
        Assert.That(vm.Fire(GizmoEventKind.Grabbed), Is.Null);
        Assert.That(vm.Variables["result"].AsNumber(), Is.EqualTo(3));
        Assert.That(vm.NeedsClock, Is.False);
    }

    [TestCase("on start emit \"go\" end on event \"go\" emit \"go\" end")]
    [TestCase("const n = 2 on start n = 3 end")]
    public void RunawayEventsAndOverwritingConstantsStop(string source)
    {
        var program = GizmoParser.Parse(source, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        Assert.That(new GizmoInterpreter(program, new Host()).Fire(GizmoEventKind.Start), Is.Not.Null);
    }

    [TestCase("orbit")]
    [TestCase("foundry")]
    [TestCase("phosphor")]
    public void PanelSkinKeepsWallThemeAndBindings(string skin)
    {
        var source = $$"""
            <screen skin="{{skin}}" theme="medical">
              <sprite source="GizmoRobotWalker" height="128"/>
              <meter value="{charge}"/>
              <button id="go">Go</button>
            </screen>
            """;
        Assert.That(GizmoLayout.TryParse(source, out var panel, out _), Is.True);
        Assert.That(panel.Skin, Is.EqualTo(skin));
        Assert.That(panel.Theme, Is.EqualTo("medical"));
        Assert.That(panel.Root.Children[0].Children[0].Height, Is.EqualTo(128));
        Assert.That(panel.Bindings, Does.Contain("charge"));
        Assert.That(panel.Inputs.ContainsKey("go"), Is.True);
        Assert.That(GizmoLayout.TryParse(source.Replace("128", "193"), out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse(source.Replace(skin, "unknown"), out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse("<screen/>", out var classic, out _), Is.True);
        Assert.That(classic.Skin, Is.Empty);
    }

    [Test]
    public void PanelRejectsUnknownWidgetsDuplicateControlsAndUnboundedInput()
    {
        Assert.That(GizmoLayout.TryParse(GizmoLayout.Sample, out var panel, out _), Is.True);
        Assert.That(panel.Bindings, Does.Contain("charge"));
        Assert.That(GizmoLayout.PlainText("Заряд 81%"), Is.True);
        Assert.That(GizmoLayout.PlainText("\u534d"), Is.False);
        Assert.That(GizmoLayout.PlainText("\u2580\u2580"), Is.False);
        Assert.That(GizmoLayout.PlainText("A\nB"), Is.False);
        Assert.That(panel.Inputs.ContainsKey("check"), Is.True);
        Assert.That(GizmoLayout.TryParse("""
            <screen background="black">
              <style id="box" background="blue" gap="4"/>
              <row style="box">
                <column background="gold" style="box"/>
                <column style="box" background="green"/>
              </row>
            </screen>
            """, out var grouped, out _), Is.True);
        Assert.That(grouped.Background, Is.EqualTo("black"));
        var row = grouped.Root.Children[0].Children[0];
        Assert.That(row.Background, Is.EqualTo("blue"));
        Assert.That(row.Gap, Is.EqualTo(4));
        Assert.That(row.Children[0].Background, Is.EqualTo("gold"));
        Assert.That(row.Children[1].Background, Is.EqualTo("green"));
        Assert.That(GizmoLayout.TryParse("<screen><row background=\"custom\"/></screen>", out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse("<screen><canvas/></screen>", out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse("<screen><button id=\"x\"/><button id=\"x\"/></screen>", out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse(new string(' ', GizmoLayout.Limit + 1), out _, out _), Is.False);
        Assert.That(GizmoLayout.TryParse("<screen>" + new string('<', 20000), out _, out _), Is.False);
    }

    [TestCase("function twice(n) return 2*n end on start x = twice() end")]
    [TestCase("function f(x,x) return x end")]
    [TestCase("function f() end function f() end")]
    [TestCase("function abs(x) return x end")]
    [TestCase("on start return 1 end")]
    public void InvalidFunctionDefinitionsAreRejected(string text)
    {
        GizmoParser.Parse(text, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Not.Empty);
    }

    [Test]
    public void RecursiveCallStopsAndNextHandlerStillWorks()
    {
        var program = GizmoParser.Parse("function f() f() end on start f() end on tick ok = 1 end", Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var vm = new GizmoInterpreter(program, new Host());
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Not.Null);
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        Assert.That(vm.Variables["ok"].AsNumber(), Is.EqualTo(1));
    }

    [Test]
    public void VisualFunctionsAndBothThrowCommandsCompile()
    {
        var blocks = new List<GizmoBlock>
        {
            new() { Kind = GizmoBlockKind.Function, A = "moveitem", B = "n" },
            new() { Kind = GizmoBlockKind.Hand, Depth = 1, A = "arm1", B = "take", C = "n" },
            new() { Kind = GizmoBlockKind.Return, Depth = 1, A = "n" },
            new() { Kind = GizmoBlockKind.Event, A = "start" },
            new() { Kind = GizmoBlockKind.Call, Depth = 1, A = "moveitem", B = "1" },
            new() { Kind = GizmoBlockKind.Set, Depth = 1, A = "amount", B = "moveitem(2)" },
            new() { Kind = GizmoBlockKind.Throw, Depth = 1, A = "arm1" },
            new() { Kind = GizmoBlockKind.Throw, Depth = 1, A = "grab1" },
        };
        var parts = new Dictionary<string, GizmoPartRole>(Parts)
        {
            ["arm1"] = GizmoPartRole.Arm,
            ["grab1"] = GizmoPartRole.Puller,
        };
        var text = GizmoBlocks.Generate(blocks);
        Assert.That(text, Does.Contain("amount = moveitem(2)"));
        GizmoParser.Parse(text, parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty, text);
    }

    private static GizmoBoardLayout Flashlight()
    {
        var layout = new GizmoBoardLayout();
        layout.Parts.Add(new GizmoPlacedPart("TestBattery", "bat1", 0, 0));
        layout.Parts.Add(new GizmoPlacedPart("TestLight", "light1", 0, 4));
        layout.Parts.Add(new GizmoPlacedPart("TestButton", "button1", 5, 0));

        layout.Traces.Add(new GizmoTrace(1, 0, 0, 0, 1));
        layout.Traces.Add(new GizmoTrace(1, 0, 1, 0, 2));
        layout.Traces.Add(new GizmoTrace(1, 0, 2, 1, 3));
        layout.Traces.Add(new GizmoTrace(1, 1, 3, 1, 4));

        layout.Traces.Add(new GizmoTrace(0, 1, 0, 2, 1));
        layout.Traces.Add(new GizmoTrace(0, 2, 1, 2, 2));
        layout.Traces.Add(new GizmoTrace(0, 2, 2, 2, 3));
        layout.Traces.Add(new GizmoTrace(0, 2, 3, 2, 4));
        return layout;
    }

    [Test]
    public void RotatedPinsAndFootprintFollowThePart()
    {
        var proto = _proto.Index(TestLightId);
        var part = new GizmoPlacedPart(proto.ID, "light1", 2, 2);
        var signal = proto.Pins[0];
        var ground = proto.Pins[2];

        Assert.That(part.PinPosition(proto, signal), Is.EqualTo(new Vector2i(2, 2)));
        part.QuarterTurns = 2;
        Assert.That(part.PinPosition(proto, signal), Is.EqualTo(new Vector2i(4, 2)));
        Assert.That(part.PinPosition(proto, ground), Is.EqualTo(new Vector2i(2, 2)));
        part.QuarterTurns = 3;
        Assert.That(part.PinPosition(proto, signal), Is.EqualTo(new Vector2i(2, 4)));
        Assert.That(part.PinPosition(proto, ground), Is.EqualTo(new Vector2i(2, 2)));

        part.QuarterTurns = 1;
        var layout = new GizmoBoardLayout();
        layout.Parts.Add(part);
        layout.Traces.Add(new GizmoTrace(0, 1, 4, 2, 4));
        layout.Vias.Add(new Vector2i(2, 4));
        var serializer = IoCManager.Resolve<ISerializationManager>();
        var copy = serializer.Read<GizmoBoardLayout>(serializer.WriteValue(layout.Clone()));
        Assert.That(copy.Parts[0].QuarterTurns, Is.EqualTo(1));
        Assert.That(copy.Parts[0].Size(proto), Is.EqualTo(new Vector2i(1, 3)));
        Assert.That(GizmoNetlist.Validate(copy, 5, 5, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.None));

        var net = new GizmoNetlist(copy, 5, 5, _proto);
        Assert.That(net.FootprintAt(2, 4), Is.Zero);
        Assert.That(net.FootprintAt(4, 2), Is.EqualTo(-1));
        Assert.That(net.PinNet[new GizmoPinRef(0, 2)], Is.EqualTo(net.NetOfNode(1, 2, 4)));
        Assert.That(net.PinNet[new GizmoPinRef(0, 2)], Is.EqualTo(net.NetOfNode(0, 1, 4)));
        Assert.That(net.PinNet[new GizmoPinRef(0, 0)], Is.EqualTo(net.NetOfNode(0, 2, 2)));

        copy.Parts.Add(new GizmoPlacedPart("TestBattery", "bat1", 2, 4));
        Assert.That(GizmoNetlist.Validate(copy, 5, 5, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.PartOverlap));
        copy.Parts.RemoveAt(1);
        Assert.That(GizmoNetlist.Validate(copy, 5, 4, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.OutOfBounds));
        copy.Parts[0].QuarterTurns = 4;
        Assert.That(GizmoNetlist.Validate(copy, 5, 5, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.InvalidRotation));
    }

    [Test]
    public void RotationKeepsTheCenterAndFitsAgainstTheBoardEdge()
    {
        var proto = _proto.Index(TestLightId);
        var interior = new GizmoPlacedPart(proto.ID, "light1", 1, 2);
        var boardSize = new Vector2i(5, 5);
        interior.RotateClockwise(proto, boardSize);

        Assert.That(new Vector2i(interior.X, interior.Y), Is.EqualTo(new Vector2i(2, 1)));
        Assert.That(interior.Size(proto), Is.EqualTo(new Vector2i(1, 3)));
        for (var i = 0; i < 3; i++)
            interior.RotateClockwise(proto, boardSize);
        Assert.That(new Vector2i(interior.X, interior.Y), Is.EqualTo(new Vector2i(1, 2)));
        Assert.That(interior.QuarterTurns, Is.Zero);

        var edge = new GizmoPlacedPart(proto.ID, "light2", 2, 4);
        edge.RotateClockwise(proto, boardSize);
        var layout = new GizmoBoardLayout();
        layout.Parts.Add(edge);
        Assert.That(new Vector2i(edge.X, edge.Y), Is.EqualTo(new Vector2i(3, 2)));
        Assert.That(GizmoNetlist.Validate(layout, boardSize.X, boardSize.Y, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.None));
    }

    [TestCase("TestBattery", 1, 2)]
    [TestCase("TestDisplay", 2, 3)]
    public void RotationSnapsHalfCellOffsetsWithoutDrift(string prototype, int rotatedWidth, int rotatedHeight)
    {
        ProtoId<GizmoPartPrototype> id = prototype;
        var proto = _proto.Index(id);
        var boardSize = new Vector2i(12, 12);
        var part = new GizmoPlacedPart(proto.ID, "part1", 4, 4);

        for (var turn = 1; turn <= 4; turn++)
        {
            part.RotateClockwise(proto, boardSize);

            var quarterTurn = turn % 2 == 1;
            Assert.That(new Vector2i(part.X, part.Y), Is.EqualTo(new Vector2i(quarterTurn ? 5 : 4, 4)));
            Assert.That(part.Size(proto), Is.EqualTo(quarterTurn
                ? new Vector2i(rotatedWidth, rotatedHeight)
                : new Vector2i(rotatedHeight, rotatedWidth)));
        }

        Assert.That(part.QuarterTurns, Is.Zero);
    }

    [TestCase("light0")]
    [TestCase("light01")]
    [TestCase("LIGHT1")]
    [TestCase("light")]
    [TestCase("light-2")]
    [TestCase("light1.s")]
    [TestCase("light1\n")]
    [TestCase("light١")]
    [TestCase("light123456789012")]
    [TestCase("shock1")]
    [TestCase("attack")]
    public void RejectsInvalidPartName(string name)
    {
        var layout = Flashlight();
        layout.Parts[1].Name = name;
        Assert.That(GizmoNetlist.Validate(layout, 14, 10, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.InvalidName));
    }

    [Test]
    public void PartNumbersMayHaveGapsButNotDuplicates()
    {
        var layout = Flashlight();
        layout.Parts[1].Name = "light23";
        Assert.That(GizmoNetlist.Validate(layout, 14, 10, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.None));
        layout.Parts.Add(new GizmoPlacedPart("TestLight", "light23", 9, 2));
        Assert.That(GizmoNetlist.Validate(layout, 14, 10, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.DuplicateName));
    }

    [Test]
    public void PowersPartsAndFindsShorts()
    {
        var layout = Flashlight();
        Assert.That(GizmoNetlist.Validate(layout, 14, 10, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.None));

        var net = new GizmoNetlist(layout, 14, 10, _proto);
        Assert.That(net.HasShort, Is.False);
        Assert.That(net.Powered[0], Is.True);
        Assert.That(net.Powered[1], Is.True);
        Assert.That(net.Powered[2], Is.False);

        layout.Traces.Add(new GizmoTrace(1, 0, 1, 1, 0));
        layout.Vias.Add(new Vector2i(1, 0));
        net = new GizmoNetlist(layout, 14, 10, _proto);
        Assert.That(net.HasShort, Is.True);
    }

    [Test]
    public void SolderFollowsEachCopperFace()
    {
        var layout = new GizmoBoardLayout();
        layout.Parts.Add(new GizmoPlacedPart("TestBattery", "bat1", 1, 1));
        layout.Traces.Add(new GizmoTrace(0, 0, 1, 1, 1));
        layout.Traces.Add(new GizmoTrace(1, 2, 1, 3, 1));
        var plan = new GizmoSolderPlan(layout, _proto);
        Assert.That(plan.Sides.Count, Is.EqualTo(2));
        Assert.That(plan.Pads[(1, 1, 0)], Is.EqualTo("bat1.+"));
        Assert.That(plan.Pads[(2, 1, 1)], Is.EqualTo("B:bat1.-"));
        Assert.That(plan.Pads.ContainsKey((2, 1, 0)), Is.False);
        layout.Traces.Add(new GizmoTrace(0, 2, 1, 2, 2));
        plan = new GizmoSolderPlan(layout, _proto);
        Assert.That(plan.Sides.Count, Is.EqualTo(3));
        Assert.That(plan.Pads[(2, 1, 0)], Is.EqualTo("bat1.-"));
        var joints = new Dictionary<string, float> { ["bat1.+"] = 1f, ["bat1.-"] = 1f, ["B:bat1.-"] = 0.1f };
        var net = new GizmoNetlist(layout, 5, 5, _proto, joints);
        Assert.That(net.NetOfNode(1, 3, 1), Is.Not.EqualTo(net.NetOfNode(0, 2, 2)));
        joints["B:bat1.-"] = 1f;
        net = new GizmoNetlist(layout, 5, 5, _proto, joints);
        Assert.That(net.NetOfNode(1, 3, 1), Is.EqualTo(net.NetOfNode(0, 2, 2)));
    }

    [Test]
    public void ColdJointBreaksPower()
    {
        var layout = Flashlight();
        var joints = new Dictionary<string, float>
        {
            ["bat1.+"] = 1f,
            ["bat1.-"] = 1f,
            ["light1.s"] = 1f,
            ["light1.+"] = 0.1f,
            ["light1.-"] = 1f,
        };

        var net = new GizmoNetlist(layout, 14, 10, _proto, joints);
        Assert.That(net.Powered[1], Is.False);
    }

    [Test]
    public void RejectsCrossingDiagonals()
    {
        var layout = new GizmoBoardLayout();
        layout.Traces.Add(new GizmoTrace(0, 5, 5, 6, 6));
        layout.Traces.Add(new GizmoTrace(0, 6, 5, 5, 6));
        Assert.That(GizmoNetlist.Validate(layout, 14, 10, 90, 6, _proto), Is.EqualTo(GizmoLayoutError.TraceCrossing));
    }

    [Test]
    public void GameUsesOnlyListedPictures()
    {
        var pictures = new HashSet<string> { "apple", "hamster" };
        var emptyRoles = new Dictionary<string, GizmoPartRole>();
        var emptyHarm = new Dictionary<string, bool>();

        GizmoParser.Parse("on start\n  sprite hero 0 0 \"/Textures/foo.png\"\nend", emptyRoles, emptyHarm, out var errors, true, pictures);
        Assert.That(errors, Is.Not.Empty);

        GizmoParser.Parse("on start\n  sprite hero 0 0 not_listed\nend", emptyRoles, emptyHarm, out errors, true, pictures);
        Assert.That(errors, Is.Not.Empty);

        const string source = @"
on start
  sprite player 10 10 hamster
  sprite snack 10 10 apple
end
on tick
  if held left then
    move player -4 0
  end
  if hit(player, snack) then
    score 1
  end
end";

        var program = GizmoParser.Parse(source, emptyRoles, emptyHarm, out errors, true, pictures);
        Assert.That(errors, Is.Empty);
        var host = new GameHost();
        host.HeldKeys.Add("left");
        var vm = new GizmoInterpreter(program, host);
        vm.Fire(GizmoEventKind.Start);
        vm.Fire(GizmoEventKind.Tick);
        Assert.That(host.X("player"), Is.EqualTo(6));
        Assert.That(host.Score, Is.EqualTo(1));
    }

    [TestCase("", 80)]
    [TestCase("-1", 0)]
    [TestCase("37", 37)]
    [TestCase("101", 100)]
    public void GameSoundUsesCatalogAndClampsVolume(string volume, int expected)
    {
        var program = GizmoParser.Parse($"on start\n  sound beep {volume}\nend", Parts, Harmful, out var errors, true);
        Assert.That(errors, Is.Empty);
        var host = new GameHost();
        var vm = new GizmoInterpreter(program, host);
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        Assert.That(host.LastSound, Is.EqualTo((GizmoAudioCatalog.Find("beep"), (byte) expected)));
    }

    private sealed class GameHost : IGizmoHost, IGizmoGameHost
    {
        public readonly HashSet<string> HeldKeys = new();
        private readonly Dictionary<string, (double X, double Y)> _actors = new();

        public double Time => 0;
        public double Random(double min, double max) => min;
        public double ReadInput(string part) => 0;
        public void Output(string part, GizmoValue value) { }
        public void Say(string part, string text) { }
        public void Show(string part, string text) { }
        public void Beep(string part) { }
        public void SetTimer(string name, double seconds) { }
        public void Drive(string part, GizmoDriveMode mode) { }
        public GizmoValue Read(string part, string field) => GizmoValue.Zero;
        public void Send(string part, string text) { }
        public void Tune(string part, double frequency) { }
        public void Pulse(string part) { }
        public void Play(string part, string sound) { }
        public void Point(string part) { }
        public void Pull(string part, bool start) { }
        public void Door(string mode) { }
        public void Dispense() { }
        public void Fire() { }
        public void Target(string mode) { }
        public void Throw(string part) { }

        public (byte Id, byte Volume) LastSound { get; private set; }
        public void Sound(byte sound, byte volume) => LastSound = (sound, volume);
        public void Sprite(string name, double x, double y, string picture) => _actors[name] = (x, y);
        public void Move(string name, double dx, double dy)
        {
            var actor = _actors[name];
            _actors[name] = (actor.X + dx, actor.Y + dy);
        }
        public void Place(string name, double x, double y) => _actors[name] = (x, y);
        public void Shown(string name, bool visible) { }
        public void Label(double x, double y, string text) { }
        public void ClearLabels() { }
        public void AddScore(int amount) => Score += amount;
        public void Finish(bool won) { }
        public bool Held(string key) => HeldKeys.Contains(key);
        public bool Hit(string a, string b) => _actors.ContainsKey(a) && _actors.ContainsKey(b);
        public double X(string name) => _actors[name].X;
        public double Y(string name) => _actors[name].Y;
        public int Score { get; private set; }
    }

    [Test]
    public void InterruptRestoresSuspendedActionWithoutDiscardingTheDeadline()
    {
        const string code = """
            on start
              await grabbed
              result = emergency + 1
            end
            on press button1 priority 3
              emergency = 7
              await ready
              emergency = emergency + 1
            end
            """;
        var script = GizmoParser.Parse(code, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var host = new Host();
        var vm = new GizmoInterpreter(script, host);
        Assert.That(vm.Fire(GizmoEventKind.Start), Is.Null);
        host.Time = 20;
        Assert.That(vm.Fire(GizmoEventKind.Press, "button1"), Is.Null);
        host.Time = 40;
        Assert.That(vm.Fire(GizmoEventKind.Ready), Is.Null);
        Assert.That(vm.Variables.ContainsKey("result"), Is.False);
        host.Time = 45;
        Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        Assert.That(vm.Fire(GizmoEventKind.Grabbed), Is.Null);
        Assert.That(vm.Variables["result"].AsNumber(), Is.EqualTo(9));
    }

    [Test]
    public void DeltaAndCooldownAndProfilerShareTheBudget()
    {
        const string code = """
            function square(n)
              return n * n
            end
            on change gps1.x delta 2 cooldown 5
              total = total + square(2)
            end
            """;
        var script = GizmoParser.Parse(code, Parts, Harmful, out var errors);
        Assert.That(errors, Is.Empty);
        var host = new Host();
        var vm = new GizmoInterpreter(script, host);
        foreach (var (time, value) in new[] { (0, 5), (1, 6), (2, 7), (3, 10), (6, 12), (7, 13) })
        {
            host.Time = time;
            host.Inputs["gps1"] = value;
            Assert.That(vm.Fire(GizmoEventKind.Tick), Is.Null);
        }
        Assert.That(vm.Variables["total"].AsNumber(), Is.EqualTo(8));
        Assert.That(vm.Reads["gps1"], Is.EqualTo(4));
        Assert.That(vm.FunctionCosts["square"], Is.GreaterThan(2));
        Assert.That(vm.Costs[2], Is.GreaterThan(vm.Heat[2]));
    }
}
