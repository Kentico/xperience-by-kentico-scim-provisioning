using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Discovery;

/// <summary>
/// Builds the discovery documents (RFC 7644 §4): <c>/ServiceProviderConfig</c>, <c>/ResourceTypes</c>, <c>/Schemas</c>.
/// <c>includeGroups</c> is <see langword="false"/> in Lifecycle-only mode, which omits the Group resource (PLAN D8).
/// </summary>
internal static class ScimDiscovery
{
    /// <summary>
    /// The supported resource schemas.
    /// </summary>
    public static IReadOnlyList<ScimResourceSchema> GetResourceSchemas(bool includeGroups) =>
        includeGroups ? [ScimResourceSchema.User, ScimResourceSchema.Group] : [ScimResourceSchema.User];

    /// <summary>
    /// <c>GET /ServiceProviderConfig</c> (RFC 7643 §5).
    /// </summary>
    /// <param name="baseUrl">SCIM base URL, e.g. <c>https://example.com/scim/v2</c>.</param>
    /// <param name="documentationUri">Optional help URL for administrators.</param>
    public static JsonObject GetServiceProviderConfig(string baseUrl, string? documentationUri = null)
    {
        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.Schemas] = Schemas(ScimSchemaUris.ServiceProviderConfig);
        if (documentationUri is not null)
        {
            json["documentationUri"] = documentationUri;
        }

        json["patch"] = Supported(true);
        var bulk = Supported(false);
        bulk["maxOperations"] = 0;
        bulk["maxPayloadSize"] = 0;
        json["bulk"] = bulk;
        var filter = Supported(true);
        filter["maxResults"] = ScimPagination.MaxCount;
        json["filter"] = filter;
        json["changePassword"] = Supported(false);
        json["sort"] = Supported(false);
        json["etag"] = Supported(false);

        var bearer = ScimJson.CreateObject();
        bearer[ScimAttributeNames.Type] = "oauthbearertoken";
        bearer["name"] = "OAuth Bearer Token";
        bearer["description"] = "Authentication scheme using the OAuth Bearer Token Standard. Create tokens in the SCIM Provisioning (Labs) administration application.";
        bearer["specUri"] = "https://www.rfc-editor.org/info/rfc6750";
        bearer[ScimAttributeNames.Primary] = true;
        json["authenticationSchemes"] = new JsonArray(bearer);

        json[ScimAttributeNames.Meta] = Meta(ScimResourceTypeNames.ServiceProviderConfig, $"{Trim(baseUrl)}/ServiceProviderConfig");
        return json;
    }

    /// <summary>
    /// <c>GET /ResourceTypes</c>: a <c>ListResponse</c> of the supported resource types.
    /// </summary>
    public static JsonObject GetResourceTypes(string baseUrl, bool includeGroups)
    {
        var items = GetResourceSchemas(includeGroups).Select(s => ResourceType(baseUrl, s)).ToList();
        return ScimListResponse.Create(items, items.Count, 1);
    }

    /// <summary>
    /// <c>GET /ResourceTypes/{name}</c>, or <see langword="null"/> when the type is unknown or disabled.
    /// </summary>
    public static JsonObject? GetResourceType(string baseUrl, string name, bool includeGroups)
    {
        var schema = GetResourceSchemas(includeGroups).FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        return schema is null ? null : ResourceType(baseUrl, schema);
    }

    /// <summary>
    /// <c>GET /Schemas</c>: a <c>ListResponse</c> of the supported schema definitions.
    /// </summary>
    public static JsonObject GetSchemas(string baseUrl, bool includeGroups)
    {
        var items = GetResourceSchemas(includeGroups).Select(s => SchemaDocument(baseUrl, s)).ToList();
        return ScimListResponse.Create(items, items.Count, 1);
    }

    /// <summary>
    /// <c>GET /Schemas/{id}</c>, or <see langword="null"/> when the schema is unknown or disabled.
    /// </summary>
    public static JsonObject? GetSchema(string baseUrl, string id, bool includeGroups)
    {
        var schema = GetResourceSchemas(includeGroups).FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        return schema is null ? null : SchemaDocument(baseUrl, schema);
    }

    private static JsonObject ResourceType(string baseUrl, ScimResourceSchema schema)
    {
        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.Schemas] = Schemas(ScimSchemaUris.ResourceType);
        json[ScimAttributeNames.Id] = schema.Name;
        json["name"] = schema.Name;
        json["endpoint"] = schema.Endpoint;
        json["description"] = schema.Description;
        json["schema"] = schema.Id;
        json["schemaExtensions"] = new JsonArray();
        json[ScimAttributeNames.Meta] = Meta(ScimResourceTypeNames.ResourceType, $"{Trim(baseUrl)}/ResourceTypes/{schema.Name}");
        return json;
    }

    private static JsonObject SchemaDocument(string baseUrl, ScimResourceSchema schema)
    {
        var attributes = new JsonArray();
        foreach (var attribute in schema.Attributes.Where(a => !a.IsCommon))
        {
            attributes.Add(AttributeDocument(attribute));
        }

        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.Schemas] = Schemas(ScimSchemaUris.Schema);
        json[ScimAttributeNames.Id] = schema.Id;
        json["name"] = schema.Name;
        json["description"] = schema.Description;
        json["attributes"] = attributes;
        json[ScimAttributeNames.Meta] = Meta(ScimResourceTypeNames.Schema, $"{Trim(baseUrl)}/Schemas/{schema.Id}");
        return json;
    }

    private static JsonObject AttributeDocument(ScimAttributeDefinition attribute)
    {
        var json = ScimJson.CreateObject();
        json["name"] = attribute.Name;
        json[ScimAttributeNames.Type] = attribute.Type.ToScimName();
        json["multiValued"] = attribute.MultiValued;
        json["description"] = attribute.Description;
        json["required"] = attribute.Required;
        json["caseExact"] = attribute.CaseExact;
        json["mutability"] = attribute.Mutability.ToScimName();
        json["returned"] = attribute.Returned.ToScimName();
        json["uniqueness"] = attribute.Uniqueness.ToScimName();
        if (attribute.CanonicalValues.Count > 0)
        {
            json["canonicalValues"] = new JsonArray([.. attribute.CanonicalValues.Select(v => (JsonNode)ScimJson.String(v))]);
        }

        if (attribute.ReferenceTypes.Count > 0)
        {
            json["referenceTypes"] = new JsonArray([.. attribute.ReferenceTypes.Select(v => (JsonNode)ScimJson.String(v))]);
        }

        if (attribute.SubAttributes.Count > 0)
        {
            json["subAttributes"] = new JsonArray([.. attribute.SubAttributes.Select(s => (JsonNode)AttributeDocument(s))]);
        }

        return json;
    }

    private static JsonArray Schemas(string uri) => new(ScimJson.String(uri));

    private static JsonObject Supported(bool supported)
    {
        var json = ScimJson.CreateObject();
        json["supported"] = supported;
        return json;
    }

    private static JsonObject Meta(string resourceType, string location)
    {
        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.ResourceType] = resourceType;
        json[ScimAttributeNames.Location] = location;
        return json;
    }

    private static string Trim(string baseUrl) => baseUrl.TrimEnd('/');
}
