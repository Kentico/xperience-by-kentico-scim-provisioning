using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Path helpers shared by the normalizers. Invalid paths are left alone so the engine reports them.
/// </summary>
internal static class ScimNormalizerPaths
{
    /// <summary>
    /// Parses a PATCH path, or returns <see langword="null"/> when it is invalid.
    /// </summary>
    public static ScimPatchPath? TryParse(string? path)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            return ScimFilterParser.ParsePatchPath(path);
        }
        catch (ScimException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether the path belongs to the resource's core schema (no URN, or the resource schema URN).
    /// </summary>
    public static bool IsCoreSchema(ScimPatchPath path, ScimResourceSchema schema) =>
        path.SchemaUrn is null || string.Equals(path.SchemaUrn, schema.Id, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the operation is <c>add</c> or <c>replace</c> (any case).
    /// </summary>
    public static bool IsAddOrReplace(ScimPatchOperation operation) =>
        string.Equals(operation.Op, ScimPatchOperation.Add, StringComparison.OrdinalIgnoreCase)
        || string.Equals(operation.Op, ScimPatchOperation.Replace, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a key is exactly one of the known resource schema URNs (an extension or core schema object).
    /// </summary>
    public static bool IsSchemaUrn(string key) =>
        ScimSchemaUris.ResourceSchemas.Any(s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
}
