using CMS.Core;
using CMS.DataEngine;

using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.Extensions.Logging;

namespace Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

/// <summary>
/// One request log entry. No request bodies, query strings, or token values (PLAN D13).
/// </summary>
internal sealed record ScimRequestLogEntry(
    string Method,
    string Path,
    int Status,
    string? ResourceType,
    string? ResourceId,
    string Outcome,
    string? TokenPrefix);

/// <summary>
/// Writes the SCIM request log.
/// </summary>
internal interface IScimRequestLogService
{
    /// <summary>
    /// Writes an entry. Never throws: a logging failure must not fail the SCIM request.
    /// </summary>
    public void Log(ScimRequestLogEntry entry);

    /// <summary>
    /// Writes an entry for a rejected request (401, 403, 429), sampled per <paramref name="kind"/> and
    /// <paramref name="client"/> by <see cref="ScimRejectionThrottle"/>. Never throws.
    /// </summary>
    public void LogRejected(ScimRequestLogEntry entry, string kind, string client);
}

/// <summary>
/// Stores entries in <see cref="ScimRequestLogInfo"/> and removes entries older than the retention at most once an hour,
/// triggered by writes (PLAN D13).
/// </summary>
internal sealed partial class ScimRequestLogService(
    IInfoProvider<ScimRequestLogInfo> logProvider,
    IScimSettingsService settingsService,
    ScimRejectionThrottle rejectionThrottle,
    TimeProvider timeProvider,
    ILogger<ScimRequestLogService> logger) : IScimRequestLogService
{
    internal static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    internal static readonly TimeSpan SuppressionWarningInterval = TimeSpan.FromMinutes(15);

    public void LogRejected(ScimRequestLogEntry entry, string kind, string client)
    {
        if (!rejectionThrottle.ShouldLog(kind, client, out int suppressed))
        {
            logger.LogWithIntervalPolicy(
                LoggingIntervalPolicy.OncePerPeriod("scim-rejected-requests-sampled", SuppressionWarningInterval),
                log => LogRejectionsSampled(log));
            return;
        }

        Log(suppressed == 0 ? entry : entry with { Outcome = $"{entry.Outcome} (+{suppressed} more in the previous minute)" });
    }

    private readonly Lock syncRoot = new();
    private DateTimeOffset nextCleanup = DateTimeOffset.MinValue;

    public void Log(ScimRequestLogEntry entry)
    {
        try
        {
            var now = timeProvider.GetLocalNow();
            logProvider.Set(new ScimRequestLogInfo
            {
                ScimRequestLogTime = now.DateTime,
                ScimRequestLogMethod = Truncate(entry.Method, 10),
                ScimRequestLogPath = Truncate(entry.Path, 450),
                ScimRequestLogStatus = entry.Status,
                ScimRequestLogResourceType = Truncate(entry.ResourceType, 20),
                ScimRequestLogResourceId = Truncate(entry.ResourceId, 100),
                ScimRequestLogOutcome = Truncate(entry.Outcome, 450),
                ScimRequestLogTokenPrefix = Truncate(entry.TokenPrefix, 16),
            });

            CleanUpIfDue(now);
        }
        catch (Exception ex)
        {
            LogWriteFailed(logger, ex);
        }
    }

    private void CleanUpIfDue(DateTimeOffset now)
    {
        lock (syncRoot)
        {
            if (now < nextCleanup)
            {
                return;
            }

            nextCleanup = now + CleanupInterval;
        }

        var cutoff = now.DateTime.AddDays(-settingsService.GetSettings().LogRetentionDays);
        logProvider.BulkDelete(
            new WhereCondition().WhereLessThan(nameof(ScimRequestLogInfo.ScimRequestLogTime), cutoff),
            new BulkDeleteSettings());
    }

    private static string Truncate(string? value, int maxLength)
    {
        string text = value ?? string.Empty;
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write the SCIM request log.")]
    private static partial void LogWriteFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "SCIM is rejecting repeated requests (missing or invalid token, HTTP instead of HTTPS, or rate limit); the request log keeps one entry per client and minute.")]
    private static partial void LogRejectionsSampled(ILogger logger);
}
