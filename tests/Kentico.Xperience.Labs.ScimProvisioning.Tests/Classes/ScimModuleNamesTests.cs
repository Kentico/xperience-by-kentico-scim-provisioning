using CMS.Modules;

using Kentico.Xperience.Labs.ScimProvisioning.Installation;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Classes;

public class ScimModuleNamesTests
{
    [Test]
    public void ModuleName_Is_A_System_Module_Name() =>
        // Keeps customers' --kxp-codegen from generating duplicates of the shipped Info classes
        Assert.That(ResourceInfoUtils.IsSystemName(ScimModuleNames.ModuleName), Is.True);

    [Test]
    public void ClassNames_Use_The_Class_Namespace()
    {
        var classNames = ScimSchemaDefinition.Classes.Select(c => c.ClassName).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(classNames, Has.All.StartsWith($"{ScimModuleNames.ClassNamespace}."));
            // Class code names never start with CMS (Contributing-Setup "Custom object types")
            Assert.That(classNames, Has.None.StartsWith("CMS").IgnoreCase);
        });
    }
}
