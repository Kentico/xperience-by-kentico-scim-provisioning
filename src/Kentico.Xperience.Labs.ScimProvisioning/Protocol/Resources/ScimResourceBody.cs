using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Handles full resource bodies (POST create, PUT replace; RFC 7644 §3.3, §3.5.1).
/// Read-only attributes (<c>id</c>, <c>meta</c>, <c>groups</c>, User <c>displayName</c>), <c>password</c>, unknown attributes,
/// and extension objects (Enterprise User) are dropped; boolean strings (<c>"True"</c>) become booleans; the result is validated.
/// </summary>
internal static class ScimResourceBody
{
    /// <summary>
    /// Prepares a POST body: sanitized, <c>schemas</c> set to the resource schema, and validated.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c> when a required attribute is missing or a value has the wrong type.</exception>
    public static JsonObject PrepareCreate(ScimResourceSchema schema, JsonObject body)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(body);

        var result = ScimJson.CreateObject();
        result[ScimAttributeNames.Schemas] = new JsonArray(ScimJson.String(schema.Id));
        foreach (var (key, value) in Sanitize(schema, body))
        {
            result[key] = value?.DeepClone();
        }

        ScimResourceValidator.Validate(schema, result);
        return result;
    }

    /// <summary>
    /// Applies a PUT body to the current resource: read-write attributes come from the body (omitted ones are cleared),
    /// read-only attributes are kept from <paramref name="current"/>.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c> when a required attribute is missing or a value has the wrong type.</exception>
    public static ScimChangeResult Replace(ScimResourceSchema schema, JsonObject current, JsonObject body)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(body);

        var before = ScimResourceCanonicalizer.Canonicalize(schema, current);
        var sanitized = Sanitize(schema, body);

        var result = ScimJson.CreateObject();
        result[ScimAttributeNames.Schemas] = before[ScimAttributeNames.Schemas]?.DeepClone() ?? new JsonArray(ScimJson.String(schema.Id));
        foreach (var attribute in schema.Attributes)
        {
            var source = attribute.IsReadOnly ? before : sanitized;
            if (source[attribute.Name] is { } value)
            {
                result[attribute.Name] = value.DeepClone();
            }
        }

        ScimResourceValidator.Validate(schema, result);
        return ScimChangeResult.Create(schema, before, result);
    }

    private static JsonObject Sanitize(ScimResourceSchema schema, JsonObject body)
    {
        var result = ScimJson.CreateObject();
        foreach (var (key, value) in body)
        {
            var attribute = schema.FindAttribute(key);
            if (attribute is null || attribute.IsReadOnly || attribute.Mutability == ScimMutability.WriteOnly)
            {
                continue;
            }

            var coerced = ScimValueCoercion.Coerce(attribute, ScimValueCoercion.ConvertBooleanStrings(attribute, value), attribute.Name);
            if (coerced is not null)
            {
                ScimJson.SetProperty(result, attribute.Name, coerced);
            }
        }

        return result;
    }
}
