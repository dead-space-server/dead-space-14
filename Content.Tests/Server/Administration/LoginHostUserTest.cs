// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using Content.Server.Administration.Managers;
using NUnit.Framework;

namespace Content.Tests.Server.Administration;

[TestFixture, TestOf(typeof(AdminManager))]
public sealed class LoginHostUserTest
{
    [TestCase("", "", false)]
    [TestCase(" ", " ", false)]
    [TestCase("Player", "", false)]
    [TestCase("", "Owner", false)]
    [TestCase("Player", "Owner", false)]
    [TestCase("Owner", "Owner", true)]
    public void OnlyConfiguredNameIsHost(string userName, string hostUser, bool expected)
    {
        Assert.That(AdminManager.IsLoginHostUser(userName, hostUser), Is.EqualTo(expected));
    }
}
