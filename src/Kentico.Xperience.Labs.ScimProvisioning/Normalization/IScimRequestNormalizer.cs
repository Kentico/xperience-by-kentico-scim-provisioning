using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Rewrites a PATCH request before the spec-strict <see cref="ScimPatchEngine"/> runs, turning a known IdP deviation
/// (mostly Microsoft Entra, see source plan "Okta and Entra compatibility") into spec form.
/// Implementations must leave spec-correct input unchanged and be idempotent.
/// </summary>
internal interface IScimRequestNormalizer
{
    /// <summary>
    /// Returns the normalized request (may be the same instance when nothing changed).
    /// </summary>
    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema);
}
