using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Entra sends <c>"op": "Add"</c>, <c>"Replace"</c>, <c>"Remove"</c>: rewrites operation names to lowercase.
/// Unknown names are left for the engine to reject.
/// </summary>
internal sealed class OperationNameNormalizer : IScimRequestNormalizer
{
    private static readonly string[] knownOperations = [ScimPatchOperation.Add, ScimPatchOperation.Remove, ScimPatchOperation.Replace];

    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema) =>
        request with
        {
            Operations = [.. request.Operations.Select(operation =>
            {
                string? known = Array.Find(knownOperations, k => string.Equals(k, operation.Op.Trim(), StringComparison.OrdinalIgnoreCase));
                return known is null || known == operation.Op ? operation : operation with { Op = known };
            })],
        };
}
