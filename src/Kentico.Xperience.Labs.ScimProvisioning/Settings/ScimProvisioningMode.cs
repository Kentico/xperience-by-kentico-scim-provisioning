namespace Kentico.Xperience.Labs.ScimProvisioning.Settings;

/// <summary>
/// Which SCIM resources the endpoint serves.
/// </summary>
public enum ScimProvisioningMode
{
    /// <summary>
    /// <c>/Users</c> only. Use when roles come from sign-in claims; <c>/Groups</c> returns 404.
    /// </summary>
    LifecycleOnly,

    /// <summary>
    /// <c>/Users</c> and <c>/Groups</c>; group membership grants mapped roles (default).
    /// </summary>
    LifecycleAndRoles,
}
