using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Checks request values against attribute definitions and copies them with canonical attribute names.
/// Strict: wrong JSON types fail with 400 <c>invalidValue</c> (normalizers fix known IdP deviations beforehand).
/// Unknown and read-only sub-attributes inside complex values are dropped.
/// </summary>
internal static class ScimValueCoercion
{
    /// <summary>
    /// Copies a simple (non-complex) value after checking its JSON type. <see langword="null"/> stays <see langword="null"/>.
    /// </summary>
    public static JsonNode? CoerceSimple(ScimAttributeDefinition attribute, JsonNode? value, string path)
    {
        if (value is null)
        {
            return null;
        }

        var kind = value.GetValueKind();
        bool valid = attribute.Type switch
        {
            ScimAttributeType.Boolean => kind is JsonValueKind.True or JsonValueKind.False,
            ScimAttributeType.Decimal => kind == JsonValueKind.Number,
            ScimAttributeType.Integer => kind == JsonValueKind.Number && value.GetValue<decimal>() % 1 == 0,
            ScimAttributeType.DateTime => kind == JsonValueKind.String
                && DateTimeOffset.TryParse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _),
            ScimAttributeType.String or ScimAttributeType.Reference or ScimAttributeType.Binary => kind == JsonValueKind.String,
            ScimAttributeType.Complex => false,
            _ => false,
        };

        if (!valid)
        {
            throw ScimException.InvalidValue($"Attribute '{path}' must be of type {attribute.Type.ToScimName()}.");
        }

        return ScimJson.Clone(value);
    }

    /// <summary>
    /// Copies a complex value (one JSON object) with canonical sub-attribute names; unknown and read-only sub-attributes are dropped.
    /// A sub-attribute set to <see langword="null"/> is kept as <see langword="null"/> (meaning "unassign" when merged).
    /// </summary>
    public static JsonObject? CoerceComplex(ScimAttributeDefinition attribute, JsonNode? value, string path)
    {
        if (value is null)
        {
            return null;
        }

        if (value is not JsonObject obj)
        {
            throw ScimException.InvalidValue($"Attribute '{path}' must be a complex value (JSON object).");
        }

        var result = ScimJson.CreateObject();
        foreach (var (key, subValue) in obj)
        {
            var sub = attribute.FindSubAttribute(key);
            if (sub is null || sub.IsReadOnly)
            {
                continue;
            }

            ScimJson.SetProperty(result, sub.Name, CoerceSimple(sub, subValue, $"{path}.{sub.Name}"));
        }

        return result;
    }

    /// <summary>
    /// Copies the values of a multi-valued attribute. Accepts a JSON array or a single value; <see langword="null"/> gives an empty list.
    /// </summary>
    public static List<JsonNode> CoerceMulti(ScimAttributeDefinition attribute, JsonNode? value, string path)
    {
        IEnumerable<JsonNode?> items = value switch
        {
            null => [],
            JsonArray array => array,
            _ => [value],
        };

        var result = new List<JsonNode>();
        foreach (var item in items)
        {
            var coerced = attribute.IsComplex ? CoerceComplex(attribute, item, path) : CoerceSimple(attribute, item, path);
            if (coerced is JsonObject complex)
            {
                RemoveNullProperties(complex);
            }

            if (coerced is not null)
            {
                result.Add(coerced);
            }
        }

        return result;
    }

    /// <summary>
    /// Copies a value for any attribute shape (multi-valued → array, complex → object, simple → value).
    /// </summary>
    public static JsonNode? Coerce(ScimAttributeDefinition attribute, JsonNode? value, string path)
    {
        if (attribute.MultiValued)
        {
            var items = CoerceMulti(attribute, value, path);
            return items.Count == 0 ? null : new JsonArray([.. items]);
        }

        if (attribute.IsComplex)
        {
            var complex = CoerceComplex(attribute, value, path);
            if (complex is not null)
            {
                RemoveNullProperties(complex);
            }

            return complex is null || complex.Count == 0 ? null : complex;
        }

        return CoerceSimple(attribute, value, path);
    }

    /// <summary>
    /// Returns a copy of <paramref name="value"/> where strings <c>"true"</c>/<c>"false"</c> (any case) are replaced with booleans
    /// wherever the attribute definition says boolean, including inside complex and multi-valued values.
    /// </summary>
    public static JsonNode? ConvertBooleanStrings(ScimAttributeDefinition attribute, JsonNode? value)
    {
        switch (value)
        {
            case null:
                return null;
            case JsonArray array when attribute.MultiValued:
                return new JsonArray([.. array.Select(item => ConvertBooleanStrings(attribute, item))]);
            case JsonObject obj when attribute.IsComplex:
                var result = ScimJson.CreateObject();
                foreach (var (key, subValue) in obj)
                {
                    var sub = attribute.FindSubAttribute(key);
                    result[key] = sub is null ? ScimJson.Clone(subValue) : ConvertBooleanStrings(sub, subValue);
                }

                return result;
            default:
                if (attribute.Type == ScimAttributeType.Boolean && ScimJson.GetString(value) is { } text)
                {
                    if (string.Equals(text.Trim(), "true", StringComparison.OrdinalIgnoreCase))
                    {
                        return JsonValue.Create(true);
                    }

                    if (string.Equals(text.Trim(), "false", StringComparison.OrdinalIgnoreCase))
                    {
                        return JsonValue.Create(false);
                    }
                }

                return ScimJson.Clone(value);
        }
    }

    /// <summary>
    /// Whether a value counts as unassigned (RFC 7643 §2.5): missing, <c>null</c>, an empty or blank string, or an empty array.
    /// </summary>
    public static bool IsUnassigned(JsonNode? value) => value switch
    {
        null => true,
        JsonArray array => array.Count == 0,
        JsonObject obj => obj.Count == 0,
        _ => ScimJson.GetString(value) is { } text && string.IsNullOrWhiteSpace(text),
    };

    private static void RemoveNullProperties(JsonObject obj)
    {
        foreach (string key in obj.Where(p => p.Value is null).Select(p => p.Key).ToList())
        {
            obj.Remove(key);
        }
    }
}
