using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Entra puts attribute paths as keys of a pathless value: <c>{"op":"Add","value":{"name.givenName":"Barbara"}}</c>.
/// Each such key (dotted, with a value filter, or URN-prefixed) becomes its own operation with that key as <c>path</c>,
/// which has the same effect as nesting the value. Plain keys stay in the pathless operation.
/// </summary>
internal sealed class DottedAttributeNameNormalizer : IScimRequestNormalizer
{
    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema)
    {
        var result = new List<ScimPatchOperation>();
        bool changed = false;
        foreach (var operation in request.Operations)
        {
            if (operation.Path is not null || operation.Value is not JsonObject value || !ScimNormalizerPaths.IsAddOrReplace(operation)
                || !value.Any(p => IsPathKey(p.Key)))
            {
                result.Add(operation);
                continue;
            }

            changed = true;
            var remaining = ScimJson.CreateObject();
            var extracted = new List<ScimPatchOperation>();
            foreach (var (key, item) in value)
            {
                if (IsPathKey(key))
                {
                    extracted.Add(operation with { Path = key, Value = ScimJson.Clone(item) });
                }
                else
                {
                    remaining[key] = ScimJson.Clone(item);
                }
            }

            if (remaining.Count > 0)
            {
                result.Add(operation with { Value = remaining });
            }

            result.AddRange(extracted);
        }

        return changed ? request with { Operations = result } : request;
    }

    private static bool IsPathKey(string key)
    {
        if (ScimNormalizerPaths.IsSchemaUrn(key))
        {
            return false;
        }

        return key.StartsWith("urn:", StringComparison.OrdinalIgnoreCase) || key.Contains('.') || key.Contains('[');
    }
}
