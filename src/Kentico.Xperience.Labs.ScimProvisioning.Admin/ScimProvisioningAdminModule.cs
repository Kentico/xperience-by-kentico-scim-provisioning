using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.ScimProvisioning.Admin;

[assembly: CMS.RegisterModule(typeof(ScimProvisioningAdminModule))]

// Adds a new application category
[assembly: UICategory(ScimProvisioningAdminModule.CUSTOM_CATEGORY, "SCIM Provisioning", Icons.CustomElement, 100)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin;

internal class ScimProvisioningAdminModule : AdminModule
{
    public const string CUSTOM_CATEGORY = "Kentico.Xperience.Labs.ScimProvisioning.Admin.Category";

    public ScimProvisioningAdminModule()
        : base("Kentico.Xperience.Labs.ScimProvisioning.Admin")
    {
    }

    protected override void OnInit()
    {
        base.OnInit();

        // Makes the module accessible to the admin UI
        // Must match AdminOrgName/ProjectName in the .csproj and orgName/projectName in Client/webpack.config.js
        RegisterClientModule("kentico", "xperience-labs-scim-provisioning-admin");
    }
}
