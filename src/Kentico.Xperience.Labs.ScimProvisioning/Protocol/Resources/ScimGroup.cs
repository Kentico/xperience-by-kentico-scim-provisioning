using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Typed SCIM Group (RFC 7643 §4.2, supported subset).
/// </summary>
internal sealed class ScimGroup
{
    public IReadOnlyList<string> Schemas { get; set; } = [ScimSchemaUris.Group];

    /// <summary>The GUID issued by the extension and stored on the SCIM group record.</summary>
    public string? Id { get; set; }

    public string? ExternalId { get; set; }

    public string? DisplayName { get; set; }

    public IReadOnlyList<ScimMember>? Members { get; set; }

    public ScimMeta? Meta { get; set; }

    /// <summary>
    /// Serializes to a case-insensitive JSON object (nulls omitted).
    /// </summary>
    public JsonObject ToJson() => ScimJson.ToJsonObject(this);

    /// <summary>
    /// Reads a validated resource (from <see cref="ScimRequestProcessor"/>) into the typed form. Unknown attributes are ignored.
    /// </summary>
    public static ScimGroup FromJson(JsonObject json) => ScimJson.FromJsonObject<ScimGroup>(json);
}

/// <summary>
/// One entry of Group <c>members</c>.
/// </summary>
internal sealed class ScimMember
{
    /// <summary>The member's SCIM <c>id</c> (the user's <c>UserGUID</c>).</summary>
    public string? Value { get; set; }

    [JsonPropertyName("$ref")]
    public string? Ref { get; set; }

    public string? Display { get; set; }

    /// <summary><c>User</c> or <c>Group</c>.</summary>
    public string? Type { get; set; }
}
