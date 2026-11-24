using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Drops what the provider accepts but does not store, so IdP default attribute mappings do not fail:
/// the Enterprise User extension (and any other extension URN), <c>password</c>, and core attributes outside the
/// supported subset (<c>title</c>, <c>phoneNumbers</c>, <c>addresses</c>, <c>name.middleName</c>, ...).
/// Operations whose path targets them are removed; such keys are removed from pathless values (an operation left empty is removed).
/// </summary>
internal sealed class UnsupportedAttributeNormalizer : IScimRequestNormalizer
{
    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema)
    {
        var result = new List<ScimPatchOperation>();
        bool changed = false;
        foreach (var operation in request.Operations)
        {
            if (operation.Path is not null)
            {
                if (IsUnsupportedPath(operation.Path, schema))
                {
                    changed = true;
                }
                else
                {
                    result.Add(operation);
                }

                continue;
            }

            if (operation.Value is not JsonObject value)
            {
                result.Add(operation);
                continue;
            }

            var filtered = Filter(value, schema);
            if (filtered.Count == value.Count)
            {
                result.Add(operation);
                continue;
            }

            changed = true;
            if (filtered.Any(p => !string.Equals(p.Key, ScimAttributeNames.Schemas, StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(operation with { Value = filtered });
            }
        }

        return changed ? request with { Operations = result } : request;
    }

    private static bool IsUnsupportedPath(string text, ScimResourceSchema schema)
    {
        var path = ScimNormalizerPaths.TryParse(text);
        if (path is null)
        {
            return false;
        }

        if (!ScimNormalizerPaths.IsCoreSchema(path, schema))
        {
            return true;
        }

        if (path.AttributeName.Length == 0)
        {
            return false;
        }

        var attribute = schema.FindAttribute(path.AttributeName);
        if (attribute is null)
        {
            return true;
        }

        return path.SubAttributeName is not null && attribute.FindSubAttribute(path.SubAttributeName) is null;
    }

    private static JsonObject Filter(JsonObject value, ScimResourceSchema schema)
    {
        var result = ScimJson.CreateObject();
        foreach (var (key, item) in value)
        {
            if (string.Equals(key, ScimAttributeNames.Schemas, StringComparison.OrdinalIgnoreCase) || schema.FindAttribute(key) is not null)
            {
                result[key] = ScimJson.Clone(item);
            }
            else if (string.Equals(key, schema.Id, StringComparison.OrdinalIgnoreCase) && item is JsonObject core)
            {
                result[key] = Filter(core, schema);
            }
        }

        return result;
    }
}
