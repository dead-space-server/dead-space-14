// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using Content.Server.Administration.Managers;
using NUnit.Framework;
using Robust.Shared.Network; //DS-14

namespace Content.Tests.Server.Administration;

[TestFixture, TestOf(typeof(AdminManager))]
public sealed class LoginHostUserTest
{
    //DS-14 start
    private const string Account = "a61fe20c-1578-4932-893f-e78aed144940";

    [TestCase(LoginType.LoggedIn, "", false)]
    [TestCase(LoginType.LoggedIn, " ", false)]
    [TestCase(LoginType.LoggedIn, "Owner", false)]
    [TestCase(LoginType.LoggedIn, "69198d94-2009-4cca-9e97-39a55c85994c", false)]
    [TestCase(LoginType.Guest, Account, false)]
    [TestCase(LoginType.GuestAssigned, Account, false)]
    [TestCase(LoginType.LoggedIn, Account, true)]
    public void OnlyConfiguredAccountIsHost(LoginType auth, string config, bool expected)
    {
        var user = new NetUserId(System.Guid.Parse(Account));
        Assert.That(AdminManager.IsLoginHostUser(auth, user, config), Is.EqualTo(expected));
    }

    [Test]
    public void EmptyAccountIsNeverHost()
    {
        Assert.That(AdminManager.IsLoginHostUser(LoginType.LoggedIn, default, System.Guid.Empty.ToString()), Is.False);
    }
    //DS-14 end
}
