using CMS.Base;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// Runs SCIM writes in the global admin context. SCIM requests have no Xperience user (the caller is the identity
/// provider, authenticated by its token), and Xperience lets only administrators change users with administration
/// access (<c>UserInfoProvider</c> checks <c>CMSActionContext.CurrentUseGlobalAdminContext</c>).
/// </summary>
internal static class ScimActionContext
{
    /// <summary>
    /// Starts the context; dispose it when the write ends.
    /// </summary>
    public static IDisposable Enter() => new CMSActionContext { UseGlobalAdminContext = true };
}
