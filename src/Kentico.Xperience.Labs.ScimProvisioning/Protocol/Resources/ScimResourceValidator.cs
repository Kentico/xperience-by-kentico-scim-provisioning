using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Validates a whole resource after create, PUT, or PATCH: required attributes present (<c>userName</c> for User,
/// <c>displayName</c> for Group, <c>members.value</c>) and every known attribute of the right JSON type
/// (for example, <c>active</c> must be a boolean).
/// </summary>
internal static class ScimResourceValidator
{
    /// <exception cref="ScimException">400 <c>invalidValue</c> describing the first problem found.</exception>
    public static void Validate(ScimResourceSchema schema, JsonObject resource)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(resource);

        foreach (var attribute in schema.Attributes)
        {
            var value = resource[attribute.Name];
            if (attribute.Required && ScimValueCoercion.IsUnassigned(value))
            {
                throw ScimException.InvalidValue($"Attribute '{attribute.Name}' is required.");
            }

            if (value is not null)
            {
                ValidateValue(attribute, value, attribute.Name);
            }
        }
    }

    private static void ValidateValue(ScimAttributeDefinition attribute, JsonNode value, string path)
    {
        if (attribute.MultiValued)
        {
            if (value is not JsonArray array)
            {
                throw ScimException.InvalidValue($"Attribute '{path}' must be a JSON array.");
            }

            foreach (var item in array)
            {
                if (item is null)
                {
                    throw ScimException.InvalidValue($"Attribute '{path}' must not contain null values.");
                }

                ValidateSingle(attribute, item, path);
            }

            return;
        }

        ValidateSingle(attribute, value, path);
    }

    private static void ValidateSingle(ScimAttributeDefinition attribute, JsonNode value, string path)
    {
        if (!attribute.IsComplex)
        {
            ScimValueCoercion.CoerceSimple(attribute, value, path);
            return;
        }

        if (value is not JsonObject obj)
        {
            throw ScimException.InvalidValue($"Attribute '{path}' must be a complex value (JSON object).");
        }

        foreach (var sub in attribute.SubAttributes)
        {
            var subValue = obj[sub.Name];
            if (sub.Required && ScimValueCoercion.IsUnassigned(subValue))
            {
                throw ScimException.InvalidValue($"Attribute '{path}.{sub.Name}' is required.");
            }

            if (subValue is not null)
            {
                ScimValueCoercion.CoerceSimple(sub, subValue, $"{path}.{sub.Name}");
            }
        }
    }
}
