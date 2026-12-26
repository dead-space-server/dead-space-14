// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.TheCircle.Mor;
using NUnit.Framework;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
public sealed class MorRulesTest
{
    [Test]
    public void StrongerNearDeathWeakerInCrowd()
    {
        var hurt = MorRules.HealthShare(375f, 375f);
        var alone = MorRules.Power(MorRules.Solitude(0, 4), 0.4f);
        var crowded = MorRules.Power(MorRules.Solitude(9, 4), 0.4f);

        Assert.Multiple(() =>
        {
            Assert.That(MorRules.HealthShare(0f, 375f), Is.EqualTo(1f));
            Assert.That(MorRules.HealthShare(500f, 375f), Is.EqualTo(0f));
            Assert.That(MorRules.AttackRate(1f, 1f, alone), Is.EqualTo(1f).Within(0.001f));
            Assert.That(MorRules.AttackRate(hurt, 1f, alone), Is.EqualTo(2f).Within(0.001f));
            Assert.That(MorRules.AttackRate(1f, 1f, crowded), Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(MorRules.Regen(hurt, 0.5f, 5f, 1f), Is.EqualTo(5f).Within(0.001f));
            Assert.That(MorRules.Regen(hurt, 0.5f, 5f, 0f), Is.Zero);
            Assert.That(68f * MorRules.LeapShare(1f, 0.3f, alone), Is.EqualTo(68f).Within(0.001f));
            Assert.That(68f * MorRules.LeapShare(hurt, 0.3f, alone), Is.EqualTo(20.4f).Within(0.001f));
        });
    }
}
