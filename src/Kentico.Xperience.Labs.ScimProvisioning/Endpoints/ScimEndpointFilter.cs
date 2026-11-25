using System.Globalization;
using System.Security.Claims;

using Kentico.Xperience.Labs.ScimProvisioning.Auth;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

/// <summary>
/// Runs around every <c>/scim/v2</c> endpoint: per-token rate limit (429 with <c>Retry-After</c>), exceptions to
/// SCIM <c>Error</c> responses, and the request log.
/// </summary>
internal sealed partial class ScimEndpointFilter(
    ScimRateLimiter rateLimiter,
    IScimRequestLogService requestLog,
    ILogger<ScimEndpointFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        IResult result;
        try
        {
            string tokenKey = httpContext.User.FindFirstValue(ScimAuthenticationDefaults.TokenIdClaim) ?? string.Empty;
            if (rateLimiter.TryAcquire(tokenKey) is { } retryAfter)
            {
                httpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                throw ScimException.TooManyRequests("The rate limit for this token was exceeded.");
            }

            result = await next(context) as IResult ?? ScimResult.NoContent();
        }
        catch (ScimException ex)
        {
            result = ScimResult.Error(ex);
            ScimRequestContext.Get(httpContext).Outcome = ex.Detail;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogUnexpectedError(logger, ex, httpContext.Request.Method, httpContext.Request.Path);
            var error = new ScimException(StatusCodes.Status500InternalServerError, null, "An unexpected error occurred.");
            result = ScimResult.Error(error);
            ScimRequestContext.Get(httpContext).Outcome = $"Error: {ex.GetType().Name}";
        }

        int status = (result as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status200OK;
        var entry = ScimRequestContext.CreateLogEntry(httpContext, status, status < 400 ? "OK" : "Failed");
        if (status == StatusCodes.Status429TooManyRequests)
        {
            // A token over its rate limit gets one log entry per minute, not one per rejected request
            requestLog.LogRejected(entry, "429", httpContext.User.FindFirstValue(ScimAuthenticationDefaults.TokenIdClaim) ?? string.Empty);
        }
        else
        {
            requestLog.Log(entry);
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "SCIM request {Method} {Path} failed.")]
    private static partial void LogUnexpectedError(ILogger logger, Exception exception, string method, string path);
}
