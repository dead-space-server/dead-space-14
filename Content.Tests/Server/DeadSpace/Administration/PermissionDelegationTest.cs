// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration.UI;
using Content.Shared.Administration;
using NUnit.Framework;
using static Content.Shared.Administration.PermissionsEuiMsg;

namespace Content.Tests.Server.DeadSpace.Administration;

[TestFixture]
public sealed class PermissionDelegationTest
{
    [Test]
    public void PermissionEditorAcceptsBoundaryAndOptionalTitles()
    {
        var text = new string('Я', MaxFieldLength);
        Assert.That(PermissionsEui.HasValidFields(new AddAdmin { UserNameOrId = text, Title = text }), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new AddAdmin { UserNameOrId = "d60b2088-900a-4c64-94be-d6007a017a40" }), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new UpdateAdmin { Title = null }), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new UpdateAdmin { Title = text }), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new AddAdminRank { Name = text }), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new UpdateAdminRank { Name = text }), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new RemoveAdmin()), Is.True);
        Assert.That(PermissionsEui.HasValidFields(new RemoveAdminRank()), Is.True);
    }

    [Test]
    public void PermissionEditorRejectsLongFieldsOnCreateAndUpdate()
    {
        var text = new string('Я', MaxFieldLength + 1);
        Assert.That(PermissionsEui.HasValidFields(new AddAdmin { UserNameOrId = text }), Is.False);
        Assert.That(PermissionsEui.HasValidFields(new AddAdmin { UserNameOrId = "Tester", Title = text }), Is.False);
        Assert.That(PermissionsEui.HasValidFields(new UpdateAdmin { Title = text }), Is.False);
        Assert.That(PermissionsEui.HasValidFields(new AddAdminRank { Name = text }), Is.False);
        Assert.That(PermissionsEui.HasValidFields(new UpdateAdminRank { Name = text }), Is.False);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void PermissionEditorRequiresAName(string name)
    {
        Assert.That(PermissionsEui.HasValidFields(new AddAdmin { UserNameOrId = name }), Is.False);
        Assert.That(PermissionsEui.HasValidFields(new AddAdminRank { Name = name }), Is.False);
        Assert.That(PermissionsEui.HasValidFields(new UpdateAdminRank { Name = name }), Is.False);
    }

    [TestCase("Alpha\nBeta")]
    [TestCase("Alpha\rBeta")]
    [TestCase("Alpha\u2028Beta")]
    [TestCase("Alpha\u2029Beta")]
    public void PermissionFieldsAreSingleLine(string text)
    {
        Assert.That(IsValidTitle(text), Is.False);
        Assert.That(IsValidName(text), Is.False);
    }

    [Test]
    public void EveryFlagRequiresActiveAuthority()
    {
        var actor = new AdminData { Active = true, Flags = AdminFlags.Permissions };
        Assert.That(PermissionsEui.CanDelegate(null, AdminFlags.None), Is.False);
        Assert.That(PermissionsEui.CanDelegate(actor, AdminFlags.None), Is.True);
        foreach (var flag in AdminFlagsHelper.AllFlags)
        {
            actor.Flags = AdminFlagsHelper.Everything & ~flag;
            Assert.That(PermissionsEui.CanDelegate(actor, flag), Is.False, flag.ToString());
            actor.Flags = AdminFlags.Permissions | flag;
            Assert.That(PermissionsEui.CanDelegate(actor, flag), Is.True, flag.ToString());
        }

        actor.Flags = AdminFlagsHelper.Everything & ~AdminFlags.Permissions;
        Assert.That(PermissionsEui.CanDelegate(actor, AdminFlags.None), Is.False);
        actor.Flags = AdminFlagsHelper.Everything;
        Assert.That(PermissionsEui.CanDelegate(actor, ~AdminFlagsHelper.Everything), Is.False);
        actor.Active = false;
        Assert.That(PermissionsEui.CanDelegate(actor, AdminFlags.Admin), Is.False);
    }
}
