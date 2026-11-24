namespace Kentico.Xperience.Labs.ScimProvisioning.Data;

/// <summary>
/// Custom <c>CMS_User</c> columns added by the SCIM module.
/// </summary>
public static class ScimUserColumns
{
    /// <summary>
    /// The identity provider's own id for the user (SCIM <c>externalId</c>). Text 255, nullable.
    /// </summary>
    public const string ExternalId = "UserScimExternalId";

    /// <summary>
    /// Whether SCIM manages the user (created or adopted by the identity provider). Boolean, default <see langword="false"/>.
    /// </summary>
    public const string Managed = "UserScimManaged";
}
