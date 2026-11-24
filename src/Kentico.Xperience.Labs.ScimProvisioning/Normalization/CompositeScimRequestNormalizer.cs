using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Normalization;

/// <summary>
/// Runs several normalizers in order. <see cref="CreateDefault"/> gives the set the provider uses.
/// </summary>
internal sealed class CompositeScimRequestNormalizer : IScimRequestNormalizer
{
    public CompositeScimRequestNormalizer(IEnumerable<IScimRequestNormalizer> normalizers) => Normalizers = [.. normalizers];

    /// <summary>
    /// The normalizers, in the order they run.
    /// </summary>
    public IReadOnlyList<IScimRequestNormalizer> Normalizers { get; }

    /// <summary>
    /// The default set, in order: operation names, Entra member removal, dotted names, unsupported attributes,
    /// User <c>displayName</c>, boolean strings.
    /// </summary>
    public static CompositeScimRequestNormalizer CreateDefault() => new(
    [
        new OperationNameNormalizer(),
        new MemberRemovalValueNormalizer(),
        new DottedAttributeNameNormalizer(),
        new UnsupportedAttributeNormalizer(),
        new UserDisplayNameNormalizer(),
        new BooleanStringNormalizer(),
    ]);

    public ScimPatchRequest Normalize(ScimPatchRequest request, ScimResourceSchema schema)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(schema);

        return Normalizers.Aggregate(request, (current, normalizer) => normalizer.Normalize(current, schema));
    }
}
