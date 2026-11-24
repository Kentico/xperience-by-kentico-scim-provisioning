using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Entra removes group members with the ids in <c>value</c> instead of a path filter:
/// <c>{"op":"Remove","path":"members","value":[{"value":"id"}]}</c>. Spec-strict, that would remove every member.
/// Rewrites it to one <c>remove</c> per listed value: <c>members[value eq "id"]</c>.
/// Applies to any multi-valued complex attribute with a <c>value</c> sub-attribute. An empty list removes nothing.
/// </summary>
internal sealed class MemberRemovalValueNormalizer : IScimRequestNormalizer
{
    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema)
    {
        var result = new List<ScimPatchOperation>();
        bool changed = false;
        foreach (var operation in request.Operations)
        {
            if (!IsRemovalWithValue(operation, schema, out var attribute))
            {
                result.Add(operation);
                continue;
            }

            changed = true;
            IEnumerable<JsonNode?> values = operation.Value is JsonArray array ? array : [operation.Value];
            foreach (var item in values)
            {
                if (item is JsonObject obj && ScimJson.GetString(obj[ScimAttributeNames.Value]) is { } value)
                {
                    result.Add(new ScimPatchOperation(
                        ScimPatchOperation.Remove,
                        $"{attribute.Name}[{ScimAttributeNames.Value} eq {ScimJson.ToStringLiteral(value)}]",
                        null));
                }
            }
        }

        return changed ? request with { Operations = result } : request;
    }

    private static bool IsRemovalWithValue(ScimPatchOperation operation, ScimResourceSchema schema, out ScimAttributeDefinition attribute)
    {
        attribute = null!;
        if (!string.Equals(operation.Op, ScimPatchOperation.Remove, StringComparison.OrdinalIgnoreCase) || operation.Value is null)
        {
            return false;
        }

        var path = ScimNormalizerPaths.TryParse(operation.Path);
        if (path is null || path.ValueFilter is not null || path.SubAttributeName is not null)
        {
            return false;
        }

        var found = schema.FindAttribute(path.SchemaUrn, path.AttributeName);
        if (found is not { IsComplex: true, MultiValued: true } || found.FindSubAttribute(ScimAttributeNames.Value) is null)
        {
            return false;
        }

        attribute = found;
        return true;
    }
}
