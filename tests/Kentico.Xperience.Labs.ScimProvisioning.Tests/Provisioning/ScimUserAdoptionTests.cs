using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Provisioning;

public class ScimUserAdoptionTests
{
    [TestCase(true, false, true)]
    [TestCase(true, true, true)]
    [TestCase(false, false, false)]
    [TestCase(false, true, true)]
    public void CanAdoptAccount_Allows_Local_Accounts_Only_When_Configured(bool isExternal, bool adoptLocalAccounts, bool expected) =>
        Assert.That(ScimUserService.CanAdoptAccount(isExternal, adoptLocalAccounts), Is.EqualTo(expected));
}
