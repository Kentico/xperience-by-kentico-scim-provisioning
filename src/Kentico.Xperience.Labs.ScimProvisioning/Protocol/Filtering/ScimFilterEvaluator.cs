using System.Text.Json;
using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

/// <summary>
/// Evaluates a parsed filter against JSON in memory. Used by the PATCH engine for value filters
/// (<c>members[value eq "42"]</c>) and available for in-memory filtering of whole resources.
/// String comparison follows the attribute's <c>caseExact</c> (RFC 7643 §2.2; unknown attributes compare case-insensitively).
/// </summary>
internal static class ScimFilterEvaluator
{
    /// <summary>
    /// Whether a whole resource matches the filter.
    /// </summary>
    public static bool Matches(ScimFilter filter, JsonObject resource, ScimResourceSchema schema)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(schema);

        var target = resource.Options?.PropertyNameCaseInsensitive == true ? resource : ScimJson.CloneObject(resource);
        return Evaluate(filter, target, new ResourceScope(schema));
    }

    /// <summary>
    /// Whether one value of a multi-valued complex attribute matches a value filter, whose paths name sub-attributes of <paramref name="attribute"/>.
    /// </summary>
    public static bool MatchesValue(ScimFilter filter, JsonObject value, ScimAttributeDefinition attribute)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(attribute);

        return Evaluate(filter, value, new ValueScope(attribute));
    }

    private static bool Evaluate(ScimFilter filter, JsonObject target, IScope scope) => filter switch
    {
        ScimAndFilter and => Evaluate(and.Left, target, scope) && Evaluate(and.Right, target, scope),
        ScimEqualityFilter equality => EvaluateEquality(equality, target, scope),
        ScimValuePathFilter valuePath => EvaluateValuePath(valuePath, target, scope),
        _ => false,
    };

    private static bool EvaluateValuePath(ScimValuePathFilter filter, JsonObject target, IScope scope)
    {
        var attribute = scope.Find(filter.Path);
        if (attribute is null || scope.GetNode(target, filter.Path) is not JsonArray values)
        {
            return false;
        }

        return values.OfType<JsonObject>().Any(v => Evaluate(filter.Filter, v, new ValueScope(attribute)));
    }

    private static bool EvaluateEquality(ScimEqualityFilter filter, JsonObject target, IScope scope)
    {
        var attribute = scope.Find(filter.Path);
        var node = scope.GetNode(target, filter.Path);

        var compared = attribute;
        IEnumerable<JsonNode?> candidates;
        if (filter.Path.SubAttribute is { } sub)
        {
            compared = attribute?.FindSubAttribute(sub);
            candidates = node switch
            {
                JsonArray array => array.OfType<JsonObject>().Select(o => o[sub]),
                JsonObject obj => [obj[sub]],
                _ => [],
            };
        }
        else if (node is JsonArray array)
        {
            // A multi-valued complex attribute without a sub-attribute compares its "value" sub-attribute.
            if (attribute?.IsComplex == true)
            {
                compared = attribute.FindSubAttribute(ScimAttributeNames.Value);
            }

            candidates = array.Select(v => v is JsonObject obj ? obj[ScimAttributeNames.Value] : v);
        }
        else
        {
            candidates = [node];
        }

        bool caseExact = compared?.CaseExact ?? false;
        var values = candidates.ToList();

        return filter.Value.Kind == ScimFilterValueKind.Null
            ? values.TrueForAll(v => v is null)
            : values.Exists(v => ValueEquals(v, filter.Value, caseExact));
    }

    /// <summary>
    /// Compares a JSON value with a filter value.
    /// </summary>
    public static bool ValueEquals(JsonNode? node, ScimFilterValue value, bool caseExact)
    {
        if (node is not JsonValue json)
        {
            return false;
        }

        return value.Kind switch
        {
            ScimFilterValueKind.String => json.GetValueKind() == JsonValueKind.String
                && string.Equals(json.GetValue<string>(), value.StringValue, caseExact ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase),
            ScimFilterValueKind.Boolean => ScimJson.GetBoolean(json) == value.BooleanValue,
            ScimFilterValueKind.Number => json.GetValueKind() == JsonValueKind.Number && json.GetValue<decimal>() == value.NumberValue,
            ScimFilterValueKind.Null => false,
            _ => false,
        };
    }

    private interface IScope
    {
        public ScimAttributeDefinition? Find(ScimAttributePath path);

        public JsonNode? GetNode(JsonObject target, ScimAttributePath path);
    }

    private sealed class ResourceScope(ScimResourceSchema schema) : IScope
    {
        public ScimAttributeDefinition? Find(ScimAttributePath path) => schema.FindAttribute(path.SchemaUrn, path.Name);

        public JsonNode? GetNode(JsonObject target, ScimAttributePath path)
        {
            bool isExtension = path.SchemaUrn is not null && !string.Equals(path.SchemaUrn, schema.Id, StringComparison.OrdinalIgnoreCase);
            if (!isExtension)
            {
                return target[path.Name];
            }

            return target[path.SchemaUrn!] is JsonObject extension ? extension[path.Name] : null;
        }
    }

    private sealed class ValueScope(ScimAttributeDefinition attribute) : IScope
    {
        public ScimAttributeDefinition? Find(ScimAttributePath path) => path.SubAttribute is null ? attribute.FindSubAttribute(path.Name) : null;

        public JsonNode? GetNode(JsonObject target, ScimAttributePath path) => path.SubAttribute is null ? target[path.Name] : null;
    }
}
