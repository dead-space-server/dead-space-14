// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using Content.Shared.DeadSpace.TheCircle.Echo;
using NUnit.Framework;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
[TestOf(typeof(EchoRules))]
public sealed class EchoRulesTest
{
    [Test]
    public void TilesOfOneWallAreOneWall()
    {
        Assert.That(EchoRules.CountWalls(new List<float>()), Is.Zero);
        Assert.That(EchoRules.CountWalls(new List<float> { 3f, 2f }), Is.EqualTo(1));
        Assert.That(EchoRules.CountWalls(new List<float> { 5f, 2f }), Is.EqualTo(2));
    }

    [Test]
    public void TheEchoFadesWithDistanceAndWalls()
    {
        var comp = new EchoHeadphonesComponent();

        var near = EchoRules.Pulse(comp, 1f, 1);
        Assert.That(near.Shown, Is.EqualTo(near.Period));
        Assert.That(near.Detail, Is.EqualTo(1f));

        var far = EchoRules.Pulse(comp, comp.Range, 1);
        Assert.That(far.Shown, Is.EqualTo(comp.FlashTime).Within(0.001f));
        Assert.That(far.Detail, Is.LessThan(near.Detail));

        var broken = EchoRules.Pulse(comp, 1f, comp.ChoppyWalls);
        Assert.That(broken.Shown, Is.LessThan(broken.Period));
    }
}
