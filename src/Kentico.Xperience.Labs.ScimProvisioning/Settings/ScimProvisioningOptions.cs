namespace Kentico.Xperience.Labs.ScimProvisioning.Settings;

/// <summary>
/// Options bound from the <c>KenticoLabsScimProvisioning</c> configuration section. <see cref="RequireHttps"/> and
/// <see cref="AdoptLocalAccounts"/> always apply; the other values are defaults used until an administrator saves the settings in the administration (stored in the database).
/// </summary>
public sealed class ScimProvisioningOptions
{
    /// <summary>
    /// Configuration section name.
    /// </summary>
    public const string SectionName = "KenticoLabsScimProvisioning";

    /// <summary>
    /// Rejects SCIM requests not sent over HTTPS with 403 (no redirect). Default <see langword="true"/>;
    /// set <see langword="false"/> only for local development over HTTP.
    /// </summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>
    /// Whether SCIM may adopt an existing user who signs in with a local password instead of SSO.
    /// Default <see langword="false"/>: only accounts created by SSO sign-in are adopted. Even when <see langword="true"/>,
    /// SCIM never changes the email of a local-password user, so the identity provider cannot receive its password resets.
    /// </summary>
    public bool AdoptLocalAccounts { get; set; }

    /// <summary>
    /// Default mode. Default <see cref="ScimProvisioningMode.LifecycleAndRoles"/>.
    /// </summary>
    public ScimProvisioningMode Mode { get; set; } = ScimProvisioningMode.LifecycleAndRoles;

    /// <summary>
    /// Default for whether a SCIM group may be mapped to the Administrator role. Default <see langword="false"/>.
    /// </summary>
    public bool AllowAdministratorRoleMapping { get; set; }

    /// <summary>
    /// Default user names that SCIM never adopts (the built-in <c>administrator</c> is always excluded).
    /// </summary>
    public IList<string> AdoptionExclusions { get; set; } = [];

    /// <summary>
    /// Default number of days request log entries are kept. Default 30.
    /// </summary>
    public int LogRetentionDays { get; set; } = ScimSettings.DefaultLogRetentionDays;

    /// <summary>
    /// Default number of requests one token may send per minute. Default 600.
    /// </summary>
    public int RateLimitPerMinute { get; set; } = ScimSettings.DefaultRateLimitPerMinute;
}
