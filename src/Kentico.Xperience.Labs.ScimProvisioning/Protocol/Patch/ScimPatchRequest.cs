using System.Text.Json.Nodes;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;

/// <summary>
/// One PATCH operation as sent by the client. <see cref="Op"/> is kept raw so normalizers can fix its casing;
/// the engine accepts only <c>add</c>, <c>remove</c>, and <c>replace</c>.
/// </summary>
/// <param name="Op">Operation name.</param>
/// <param name="Path">Attribute path, or <see langword="null"/> for a pathless operation.</param>
/// <param name="Value">Operation value, or <see langword="null"/>.</param>
internal sealed record ScimPatchOperation(string Op, string? Path, JsonNode? Value)
{
    public const string Add = "add";
    public const string Remove = "remove";
    public const string Replace = "replace";
}

/// <summary>
/// A PATCH request body (RFC 7644 §3.5.2, schema <c>urn:ietf:params:scim:api:messages:2.0:PatchOp</c>).
/// </summary>
internal sealed record ScimPatchRequest(IReadOnlyList<ScimPatchOperation> Operations)
{
    /// <summary>
    /// Most operations accepted in one PATCH request.
    /// </summary>
    public const int MaxOperations = 100;

    /// <summary>
    /// Most items accepted in one operation's array <c>value</c> (for example members added at once).
    /// </summary>
    public const int MaxValueItems = 1000;

    /// <summary>
    /// Parses a PATCH body.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidSyntax</c> when <c>schemas</c> lacks the PatchOp URN or <c>Operations</c> is missing or malformed.</exception>
    public static ScimPatchRequest Parse(JsonObject body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var json = body.Options?.PropertyNameCaseInsensitive == true ? body : ScimJson.CloneObject(body);

        bool hasPatchSchema = json[ScimAttributeNames.Schemas] is JsonArray schemas
            && schemas.Any(s => string.Equals(ScimJson.GetString(s), ScimSchemaUris.PatchOp, StringComparison.OrdinalIgnoreCase));
        if (!hasPatchSchema)
        {
            throw ScimException.InvalidSyntax($"The 'schemas' attribute must contain '{ScimSchemaUris.PatchOp}'.");
        }

        if (json["Operations"] is not JsonArray operations || operations.Count == 0)
        {
            throw ScimException.InvalidSyntax("The 'Operations' attribute must be a non-empty array.");
        }

        if (operations.Count > MaxOperations)
        {
            throw ScimException.InvalidValue($"A PATCH request can have at most {MaxOperations} operations.");
        }

        var result = new List<ScimPatchOperation>(operations.Count);
        foreach (var item in operations)
        {
            if (item is not JsonObject operation)
            {
                throw ScimException.InvalidSyntax("Each item of 'Operations' must be a JSON object.");
            }

            string op = ScimJson.GetString(operation["op"])
                ?? throw ScimException.InvalidSyntax("Each operation must have an 'op' string.");

            var pathNode = operation["path"];
            string? path = ScimJson.GetString(pathNode);
            if (pathNode is not null && path is null)
            {
                throw ScimException.InvalidPath("The operation 'path' must be a string.");
            }

            if (operation["value"] is JsonArray { Count: > MaxValueItems })
            {
                throw ScimException.InvalidValue($"An operation 'value' can have at most {MaxValueItems} items.");
            }

            result.Add(new ScimPatchOperation(op, string.IsNullOrWhiteSpace(path) ? null : path.Trim(), ScimJson.Clone(operation["value"])));
        }

        return new ScimPatchRequest(result);
    }

    /// <summary>
    /// Serializes the request back to its JSON form (useful for logging normalized requests and in tests).
    /// </summary>
    public JsonObject ToJson()
    {
        var operations = new JsonArray();
        foreach (var operation in Operations)
        {
            var item = ScimJson.CreateObject();
            item["op"] = operation.Op;
            if (operation.Path is not null)
            {
                item["path"] = operation.Path;
            }

            if (operation.Value is not null)
            {
                item["value"] = ScimJson.Clone(operation.Value);
            }

            operations.Add(item);
        }

        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.Schemas] = new JsonArray(ScimJson.String(ScimSchemaUris.PatchOp));
        json["Operations"] = operations;
        return json;
    }

    /// <summary>
    /// Serializes the request to a JSON string.
    /// </summary>
    public override string ToString() => ToJson().ToJsonString();
}
