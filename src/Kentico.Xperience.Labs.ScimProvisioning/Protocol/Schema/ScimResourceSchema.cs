namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

/// <summary>
/// A supported resource type and its attributes. Use <see cref="User"/> and <see cref="Group"/>; every protocol
/// entry point (PATCH, PUT, create, filter, projection) takes the schema of the resource it works on.
/// </summary>
internal sealed class ScimResourceSchema
{
    /// <summary>Schema URN, e.g. <see cref="ScimSchemaUris.User"/>.</summary>
    public required string Id { get; init; }

    /// <summary>Resource type name, e.g. <c>User</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Endpoint relative to the SCIM base URL, e.g. <c>/Users</c>.</summary>
    public required string Endpoint { get; init; }

    public string Description { get; init; } = string.Empty;

    /// <summary>Every attribute of the resource, including the common ones.</summary>
    public required IReadOnlyList<ScimAttributeDefinition> Attributes { get; init; }

    /// <summary>The core User resource as supported by this provider.</summary>
    public static ScimResourceSchema User { get; } = ScimResourceSchemas.CreateUser();

    /// <summary>The core Group resource as supported by this provider.</summary>
    public static ScimResourceSchema Group { get; } = ScimResourceSchemas.CreateGroup();

    /// <summary>
    /// Finds a top-level attribute by name, ignoring case.
    /// </summary>
    public ScimAttributeDefinition? FindAttribute(string name) =>
        Attributes.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Finds a top-level attribute by optional schema URN and name. A URN other than <see cref="Id"/> (an extension) never resolves.
    /// </summary>
    public ScimAttributeDefinition? FindAttribute(string? schemaUrn, string name) =>
        schemaUrn is null || string.Equals(schemaUrn, Id, StringComparison.OrdinalIgnoreCase)
            ? FindAttribute(name)
            : null;

    /// <summary>
    /// Absolute location of a resource of this type, used for <c>meta.location</c> and the <c>Location</c> header.
    /// </summary>
    /// <param name="baseUrl">SCIM base URL, e.g. <c>https://example.com/scim/v2</c>.</param>
    /// <param name="id">Resource <c>id</c>.</param>
    public string GetLocation(string baseUrl, string id) => $"{baseUrl.TrimEnd('/')}{Endpoint}/{Uri.EscapeDataString(id)}";
}
