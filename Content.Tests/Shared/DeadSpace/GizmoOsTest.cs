// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using NUnit.Framework;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
public sealed class GizmoOsTest : ContentUnitTest
{
    private static readonly string[] Guesses =
    {
        "hack", "sudo", "su", "root", "emag", "unlock", "admin", "password", "auth", "override", "exploit", "backdoor",
    };

    [Test]
    public void BlindGuessesDoNotOpenTheEditor()
    {
        for (var variant = 0; variant < GizmoOs.Variants; variant++)
        {
            var terminal = Terminal(variant);
            var log = new List<string>();
            foreach (var guess in Guesses)
                GizmoOs.Command(terminal, log, guess);
            Assert.That(terminal.OsUnlocked, Is.False, "variant " + variant);
        }
    }

    [Test]
    public void DialsOpenOnlyWhenTheSumAndNameMatch()
    {
        var terminal = Terminal(0);
        var log = new List<string>();
        GizmoOs.Command(terminal, log, "up 1");
        GizmoOs.Command(terminal, log, "up 1");
        Assert.That(terminal.Dial0, Is.EqualTo(2));
        Assert.That(terminal.OsUnlocked, Is.False);
        GizmoOs.Command(terminal, log, "prime");
        Assert.That(terminal.OsUnlocked, Is.False);
        GizmoOs.Command(terminal, log, "up 2");
        GizmoOs.Command(terminal, log, "up 3");
        GizmoOs.Command(terminal, log, "up 1");
        Assert.That(terminal.OsUnlocked, Is.False);
        GizmoOs.Command(terminal, log, "prime");
        Assert.That(terminal.OsUnlocked, Is.True);
    }

    [Test]
    public void FilesRoundTripAfterUnlock()
    {
        var terminal = Terminal(7);
        var log = new List<string>();
        GizmoOs.Command(terminal, log, "up 1");
        GizmoOs.Command(terminal, log, "up 2");
        GizmoOs.Command(terminal, log, "up 3");
        GizmoOs.Command(terminal, log, "latch");
        Assert.That(terminal.OsUnlocked, Is.True);

        var notes = new List<string>();
        Assert.That(GizmoOs.Save(terminal, "Alarm", "on start\nend\n", notes), Is.True);
        GizmoOs.Command(terminal, log, "load alarm");
        Assert.That(GizmoOs.Find(terminal, terminal.LoadedName), Is.EqualTo("on start\nend\n"));
        Assert.That(notes[0], Is.EqualTo("Saved alarm."));
    }

    private static GizmoTerminalComponent Terminal(int variant)
    {
        return new GizmoTerminalComponent
        {
            HackVariant = variant,
            Booted = true,
        };
    }
}
