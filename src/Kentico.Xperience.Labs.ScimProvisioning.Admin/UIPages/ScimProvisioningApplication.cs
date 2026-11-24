using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Admin.Base.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

[assembly: UIApplication(
    identifier: ScimProvisioningApplication.IDENTIFIER,
    type: typeof(ScimProvisioningApplication),
    slug: "scim-provisioning",
    name: "SCIM Provisioning (Labs)",
    category: BaseApplicationCategories.CONFIGURATION,
    icon: Icons.UserCheckbox,
    templateName: TemplateNames.SECTION_LAYOUT)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// The SCIM Provisioning application (PLAN D17). Only roles granted its permissions can open it; by default only the
/// Administrator role, since the application controls who can become an administration user.
/// </summary>
[UIPermission(SystemPermissions.VIEW)]
[UIPermission(SystemPermissions.UPDATE)]
[UIPermission(ScimPermissions.MANAGE_TOKENS, "Manage tokens")]
internal sealed class ScimProvisioningApplication : ApplicationPage
{
    public const string IDENTIFIER = "Kentico.Xperience.Labs.ScimProvisioning.Admin.Application";
}
