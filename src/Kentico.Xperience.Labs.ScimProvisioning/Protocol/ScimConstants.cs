namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// Schema URNs defined by RFC 7643 and RFC 7644.
/// </summary>
internal static class ScimSchemaUris
{
    /// <summary>Core User resource schema (RFC 7643 §4.1).</summary>
    public const string User = "urn:ietf:params:scim:schemas:core:2.0:User";

    /// <summary>Core Group resource schema (RFC 7643 §4.2).</summary>
    public const string Group = "urn:ietf:params:scim:schemas:core:2.0:Group";

    /// <summary>Enterprise User extension (RFC 7643 §4.3). Accepted and ignored.</summary>
    public const string EnterpriseUser = "urn:ietf:params:scim:schemas:extension:enterprise:2.0:User";

    /// <summary>List response message (RFC 7644 §3.4.2).</summary>
    public const string ListResponse = "urn:ietf:params:scim:api:messages:2.0:ListResponse";

    /// <summary>PATCH request message (RFC 7644 §3.5.2).</summary>
    public const string PatchOp = "urn:ietf:params:scim:api:messages:2.0:PatchOp";

    /// <summary>Error response message (RFC 7644 §3.12).</summary>
    public const string Error = "urn:ietf:params:scim:api:messages:2.0:Error";

    /// <summary>Service provider configuration (RFC 7643 §5).</summary>
    public const string ServiceProviderConfig = "urn:ietf:params:scim:schemas:core:2.0:ServiceProviderConfig";

    /// <summary>Resource type (RFC 7643 §6).</summary>
    public const string ResourceType = "urn:ietf:params:scim:schemas:core:2.0:ResourceType";

    /// <summary>Schema definition (RFC 7643 §7).</summary>
    public const string Schema = "urn:ietf:params:scim:schemas:core:2.0:Schema";

    /// <summary>
    /// Resource schema URNs the path parser recognizes as a whole (a path equal to one of them addresses the schema's attributes, not an attribute named after the URN's last segment).
    /// </summary>
    public static IReadOnlyList<string> ResourceSchemas { get; } = [User, Group, EnterpriseUser];
}

/// <summary>
/// Media types for SCIM requests and responses (RFC 7644 §3.1).
/// </summary>
internal static class ScimMediaTypes
{
    /// <summary>The SCIM media type, used for every response.</summary>
    public const string Scim = "application/scim+json";

    /// <summary>Plain JSON, accepted on requests because some clients send it.</summary>
    public const string Json = "application/json";
}

/// <summary>
/// <c>scimType</c> error codes (RFC 7644 §3.12, table 9).
/// </summary>
internal static class ScimErrorTypes
{
    public const string InvalidFilter = "invalidFilter";
    public const string TooMany = "tooMany";
    public const string Uniqueness = "uniqueness";
    public const string Mutability = "mutability";
    public const string InvalidSyntax = "invalidSyntax";
    public const string InvalidPath = "invalidPath";
    public const string NoTarget = "noTarget";
    public const string InvalidValue = "invalidValue";
    public const string InvalidVersion = "invalidVers";
    public const string Sensitive = "sensitive";
}

/// <summary>
/// Canonical attribute names used by the supported User and Group schemas.
/// </summary>
internal static class ScimAttributeNames
{
    public const string Schemas = "schemas";
    public const string Id = "id";
    public const string ExternalId = "externalId";
    public const string Meta = "meta";
    public const string ResourceType = "resourceType";
    public const string Created = "created";
    public const string LastModified = "lastModified";
    public const string Location = "location";
    public const string Version = "version";

    public const string UserName = "userName";
    public const string Name = "name";
    public const string GivenName = "givenName";
    public const string FamilyName = "familyName";
    public const string Formatted = "formatted";
    public const string DisplayName = "displayName";
    public const string Emails = "emails";
    public const string Active = "active";
    public const string Groups = "groups";
    public const string Password = "password";

    public const string Members = "members";

    public const string Value = "value";
    public const string Display = "display";
    public const string Type = "type";
    public const string Primary = "primary";
    public const string Ref = "$ref";
}

/// <summary>
/// Resource type names and endpoints (RFC 7643 §6).
/// </summary>
internal static class ScimResourceTypeNames
{
    public const string User = "User";
    public const string Group = "Group";
    public const string ServiceProviderConfig = "ServiceProviderConfig";
    public const string ResourceType = "ResourceType";
    public const string Schema = "Schema";
}
