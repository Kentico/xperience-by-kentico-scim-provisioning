using System.Globalization;
using System.Text.Json.Nodes;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// SCIM <c>Error</c> response body (RFC 7644 §3.12). <c>status</c> is serialized as a string, as the RFC requires.
/// </summary>
internal sealed class ScimError
{
    public ScimError(int status, string? scimType, string? detail)
    {
        Status = status;
        ScimType = scimType;
        Detail = detail;
    }

    /// <summary>HTTP status code.</summary>
    public int Status { get; }

    /// <summary>RFC 7644 <c>scimType</c> code, or <see langword="null"/>.</summary>
    public string? ScimType { get; }

    /// <summary>Human-readable detail, or <see langword="null"/>.</summary>
    public string? Detail { get; }

    /// <summary>
    /// Builds the response body.
    /// </summary>
    public JsonObject ToJson()
    {
        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.Schemas] = new JsonArray(ScimJson.String(ScimSchemaUris.Error));
        json["status"] = Status.ToString(CultureInfo.InvariantCulture);
        if (ScimType is not null)
        {
            json["scimType"] = ScimType;
        }

        if (Detail is not null)
        {
            json["detail"] = Detail;
        }

        return json;
    }
}
