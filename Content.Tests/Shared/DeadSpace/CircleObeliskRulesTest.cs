// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using Content.Shared.DeadSpace.TheCircle.Obelisk;
using NUnit.Framework;
using Robust.Shared.Prototypes;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
[TestOf(typeof(CircleObeliskRules))]
public sealed class CircleObeliskRulesTest
{
    private static readonly Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> Cost = new()
    {
        ["Iron"] = 10,
        ["Heart"] = 1,
        ["Gold"] = 0,
    };

    [Test]
    public void NothingIsTakenWithoutTheWholePrice()
    {
        var stored = new Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> { ["Iron"] = 25 };

        Assert.That(CircleObeliskRules.TryPay(stored, Cost), Is.False);
        Assert.That(stored["Iron"], Is.EqualTo(25));
        Assert.That(CircleObeliskRules.Gathered(stored, Cost), Is.EqualTo(0.5f));

        stored["Heart"] = 1;
        Assert.That(CircleObeliskRules.TryPay(stored, Cost), Is.True);
        Assert.That(stored["Iron"], Is.EqualTo(15));
        Assert.That(stored["Heart"], Is.Zero);
        Assert.That(CircleObeliskRules.TryPay(stored, Cost), Is.False);
    }

    [Test]
    public void ALimitedRecipeRunsOut()
    {
        var ordered = new Dictionary<ProtoId<CircleObeliskRecipePrototype>, int>();
#pragma warning disable RA0039 // The rule only needs the limit.
        var recipe = new CircleObeliskRecipePrototype();
#pragma warning restore RA0039
        Assert.That(CircleObeliskRules.Left(recipe, ordered), Is.Null);

        recipe.Limit = 0;
        Assert.That(CircleObeliskRules.Left(recipe, ordered), Is.Zero);
    }

    [Test]
    public void ARecipeOpensAfterTheOneItRequires()
    {
        var made = new HashSet<ProtoId<CircleObeliskRecipePrototype>>();
        Assert.That(CircleObeliskRules.IsOpen(null, made), Is.True);
        Assert.That(CircleObeliskRules.IsOpen("KS23", made), Is.False);

        made.Add("KS23");
        Assert.That(CircleObeliskRules.IsOpen("KS23", made), Is.True);
    }
}
