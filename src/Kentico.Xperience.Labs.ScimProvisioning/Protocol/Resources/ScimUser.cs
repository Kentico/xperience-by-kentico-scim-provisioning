using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Typed SCIM User (RFC 7643 §4.1, supported subset). Slice 3 maps Xperience users to and from this type;
/// the PATCH engine and projection work on its JSON form (<see cref="ToJson"/> / <see cref="FromJson"/>).
/// </summary>
internal sealed class ScimUser
{
    public IReadOnlyList<string> Schemas { get; set; } = [ScimSchemaUris.User];

    /// <summary>The Xperience <c>UserGUID</c>.</summary>
    public string? Id { get; set; }

    public string? ExternalId { get; set; }

    public string? UserName { get; set; }

    public ScimName? Name { get; set; }

    /// <summary>Read-only; computed by the provider (e.g. from <see cref="Name"/>).</summary>
    public string? DisplayName { get; set; }

    public IReadOnlyList<ScimEmail>? Emails { get; set; }

    /// <summary>Defaults to <see langword="true"/> when a request body omits it.</summary>
    public bool Active { get; set; } = true;

    /// <summary>Read-only; computed from group membership.</summary>
    public IReadOnlyList<ScimGroupReference>? Groups { get; set; }

    public ScimMeta? Meta { get; set; }

    /// <summary>
    /// The email to store: the one marked <c>primary</c>, else the first <c>work</c> email, else the first email with a value.
    /// </summary>
    public string? GetPrimaryEmail()
    {
        var withValue = (Emails ?? []).Where(e => !string.IsNullOrWhiteSpace(e.Value)).ToList();

        return (withValue.Find(e => e.Primary == true)
            ?? withValue.Find(e => string.Equals(e.Type, "work", StringComparison.OrdinalIgnoreCase))
            ?? withValue.FirstOrDefault())?.Value;
    }

    /// <summary>
    /// Serializes to a case-insensitive JSON object (nulls omitted).
    /// </summary>
    public JsonObject ToJson() => ScimJson.ToJsonObject(this);

    /// <summary>
    /// Reads a validated resource (from <see cref="ScimRequestProcessor"/>) into the typed form. Unknown attributes are ignored.
    /// </summary>
    public static ScimUser FromJson(JsonObject json) => ScimJson.FromJsonObject<ScimUser>(json);
}

/// <summary>
/// User <c>name</c> complex attribute.
/// </summary>
internal sealed class ScimName
{
    public string? Formatted { get; set; }

    public string? FamilyName { get; set; }

    public string? GivenName { get; set; }
}

/// <summary>
/// One entry of User <c>emails</c>.
/// </summary>
internal sealed class ScimEmail
{
    public string? Value { get; set; }

    /// <summary><c>work</c>, <c>home</c>, or <c>other</c>.</summary>
    public string? Type { get; set; }

    public bool? Primary { get; set; }
}

/// <summary>
/// One entry of the read-only User <c>groups</c> attribute.
/// </summary>
internal sealed class ScimGroupReference
{
    /// <summary>The SCIM Group <c>id</c>.</summary>
    public string? Value { get; set; }

    [JsonPropertyName("$ref")]
    public string? Ref { get; set; }

    public string? Display { get; set; }

    /// <summary><c>direct</c> or <c>indirect</c>.</summary>
    public string? Type { get; set; }
}
