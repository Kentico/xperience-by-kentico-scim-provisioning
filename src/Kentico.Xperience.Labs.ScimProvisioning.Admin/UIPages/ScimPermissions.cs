namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Permissions of the SCIM Provisioning application besides the system ones:
/// <see cref="CMS.Membership.SystemPermissions.VIEW"/> opens the application,
/// <see cref="CMS.Membership.SystemPermissions.UPDATE"/> maps groups, stops managing users, and saves settings.
/// </summary>
internal static class ScimPermissions
{
    /// <summary>
    /// Create and revoke SCIM tokens. Separate from Update because a token lets an identity provider create
    /// administration users.
    /// </summary>
    public const string MANAGE_TOKENS = "KenticoLabs.ScimProvisioning.ManageTokens";
}
