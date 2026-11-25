using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;

using Kentico.Xperience.Labs.ScimProvisioning.Endpoints;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Kentico.Xperience.Labs.ScimProvisioning.Auth;

/// <summary>
/// Authenticates SCIM requests with a bearer token (PLAN D11) and rejects non-HTTPS requests when
/// <see cref="ScimProvisioningOptions.RequireHttps"/> is on (PLAN D9). Challenges write SCIM <c>Error</c> bodies:
/// 401 with <c>WWW-Authenticate: Bearer</c>, or 403 for HTTP requests.
/// </summary>
internal sealed class ScimBearerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IScimTokenValidator tokenValidator,
    IOptionsMonitor<ScimProvisioningOptions> scimOptions,
    IScimRequestLogService requestLog) : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    private const string BearerPrefix = "Bearer ";

    private static readonly object failureKey = new();

    private enum Failure
    {
        Missing,
        Invalid,
        HttpsRequired,
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (scimOptions.CurrentValue.RequireHttps && !Request.IsHttps)
        {
            return Task.FromResult(Fail(Failure.HttpsRequired, "HTTPS is required."));
        }

        string? header = Request.Headers[HeaderNames.Authorization];
        if (string.IsNullOrEmpty(header) || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Fail(Failure.Missing, "Missing bearer token."));
        }

        var token = tokenValidator.Validate(header[BearerPrefix.Length..].Trim());
        if (token is null)
        {
            return Task.FromResult(Fail(Failure.Invalid, "Invalid, revoked, or expired token."));
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, token.ScimTokenName),
                new Claim(ScimAuthenticationDefaults.TokenIdClaim, token.ScimTokenGuid.ToString("D", CultureInfo.InvariantCulture)),
                new Claim(ScimAuthenticationDefaults.TokenPrefixClaim, token.ScimTokenPrefix),
            ],
            Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var exception = Context.Items.TryGetValue(failureKey, out object? failure) && failure is Failure.HttpsRequired
            ? ScimException.Forbidden("HTTPS is required.")
            : ScimException.Unauthorized();

        await ScimResult.WriteErrorAsync(Context, exception);
        requestLog.LogRejected(
            ScimRequestContext.CreateLogEntry(Context, exception.StatusCode, Describe(failure)),
            $"{exception.StatusCode}-{failure ?? Failure.Missing}",
            ScimRejectionThrottle.ClientKey(Context.Connection.RemoteIpAddress));
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        var exception = ScimException.Forbidden("The token is not allowed to access this resource.");
        await ScimResult.WriteErrorAsync(Context, exception);
        requestLog.LogRejected(
            ScimRequestContext.CreateLogEntry(Context, exception.StatusCode, exception.Detail),
            "403-forbidden",
            ScimRejectionThrottle.ClientKey(Context.Connection.RemoteIpAddress));
    }

    private AuthenticateResult Fail(Failure failure, string message)
    {
        Context.Items[failureKey] = failure;
        return AuthenticateResult.Fail(message);
    }

    private static string Describe(object? failure) => failure switch
    {
        Failure.HttpsRequired => "Rejected: HTTPS is required",
        Failure.Invalid => "Rejected: invalid, revoked, or expired token",
        _ => "Rejected: missing bearer token",
    };
}
