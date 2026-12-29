// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Server.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using NUnit.Framework;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
public sealed class GizmoOsTest : ContentUnitTest
{
    [TestCase(GizmoPartRole.Arm, "arm2", "grab take drop insert use north east south west")]
    [TestCase(GizmoPartRole.Conveyor, "belt2", "forward reverse stop")]
    [TestCase(GizmoPartRole.DoorControl, "door2", "open close toggle bolt unbolt")]
    [TestCase(GizmoPartRole.Recorder, "rec2", "clear")]
    public void DeviceMenuCommandsRoundTrip(GizmoPartRole role, string name, string actions)
    {
        var devices = new Dictionary<string, GizmoPartRole> { [name] = role };
        var options = GizmoBlockEditor.OutputActions(role);
        Assert.That(options, Is.EquivalentTo(actions.Split(' ')));
        foreach (var action in options)
        {
            var blocks = new List<GizmoBlock>
            {
                new() { Kind = GizmoBlockKind.Event, A = "start" },
                new() { Kind = GizmoBlockKind.Out, A = name, B = $"\"{action}\"", Depth = 1 },
            };
            var source = GizmoBlocks.Generate(GizmoBlocks.Deserialize(GizmoBlocks.Serialize(blocks)));
            Assert.That(source, Does.Contain($"out {name} \"{action}\""));
            GizmoParser.Parse(source, devices, new Dictionary<string, bool>(), out var errors);
            Assert.That(errors, Is.Empty, source);
        }
    }

    [Test]
    public void OldCommandsCannotUnlockCombat()
    {
        var terminal = new GizmoTerminalComponent { Booted = true };
        var log = new List<string>();
        foreach (var line in new[] { "up 1", "up 2", "up 3", "latch", "prime", "hack" })
            GizmoOs.Command(terminal, log, line);
        Assert.That(terminal.CombatUnlocked, Is.False);
        terminal.Files.Add(new GizmoOsFile { Name = "attack", Source = "on start fire end" });
        terminal.Files.Add(new GizmoOsFile { Name = "alarm", Source = "on start\nend\n" });
        Assert.That(GizmoOs.Find(terminal, "attack"), Is.Empty);
        Assert.That(GizmoOs.Find(terminal, "alarm"), Is.EqualTo("on start\nend\n"));
    }

    [TestCase("save alarm")]
    [TestCase("load alarm")]
    public void ShellRejectsLegacyStorageCommands(string command)
    {
        var terminal = new GizmoTerminalComponent { Booted = true };
        terminal.Files.Add(new GizmoOsFile { Name = "alarm", Source = "on start\nend\n" });
        Assert.That(GizmoOs.Command(terminal, new List<string>(), command), Is.EqualTo(new[] { "No such command." }));
        Assert.That(terminal.LoadedName, Is.Empty);
        Assert.That(terminal.LoadEpoch, Is.Zero);
        Assert.That(terminal.Files, Has.Count.EqualTo(1));
        Assert.That(GizmoOs.Find(terminal, "alarm"), Is.EqualTo("on start\nend\n"));
    }

    [TestCase("mon -t rom:04", true)]
    [TestCase("  MON   -T  ROM:04  ", true)]
    [TestCase("hack", false)]
    [TestCase("mon", false)]
    [TestCase("mon rom:04", false)]
    [TestCase("mon -t rom:03", false)]
    [TestCase("mon -t rom:04 extra", false)]
    public void MonitorEntry(string line, bool accepted) =>
        Assert.That(GizmoOs.IsMonitorCommand(line), Is.EqualTo(accepted));

    [Test]
    public void ShellDoesNotAdvertiseMonitor()
    {
        var terminal = new GizmoTerminalComponent { Booted = true };
        var log = new List<string>();
        Assert.That(GizmoOs.Command(terminal, log, "hack"), Is.EqualTo(new[] { "No such command." }));
        log.AddRange(GizmoOs.Command(terminal, log, "help"));
        for (var i = 0; i < 16; i++)
        {
            terminal.LoadEpoch = i;
            log.AddRange(GizmoOs.Command(terminal, log, "motd"));
        }

        log.AddRange(GizmoOs.Command(terminal, log, "save alarm"));
        var output = string.Join(" ", log).ToLowerInvariant();
        Assert.That(output, Does.Not.Contain("hack").And.Not.Contain("rom:04").And.Not.Contain("mon -t"));
    }

    [TestCase("drive motor1 attack", true)]
    [TestCase("out charge1 1", true)]
    [TestCase("read(ammo2)", true)]
    [TestCase("Fire", true)]
    [TestCase("show display1 \"fire\" # attack", false)]
    [TestCase("firewall = 1", false)]
    public void CombatGate(string text, bool restricted) =>
        Assert.That(GizmoSafety.Restricted(text), Is.EqualTo(restricted));

    [Test]
    public void TraceAcceptsOneAnswerPerStage()
    {
        var session = new GizmoTraceSession(8, 0, [0, 1], [4, 1, 2, 3, 5, 6, 7, 8], false, System.TimeSpan.FromSeconds(2));
        Assert.That(session.Examine(7), Is.Null);
        Assert.That(session.Accept(new GizmoDisassemblyChoice(8, 5)), Is.False);
        Assert.That(session.Examine(8), Is.Not.Null);
        Assert.That(session.ReadyAt, Is.EqualTo(System.TimeSpan.FromSeconds(2.5)));
        Assert.That(session.Accept(new GizmoDisassemblyChoice(7, 5)), Is.False);
        Assert.That(session.Accept(new GizmoDisassemblyChoice(8, 16)), Is.False);
        Assert.That(session.Accept(new GizmoDisassemblyChoice(8, 5)), Is.True);
        Assert.That(session.Examine(8), Is.Null);
        Assert.That(session.Accept(new GizmoDisassemblyChoice(8, 5)), Is.False);
    }

    [Test]
    public void RestoreRequiresPanelAndHidesRestrictedFiles()
    {
        var terminal = new GizmoTerminalComponent { CombatUnlocked = true };
        terminal.Files.Add(new GizmoOsFile { Name = "patrol", Source = "on start fire end" });
        Assert.That(GizmoOs.Find(terminal, "patrol"), Is.EqualTo("on start fire end"));
        Assert.That(terminal.RestoreSafety(), Is.False);
        terminal.PanelOpen = true;
        Assert.That(terminal.RestoreSafety(), Is.True);
        Assert.That(terminal.CombatUnlocked, Is.False);
        Assert.That(terminal.Files, Has.Count.EqualTo(1));
        Assert.That(GizmoOs.Find(terminal, "patrol"), Is.Empty);
        Assert.That(terminal.RestoreSafety(), Is.False);
    }

    private static GizmoTraceSession Trace(int id, int stage, byte seed, byte[] operands, bool retry = false)
    {
        operands[0] = 3;
        return new GizmoTraceSession(id, stage, operands, [7, 1, 2, seed, 4, 5, 6, 0], retry, default);
    }

    [Test]
    public void IdenticalListingCanHaveDifferentAnswers()
    {
        var a = Trace(1, 0, 13, [0, 5]);
        var b = Trace(2, 0, 6, [0, 5]);
        Assert.That(a.Puzzle.Listing, Is.EqualTo(b.Puzzle.Listing));
        Assert.That(a.Result, Is.EqualTo(2));
        Assert.That(b.Result, Is.EqualTo(11));
        Assert.That(a.Examine(1)!.Line, Is.Not.EqualTo(b.Examine(2)!.Line));
    }

    private static void Examine(GizmoDisassemblyShell shell, GizmoTraceSession session)
    {
        Assert.That(shell.Submit("0"), Is.Null);
        var request = shell.Examine();
        Assert.That(request!.Id, Is.EqualTo(session.Puzzle.Id));
        Assert.That(shell.Waiting, Is.True);
        Assert.That(shell.Receive(new GizmoMemoryDump(-1, "stale")), Is.False);
        Assert.That(shell.Receive(session.Examine(request.Id)!), Is.True);
        Assert.That(shell.Waiting, Is.False);
        Assert.That(shell.Examine(), Is.Null);
    }

    [Test]
    public void TraceUsesTheShellAndWaitsForTheServer()
    {
        var shell = new GizmoDisassemblyShell();
        var prompt = shell.Prompt;
        Assert.That(shell.Submit("A"), Is.Null);
        var initial = Trace(10, 0, 13, [0, 5]);
        shell.Begin(initial.Puzzle);
        Examine(shell, initial);
        Assert.That(shell.Memory, Is.EqualTo("00:  7  1  2  D  4  5  6  0"));
        Assert.That(shell.Listing().ToArray(), Is.EqualTo(new[]
        {
            "00    MOV     R0, [03]", "01    ADD     R0, 5", "02    OUT     R0",
        }));
        Assert.That(shell.Prompt, Is.EqualTo("gz4:R0> "));
        foreach (var invalid in new[] { "", "edit", "10", "0xF", "g", "-1" })
        {
            Assert.That(shell.Submit(invalid), Is.Null);
            Assert.That(shell.Waiting, Is.False);
            Assert.That(shell.Active, Is.True);
        }
        var first = shell.Submit("2");
        Assert.That(first!.Id, Is.EqualTo(10));
        Assert.That(first.Register, Is.EqualTo(2));
        Assert.That(shell.Waiting, Is.True);
        Assert.That(shell.Submit("2"), Is.Null);

        var second = Trace(11, 1, 5, [0, 3, 9]);
        shell.Begin(second.Puzzle);
        Examine(shell, second);
        Assert.That(shell.Listing().Last(), Is.EqualTo("03    OUT     R0"));
        Assert.That(shell.Submit("q"), Is.Null);
        Assert.That(shell.Prompt, Is.EqualTo(prompt));
        shell.Begin(second.Puzzle);
        Examine(shell, second);
        Assert.That(shell.Submit(" f ")!.Register, Is.EqualTo(15));
        var third = Trace(12, 2, 11, [0, 4, 6, 8, 3]);
        shell.Begin(third.Puzzle);
        Examine(shell, third);
        Assert.That(shell.Listing().ToArray(), Is.EqualTo(new[]
        {
            "00    MOV     R0, [03]", "01    ADD     R0, 4", "02    SUB     R0, 6",
            "03    JGE     R0, 8, 05", "04    ADD     R0, 3", "05    OUT     R0",
        }));
        Assert.That(shell.Submit("0")!.Register, Is.Zero);
        var retry = Trace(13, 0, 6, [0, 4], true);
        shell.Begin(retry.Puzzle);
        Examine(shell, retry);
        Assert.That(shell.Listing().Count(), Is.EqualTo(3));
        Assert.That(shell.Submit("a")!.Id, Is.EqualTo(13));
        shell.Leave();
        Assert.That(shell.Prompt, Is.EqualTo(prompt));
        Assert.That(shell.Waiting, Is.False);
    }

    [TestCase(0, 3, 11, 2)]
    [TestCase(1, 4, 11, 15)]
    [TestCase(2, 6, 11, 15)]
    [TestCase(3, 8, 11, 11)]
    [TestCase(4, 10, 11, 11)]
    [TestCase(4, 10, 12, 6)]
    [TestCase(5, 12, 11, 0)]
    [TestCase(5, 12, 12, 11)]
    public void TraceLengthAndSecondJump(int stage, int length, int threshold, int expected)
    {
        Assert.That(GizmoDisassembly.Total, Is.EqualTo(6));
        var operands = new byte[] { 13, 5, 3, 8, 2, 7, 3, (byte) threshold, 5, 9, 4 };
        var session = Trace(1, stage, 13, operands[..(length - 1)]);
        var shell = new GizmoDisassemblyShell();
        shell.Begin(session.Puzzle);
        var listing = shell.Listing().ToArray();
        Assert.That(listing.Length, Is.EqualTo(length));
        Assert.That(listing[^1], Is.EqualTo($"{length - 1:X2}    OUT     R0"));
        if (stage >= 4)
            Assert.That(listing[7], Is.EqualTo($"07    JGE     R0, {threshold:X}, 09"));
        Assert.That(session.Result, Is.EqualTo(expected));
    }

    [TestCase(0, 15, 2, 4, 3, 1)]
    [TestCase(1, 15, 2, 4, 3, 13)]
    [TestCase(2, 7, 2, 1, 4, 8)]
    [TestCase(2, 7, 2, 2, 4, 11)]
    public void RegisterWrapsAndBranches(int stage, int seed, int add, int sub, int branch, int expected)
    {
        var operands = new byte[] { (byte) seed, (byte) add, (byte) sub, 8, (byte) branch };
        var session = Trace(1, stage, (byte) seed, operands);
        Assert.That(session.Result, Is.EqualTo(expected));
    }
}
