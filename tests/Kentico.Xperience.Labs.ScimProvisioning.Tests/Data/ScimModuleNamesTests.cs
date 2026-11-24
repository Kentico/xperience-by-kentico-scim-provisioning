using CMS.Modules;

using Kentico.Xperience.Labs.ScimProvisioning.Data;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Data;

public class ScimModuleNamesTests
{
    [Test]
    public void ModuleName_Is_A_System_Module_Name() =>
        // Keeps customers' --kxp-codegen from generating duplicates of the shipped Info classes
        Assert.That(ResourceInfoUtils.IsSystemName(ScimModuleNames.ModuleName), Is.True);

    [Test]
    public void ModuleName_Differs_From_Legacy_Name() =>
        Assert.That(ScimModuleNames.LegacyModuleName, Is.Not.EqualTo(ScimModuleNames.ModuleName).IgnoreCase);
}
