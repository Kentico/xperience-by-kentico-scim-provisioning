namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

/// <summary>
/// Attribute definitions of the supported User and Group resources (subset of RFC 7643 §4.1, §4.2, §8.7.1).
/// </summary>
/// <remarks>
/// Deviations from RFC 7643: User <c>displayName</c> is read-only because the provider computes it from the name;
/// Group <c>members.value</c> is required and compared case-insensitively (ids are GUIDs).
/// </remarks>
internal static class ScimResourceSchemas
{
    public static ScimResourceSchema CreateUser() => new()
    {
        Id = ScimSchemaUris.User,
        Name = ScimResourceTypeNames.User,
        Endpoint = "/Users",
        Description = "User Account",
        Attributes =
        [
            IdAttribute(),
            ExternalIdAttribute(),
            new()
            {
                Name = ScimAttributeNames.UserName,
                Description = "Unique identifier for the User, typically used by the user to directly authenticate to the service provider. Must match the username Xperience reads from the SSO sign-in.",
                Required = true,
                Uniqueness = ScimUniqueness.Server,
            },
            new()
            {
                Name = ScimAttributeNames.Name,
                Type = ScimAttributeType.Complex,
                Description = "The components of the user's real name.",
                SubAttributes =
                [
                    new() { Name = ScimAttributeNames.Formatted, Description = "The full name, including all middle names, titles, and suffixes as appropriate, formatted for display." },
                    new() { Name = ScimAttributeNames.FamilyName, Description = "The family name of the User, or last name." },
                    new() { Name = ScimAttributeNames.GivenName, Description = "The given name of the User, or first name." },
                ],
            },
            new()
            {
                Name = ScimAttributeNames.DisplayName,
                Description = "The name of the User, suitable for display. Computed from the given and family name; ignored on write.",
                Mutability = ScimMutability.ReadOnly,
            },
            new()
            {
                Name = ScimAttributeNames.Emails,
                Type = ScimAttributeType.Complex,
                MultiValued = true,
                Description = "Email addresses for the user. The primary (or first work) address is stored.",
                SubAttributes =
                [
                    new() { Name = ScimAttributeNames.Value, Description = "Email address for the user." },
                    new() { Name = ScimAttributeNames.Type, Description = "A label indicating the attribute's function.", CanonicalValues = ["work", "home", "other"] },
                    new() { Name = ScimAttributeNames.Primary, Type = ScimAttributeType.Boolean, Description = "Indicates the primary email address." },
                ],
            },
            new()
            {
                Name = ScimAttributeNames.Active,
                Type = ScimAttributeType.Boolean,
                Description = "The user's administrative status. False disables the user and ends their administration sessions.",
            },
            new()
            {
                Name = ScimAttributeNames.Groups,
                Type = ScimAttributeType.Complex,
                MultiValued = true,
                Mutability = ScimMutability.ReadOnly,
                Description = "A list of groups to which the user belongs. Managed through the Group resource.",
                SubAttributes =
                [
                    new() { Name = ScimAttributeNames.Value, Description = "The identifier of the User's group.", Mutability = ScimMutability.ReadOnly },
                    new() { Name = ScimAttributeNames.Ref, Type = ScimAttributeType.Reference, ReferenceTypes = ["Group"], Description = "The URI of the corresponding Group resource.", Mutability = ScimMutability.ReadOnly },
                    new() { Name = ScimAttributeNames.Display, Description = "A human-readable name, primarily used for display purposes.", Mutability = ScimMutability.ReadOnly },
                    new() { Name = ScimAttributeNames.Type, Description = "A label indicating the attribute's function.", CanonicalValues = ["direct", "indirect"], Mutability = ScimMutability.ReadOnly },
                ],
            },
            MetaAttribute(),
        ],
    };

    public static ScimResourceSchema CreateGroup() => new()
    {
        Id = ScimSchemaUris.Group,
        Name = ScimResourceTypeNames.Group,
        Endpoint = "/Groups",
        Description = "Group",
        Attributes =
        [
            IdAttribute(),
            ExternalIdAttribute(),
            new()
            {
                Name = ScimAttributeNames.DisplayName,
                Description = "A human-readable name for the Group.",
                Required = true,
            },
            new()
            {
                Name = ScimAttributeNames.Members,
                Type = ScimAttributeType.Complex,
                MultiValued = true,
                Description = "A list of members of the Group.",
                SubAttributes =
                [
                    new() { Name = ScimAttributeNames.Value, Description = "Identifier of the member of this Group.", Required = true, Mutability = ScimMutability.Immutable },
                    new() { Name = ScimAttributeNames.Ref, Type = ScimAttributeType.Reference, ReferenceTypes = ["User", "Group"], Description = "The URI corresponding to a SCIM resource that is a member of this Group.", Mutability = ScimMutability.Immutable },
                    new() { Name = ScimAttributeNames.Display, Description = "A human-readable name, primarily used for display purposes." },
                    new() { Name = ScimAttributeNames.Type, Description = "A label indicating the type of resource.", CanonicalValues = ["User", "Group"], Mutability = ScimMutability.Immutable },
                ],
            },
            MetaAttribute(),
        ],
    };

    private static ScimAttributeDefinition IdAttribute() => new()
    {
        Name = ScimAttributeNames.Id,
        Description = "Unique identifier for the resource, assigned by the service provider.",
        CaseExact = true,
        Mutability = ScimMutability.ReadOnly,
        Returned = ScimReturned.Always,
        Uniqueness = ScimUniqueness.Server,
        IsCommon = true,
    };

    private static ScimAttributeDefinition ExternalIdAttribute() => new()
    {
        Name = ScimAttributeNames.ExternalId,
        Description = "Identifier for the resource as defined by the provisioning client.",
        CaseExact = true,
        IsCommon = true,
    };

    private static ScimAttributeDefinition MetaAttribute() => new()
    {
        Name = ScimAttributeNames.Meta,
        Type = ScimAttributeType.Complex,
        Description = "Resource metadata.",
        Mutability = ScimMutability.ReadOnly,
        IsCommon = true,
        SubAttributes =
        [
            new() { Name = ScimAttributeNames.ResourceType, CaseExact = true, Mutability = ScimMutability.ReadOnly, Description = "The name of the resource type of the resource." },
            new() { Name = ScimAttributeNames.Created, Type = ScimAttributeType.DateTime, Mutability = ScimMutability.ReadOnly, Description = "The date and time the resource was added to the service provider." },
            new() { Name = ScimAttributeNames.LastModified, Type = ScimAttributeType.DateTime, Mutability = ScimMutability.ReadOnly, Description = "The most recent date and time the resource was modified." },
            new() { Name = ScimAttributeNames.Location, Type = ScimAttributeType.Reference, ReferenceTypes = ["uri"], CaseExact = true, Mutability = ScimMutability.ReadOnly, Description = "The URI of the resource being returned." },
            new() { Name = ScimAttributeNames.Version, CaseExact = true, Mutability = ScimMutability.ReadOnly, Description = "The version of the resource being returned." },
        ],
    };
}
