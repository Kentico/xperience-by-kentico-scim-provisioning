using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Copies a resource into a case-insensitive tree with canonical attribute names (<c>USERNAME</c> → <c>userName</c>),
/// so engines and change detection compare like with like. Values are copied unchanged; unknown attributes are kept.
/// </summary>
internal static class ScimResourceCanonicalizer
{
    public static JsonObject Canonicalize(ScimResourceSchema schema, JsonObject resource)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(resource);

        var result = ScimJson.CreateObject();
        foreach (var (key, value) in ScimJson.CloneObject(resource).ToList())
        {
            var attribute = schema.FindAttribute(key);
            string name = string.Equals(key, ScimAttributeNames.Schemas, StringComparison.OrdinalIgnoreCase)
                ? ScimAttributeNames.Schemas
                : attribute?.Name ?? key;
            var copy = ScimJson.Clone(value);
            if (attribute?.IsComplex == true)
            {
                CanonicalizeComplex(attribute, copy);
            }

            ScimJson.SetProperty(result, name, copy);
        }

        return result;
    }

    private static void CanonicalizeComplex(ScimAttributeDefinition attribute, JsonNode? value)
    {
        switch (value)
        {
            case JsonArray array:
                foreach (var item in array)
                {
                    CanonicalizeComplex(attribute, item);
                }

                break;
            case JsonObject obj:
                foreach (string key in obj.Select(p => p.Key).ToList())
                {
                    if (attribute.FindSubAttribute(key) is { } sub && !string.Equals(sub.Name, key, StringComparison.Ordinal))
                    {
                        ScimJson.SetProperty(obj, sub.Name, obj[key]?.DeepClone());
                    }
                }

                break;
            default:
                break;
        }
    }
}
