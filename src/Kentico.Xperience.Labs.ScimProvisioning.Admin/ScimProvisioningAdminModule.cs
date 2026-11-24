using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.ScimProvisioning.Admin;

[assembly: CMS.RegisterModule(typeof(ScimProvisioningAdminModule))]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin;

internal class ScimProvisioningAdminModule : AdminModule
{
    public ScimProvisioningAdminModule()
        : base("Kentico.Xperience.Labs.ScimProvisioning.Admin")
    {
    }

    protected override void OnInit()
    {
        base.OnInit();

        // Makes the module's client templates (Client/src/entry.tsx) available to the admin UI
        // Must match AdminOrgName/ProjectName in the .csproj and orgName/projectName in Client/webpack.config.js
        RegisterClientModule("kentico", "xperience-labs-scim-provisioning-admin");
    }
}
