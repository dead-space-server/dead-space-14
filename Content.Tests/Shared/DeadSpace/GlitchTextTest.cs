// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Announcements;
using NUnit.Framework;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
public sealed class GlitchTextTest
{
    [TestCase("Короткий текст", "Текст заметно длиннее первого")]
    [TestCase("Текст заметно длиннее второго", "Короткий")]
    public void TurnsOneTextIntoAnother(string from, string to)
    {
        Assert.Multiple(() =>
        {
            Assert.That(GlitchText.Mix(from, to, 0f, 0), Is.EqualTo(from));
            Assert.That(GlitchText.Mix(from, to, 1f, 9), Is.EqualTo(to));

            var broken = GlitchText.Mix(from, to, 0.5f, 5);
            Assert.That(broken, Is.Not.EqualTo(from));
            Assert.That(broken, Is.Not.EqualTo(to));
            Assert.That(broken, Does.Not.Contain("[").And.Not.Contain("\\"));
        });
    }
}
