using System.Net;
using System.Net.Sockets;

namespace Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

/// <summary>
/// Samples request log entries for rejected requests (401, 403, 429): the first rejection per key in each
/// <see cref="Window"/> is logged, later ones are only counted and reported with the next logged entry.
/// Keeps a request flood from filling the request log table.
/// Memory stays bounded: at most <see cref="MaxKeys"/> keys of a few dozen characters plus a counter each; once full,
/// new keys share one overflow bucket per rejection kind.
/// </summary>
internal sealed class ScimRejectionThrottle(TimeProvider timeProvider)
{
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    internal const int MaxKeys = 10_000;

    private const string OverflowClient = "*";

    private readonly Lock syncRoot = new();
    private readonly Dictionary<string, Bucket> buckets = new(StringComparer.Ordinal);
    private DateTimeOffset nextPrune = DateTimeOffset.MinValue;

    /// <summary>
    /// Whether to log this rejection.
    /// </summary>
    /// <param name="kind">Rejection kind, for example <c>401-invalid</c>.</param>
    /// <param name="client">Client key, from <see cref="ClientKey"/> or a token prefix.</param>
    /// <param name="suppressed">When logging: rejections of this key not logged in the previous window.</param>
    public bool ShouldLog(string kind, string client, out int suppressed)
    {
        var now = timeProvider.GetUtcNow();
        lock (syncRoot)
        {
            string key = $"{kind}|{client}";
            if (!buckets.TryGetValue(key, out var bucket))
            {
                if (buckets.Count >= MaxKeys)
                {
                    PruneExpired(now);
                }

                if (buckets.Count >= MaxKeys)
                {
                    key = $"{kind}|{OverflowClient}";
                    buckets.TryGetValue(key, out bucket);
                }
            }

            if (bucket is null || now >= bucket.WindowEnd)
            {
                suppressed = bucket?.Suppressed ?? 0;
                buckets[key] = new Bucket(now + Window);
                return true;
            }

            bucket.Suppressed++;
            suppressed = 0;
            return false;
        }
    }

    /// <summary>
    /// The client's address for throttling: IPv4 as is, IPv6 by its /64 prefix (one subnet per site).
    /// Uses only the connection's address, never forwarded headers.
    /// </summary>
    public static string ClientKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        byte[] bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString() + "/64";
    }

    // Under a flood of new keys, scan for expired buckets at most once per window
    private void PruneExpired(DateTimeOffset now)
    {
        if (now < nextPrune)
        {
            return;
        }

        nextPrune = now + Window;
        foreach (string expired in buckets.Where(b => now >= b.Value.WindowEnd).Select(b => b.Key).ToList())
        {
            buckets.Remove(expired);
        }
    }

    private sealed class Bucket(DateTimeOffset windowEnd)
    {
        public DateTimeOffset WindowEnd { get; } = windowEnd;

        public int Suppressed { get; set; }
    }
}
