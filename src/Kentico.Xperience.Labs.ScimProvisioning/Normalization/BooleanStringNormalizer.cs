using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Entra sends booleans as strings: <c>{"op":"Replace","path":"active","value":"False"}</c>.
/// Converts <c>"true"</c>/<c>"false"</c> (any case) to booleans wherever the target attribute is boolean
/// (<c>active</c>, <c>emails.primary</c>), with or without <c>path</c>.
/// </summary>
internal sealed class BooleanStringNormalizer : IScimRequestNormalizer
{
    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema)
    {
        bool changed = false;
        var result = new List<ScimPatchOperation>(request.Operations.Count);
        foreach (var operation in request.Operations)
        {
            var value = operation.Value is null ? null : Convert(operation, schema);
            if (value is null || JsonNode.DeepEquals(value, operation.Value))
            {
                result.Add(operation);
            }
            else
            {
                changed = true;
                result.Add(operation with { Value = value });
            }
        }

        return changed ? request with { Operations = result } : request;
    }

    private static JsonNode? Convert(ScimPatchOperation operation, ScimResourceSchema schema)
    {
        if (operation.Path is null)
        {
            return operation.Value is JsonObject attributes ? ConvertAttributes(attributes, schema) : null;
        }

        var path = ScimNormalizerPaths.TryParse(operation.Path);
        if (path is null || !ScimNormalizerPaths.IsCoreSchema(path, schema) || schema.FindAttribute(path.AttributeName) is not { } attribute)
        {
            return null;
        }

        if (path.SubAttributeName is null)
        {
            return ScimValueCoercion.ConvertBooleanStrings(attribute, operation.Value);
        }

        var sub = attribute.FindSubAttribute(path.SubAttributeName);
        return sub is null ? null : ScimValueCoercion.ConvertBooleanStrings(sub, operation.Value);
    }

    private static JsonObject ConvertAttributes(JsonObject attributes, ScimResourceSchema schema)
    {
        var result = ScimJson.CreateObject();
        foreach (var (key, item) in attributes)
        {
            var attribute = schema.FindAttribute(key);
            result[key] = attribute switch
            {
                not null => ScimValueCoercion.ConvertBooleanStrings(attribute, item),
                null when string.Equals(key, schema.Id, StringComparison.OrdinalIgnoreCase) && item is JsonObject core => ConvertAttributes(core, schema),
                null => ScimJson.Clone(item),
            };
        }

        return result;
    }
}
