using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;

using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

/// <summary>
/// A SCIM response: status, optional <c>application/scim+json</c> body, optional <c>Location</c> header.
/// </summary>
internal sealed class ScimResult : IResult, IStatusCodeHttpResult, IContentTypeHttpResult
{
    private ScimResult(int statusCode, JsonNode? body, string? location)
    {
        StatusCode = statusCode;
        Body = body;
        Location = location;
    }

    public int StatusCode { get; }

    int? IStatusCodeHttpResult.StatusCode => StatusCode;

    public string? ContentType => Body is null ? null : ScimMediaTypes.Scim;

    public JsonNode? Body { get; }

    public string? Location { get; }

    /// <summary>200 with a body.</summary>
    public static ScimResult Ok(JsonNode body) => new(StatusCodes.Status200OK, body, null);

    /// <summary>201 with a body and <c>Location</c>.</summary>
    public static ScimResult Created(JsonNode body, string location) => new(StatusCodes.Status201Created, body, location);

    /// <summary>204 without a body.</summary>
    public static ScimResult NoContent() => new(StatusCodes.Status204NoContent, null, null);

    /// <summary>A SCIM <c>Error</c> response for the exception.</summary>
    public static ScimResult Error(ScimException exception) => new(exception.StatusCode, exception.ToError().ToJson(), null);

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var response = httpContext.Response;
        response.StatusCode = StatusCode;
        if (Location is not null)
        {
            response.Headers.Location = Location;
        }

        if (StatusCode == StatusCodes.Status401Unauthorized)
        {
            response.Headers.WWWAuthenticate = "Bearer";
        }

        if (Body is null)
        {
            return;
        }

        response.Headers[HeaderNames.CacheControl] = "no-store";
        response.ContentType = ScimMediaTypes.Scim;
        await response.WriteAsync(ScimJson.Serialize(Body), httpContext.RequestAborted);
    }

    /// <summary>
    /// Writes a SCIM error directly to the response (used outside endpoints, e.g. by the authentication handler).
    /// </summary>
    public static Task WriteErrorAsync(HttpContext httpContext, ScimException exception) => Error(exception).ExecuteAsync(httpContext);
}
