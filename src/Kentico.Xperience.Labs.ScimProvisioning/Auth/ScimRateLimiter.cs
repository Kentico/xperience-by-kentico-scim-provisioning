using System.Threading.RateLimiting;

using Kentico.Xperience.Labs.ScimProvisioning.Settings;

namespace Kentico.Xperience.Labs.ScimProvisioning.Auth;

/// <summary>
/// Per-token fixed window rate limit (PLAN D10), with the limit read from the settings on each request so admin
/// changes apply without a restart. Uses <c>System.Threading.RateLimiting</c> directly from the SCIM endpoint filter,
/// so the host app does not need to add the rate limiting middleware.
/// </summary>
internal sealed class ScimRateLimiter(IScimSettingsService settingsService) : IDisposable
{
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<(string Token, int Limit)> limiter = PartitionedRateLimiter.Create<(string Token, int Limit), (string Token, int Limit)>(
        key => RateLimitPartition.GetFixedWindowLimiter(key, k => new FixedWindowRateLimiterOptions
        {
            PermitLimit = k.Limit,
            Window = Window,
            QueueLimit = 0,
            AutoReplenishment = true,
        }));

    /// <summary>
    /// Takes one permit for the token.
    /// </summary>
    /// <returns><see langword="null"/> when allowed; otherwise how long the client should wait.</returns>
    public TimeSpan? TryAcquire(string tokenKey)
    {
        int limit = settingsService.GetSettings().RateLimitPerMinute;
        using var lease = limiter.AttemptAcquire((tokenKey, limit));
        if (lease.IsAcquired)
        {
            return null;
        }

        return lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : Window;
    }

    public void Dispose() => limiter.Dispose();
}
