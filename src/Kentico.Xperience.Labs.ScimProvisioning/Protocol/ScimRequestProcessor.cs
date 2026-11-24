using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Normalization;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// Main entry point for write requests. Turns POST, PUT, and PATCH bodies into validated resources so the
/// Xperience layer only maps typed values. PUT and PATCH share the same validation (source plan "PATCH handling").
/// </summary>
/// <remarks>
/// Typical use in an endpoint:
/// <code>
/// var body = await ScimJson.ParseObjectAsync(request.Body, ct);
/// var current = mapper.ToScimUser(userInfo).ToJson();
/// var result = processor.Patch(ScimResourceSchema.User, current, body);
/// if (result.HasChanges) { var user = ScimUser.FromJson(result.Resource); /* write result.ChangedAttributes */ }
/// </code>
/// Register as a singleton: <c>new ScimRequestProcessor(CompositeScimRequestNormalizer.CreateDefault())</c>.
/// </remarks>
internal sealed class ScimRequestProcessor
{
    private readonly IScimRequestNormalizer normalizer;

    public ScimRequestProcessor(IScimRequestNormalizer normalizer) => this.normalizer = normalizer;

    /// <summary>
    /// Creates a processor with the default normalizers (Okta and Entra deviations).
    /// </summary>
    public ScimRequestProcessor()
        : this(CompositeScimRequestNormalizer.CreateDefault())
    {
    }

    /// <summary>
    /// POST: sanitizes and validates a new resource. Read it with <see cref="ScimUser.FromJson"/> / <see cref="ScimGroup.FromJson"/>.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c>.</exception>
    [SuppressMessage("Major Code Smell", "S2325:Methods and properties that don't access instance data should be static", Justification = "Instance API so endpoints use one injected processor for every write.")]
    public JsonObject PrepareCreate(ScimResourceSchema schema, JsonObject body) => ScimResourceBody.PrepareCreate(schema, body);

    /// <summary>
    /// PUT: replaces the read-write attributes of <paramref name="current"/> with those in <paramref name="body"/>.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c>.</exception>
    [SuppressMessage("Major Code Smell", "S2325:Methods and properties that don't access instance data should be static", Justification = "Instance API so endpoints use one injected processor for every write.")]
    public ScimChangeResult Replace(ScimResourceSchema schema, JsonObject current, JsonObject body) => ScimResourceBody.Replace(schema, current, body);

    /// <summary>
    /// PATCH: parses the PatchOp body, runs the normalizers, applies the operations to <paramref name="current"/>, and validates the result.
    /// </summary>
    /// <exception cref="ScimException">400 with <c>invalidSyntax</c>, <c>invalidPath</c>, <c>invalidFilter</c>, <c>invalidValue</c>, <c>mutability</c>, or <c>noTarget</c>.</exception>
    public ScimChangeResult Patch(ScimResourceSchema schema, JsonObject current, JsonObject body)
    {
        var request = ScimPatchRequest.Parse(body);
        return ScimPatchEngine.Apply(schema, current, normalizer.Normalize(request, schema));
    }
}
