using System.Diagnostics.CodeAnalysis;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

/// <summary>
/// An attribute path (RFC 7644 §3.10): optional schema URN, attribute name, optional sub-attribute.
/// Examples: <c>userName</c>, <c>name.givenName</c>, <c>urn:ietf:params:scim:schemas:core:2.0:User:userName</c>.
/// </summary>
/// <param name="SchemaUrn">Schema URN prefix, or <see langword="null"/>.</param>
/// <param name="Name">Attribute name; empty when the path is a schema URN alone (an extension object).</param>
/// <param name="SubAttribute">Sub-attribute name, or <see langword="null"/>.</param>
internal sealed record ScimAttributePath(string? SchemaUrn, string Name, string? SubAttribute)
{
    /// <summary>
    /// Parses an attribute path. Returns <see langword="false"/> with an error message when the text is not a valid path.
    /// </summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out ScimAttributePath? path, [NotNullWhen(false)] out string? error)
    {
        path = null;
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            error = "The attribute path is empty.";
            return false;
        }

        string? urn = null;
        string rest = trimmed;
        if (trimmed.StartsWith("urn:", StringComparison.OrdinalIgnoreCase))
        {
            string? known = ScimSchemaUris.ResourceSchemas.FirstOrDefault(s => string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));
            if (known is not null)
            {
                path = new ScimAttributePath(known, string.Empty, null);
                error = null;
                return true;
            }

            int separator = trimmed.LastIndexOf(':');
            urn = trimmed[..separator];
            rest = trimmed[(separator + 1)..];
        }

        string[] parts = rest.Split('.');
        if (parts.Length > 2 || !parts.All(IsAttributeName))
        {
            error = $"'{trimmed}' is not a valid attribute path.";
            return false;
        }

        path = new ScimAttributePath(urn, parts[0], parts.Length == 2 ? parts[1] : null);
        error = null;
        return true;
    }

    /// <summary>
    /// Whether the text is a valid attribute name (<c>ALPHA *(nameChar)</c>, plus <c>$ref</c>).
    /// </summary>
    public static bool IsAttributeName(string text) =>
        text.Length > 0
        && (char.IsAsciiLetter(text[0]) || (text[0] == '$' && text.Length > 1))
        && text.Skip(1).All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>
    /// Attribute and sub-attribute without the URN, e.g. <c>name.givenName</c>.
    /// </summary>
    public string FullName => SubAttribute is null ? Name : $"{Name}.{SubAttribute}";

    public override string ToString()
    {
        if (SchemaUrn is null)
        {
            return FullName;
        }

        return Name.Length == 0 ? SchemaUrn : $"{SchemaUrn}:{FullName}";
    }
}
