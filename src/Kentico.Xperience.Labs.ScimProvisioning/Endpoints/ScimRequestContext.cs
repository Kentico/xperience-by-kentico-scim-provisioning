using System.Security.Claims;

using Kentico.Xperience.Labs.ScimProvisioning.Auth;

using Microsoft.AspNetCore.Http;

namespace Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

/// <summary>
/// What a SCIM handler did, for the request log: resource type, resource id, and a short outcome.
/// </summary>
internal sealed class ScimRequestContext
{
    private static readonly object itemKey = new();

    public string? ResourceType { get; set; }

    public string? ResourceId { get; set; }

    public string? Outcome { get; set; }

    /// <summary>
    /// The context of the current request (created on first use).
    /// </summary>
    public static ScimRequestContext Get(HttpContext httpContext)
    {
        if (httpContext.Items.TryGetValue(itemKey, out object? value) && value is ScimRequestContext context)
        {
            return context;
        }

        context = new ScimRequestContext();
        httpContext.Items[itemKey] = context;
        return context;
    }

    /// <summary>
    /// Records the resource and outcome of the request.
    /// </summary>
    public static void Set(HttpContext httpContext, string resourceType, string? resourceId, string outcome)
    {
        var context = Get(httpContext);
        context.ResourceType = resourceType;
        context.ResourceId = resourceId;
        context.Outcome = outcome;
    }

    /// <summary>
    /// Builds a log entry for the request with the given status and fallback outcome.
    /// </summary>
    public static ScimRequestLogEntry CreateLogEntry(HttpContext httpContext, int status, string fallbackOutcome)
    {
        var context = Get(httpContext);
        return new ScimRequestLogEntry(
            httpContext.Request.Method,
            httpContext.Request.Path.Value ?? string.Empty,
            status,
            context.ResourceType,
            context.ResourceId,
            context.Outcome ?? fallbackOutcome,
            httpContext.User.FindFirstValue(ScimAuthenticationDefaults.TokenPrefixClaim));
    }
}
