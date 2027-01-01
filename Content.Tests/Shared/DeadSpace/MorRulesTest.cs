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
            Assert.That(MorRules.Regen(hurt, 0.5f, 5f, 90f, 0.35f, 1f), Is.EqualTo(90f).Within(0.001f));
            Assert.That(MorRules.Regen(hurt, 0.5f, 5f, 90f, 0.35f, 0f), Is.Zero);
            Assert.That(MorRules.Regen(1f, 0.5f, 5f, 90f, 0.35f, 1f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(MorRules.LeapSpeed(2f, 12f, 0.25f), Is.EqualTo(8f).Within(0.001f));
            Assert.That(MorRules.LeapSpeed(8f, 12f, 0.25f), Is.EqualTo(12f).Within(0.001f));
            Assert.That(68f * MorRules.LeapShare(1f, 0.3f, alone), Is.EqualTo(68f).Within(0.001f));
            Assert.That(68f * MorRules.LeapShare(hurt, 0.3f, alone), Is.EqualTo(20.4f).Within(0.001f));
        });
    }

    /// <summary>A Lecter: 25 rounds of 19 damage in 5 seconds, 3 seconds to reload, half the shots miss.</summary>
    [TestCase(3, false)]
    [TestCase(5, true)]
    public void FallsToFiveLectersNotThree(int shooters, bool falls)
    {
        var mor = new MorComponent();
        var damage = 0f;
        for (var second = 0; second < 30 && damage < 450f; second++)
        {
            damage += shooters * 25f * 19f * 0.5f / 8f;
            if (damage < 450f)
                damage -= MorRules.Regen(MorRules.HealthShare(damage, 375f), mor.MinRegen, mor.MaxRegen, mor.FastRegen, mor.FastRegenShare, 1f);
        }

        Assert.That(damage >= 450f, Is.EqualTo(falls));
    }
}
