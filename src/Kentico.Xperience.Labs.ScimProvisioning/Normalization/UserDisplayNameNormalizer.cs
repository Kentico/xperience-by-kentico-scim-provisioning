using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// User <c>displayName</c> is computed by the provider (read-only in <c>/Schemas</c>), but Entra's default mapping sends
/// <c>{"op":"Replace","path":"displayName",...}</c>. The engine would reject that with <c>mutability</c>; this drops it instead.
/// Group <c>displayName</c> is unaffected.
/// </summary>
internal sealed class UserDisplayNameNormalizer : IScimRequestNormalizer
{
    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema)
    {
        if (!string.Equals(schema.Id, ScimSchemaUris.User, StringComparison.OrdinalIgnoreCase))
        {
            return request;
        }

        var kept = request.Operations.Where(o => !TargetsDisplayName(o, schema)).ToList();
        return kept.Count == request.Operations.Count ? request : request with { Operations = kept };
    }

    private static bool TargetsDisplayName(ScimPatchOperation operation, ScimResourceSchema schema) =>
        ScimNormalizerPaths.TryParse(operation.Path) is { } path
        && ScimNormalizerPaths.IsCoreSchema(path, schema)
        && string.Equals(path.AttributeName, ScimAttributeNames.DisplayName, StringComparison.OrdinalIgnoreCase);
}
