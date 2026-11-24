using CMS.DataEngine;

using Kentico.Xperience.Labs.ScimProvisioning.Data;

using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.ScimProvisioning.Settings;

/// <summary>
/// Settings from the single <see cref="ScimSettingsInfo"/> row, falling back to <see cref="ScimProvisioningOptions"/>.
/// Cached for <see cref="CacheDuration"/> per instance (PLAN D10).
/// </summary>
internal sealed class ScimSettingsService(
    IInfoProvider<ScimSettingsInfo> settingsProvider,
    IOptionsMonitor<ScimProvisioningOptions> options,
    TimeProvider timeProvider) : IScimSettingsService
{
    internal static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly Lock syncRoot = new();
    private ScimSettings? cached;
    private DateTimeOffset cachedUntil;

    public ScimSettings GetSettings()
    {
        var now = timeProvider.GetUtcNow();
        lock (syncRoot)
        {
            if (cached is not null && now < cachedUntil)
            {
                return cached;
            }
        }

        var settings = Load();
        lock (syncRoot)
        {
            cached = settings;
            cachedUntil = now + CacheDuration;
        }

        return settings;
    }

    public void SaveSettings(ScimSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var row = GetRow() ?? new ScimSettingsInfo();
        row.ScimSettingsMode = settings.Mode.ToString();
        row.ScimSettingsAllowAdministratorRoleMapping = settings.AllowAdministratorRoleMapping;
        row.ScimSettingsAdoptionExclusions = ScimSettings.FormatExclusions(settings.AdoptionExclusions);
        row.ScimSettingsLogRetentionDays = ScimSettings.AtLeastOne(settings.LogRetentionDays, ScimSettings.DefaultLogRetentionDays);
        row.ScimSettingsRateLimitPerMinute = ScimSettings.AtLeastOne(settings.RateLimitPerMinute, ScimSettings.DefaultRateLimitPerMinute);
        row.ScimSettingsLastModified = timeProvider.GetLocalNow().DateTime;
        settingsProvider.Set(row);

        lock (syncRoot)
        {
            cached = null;
        }
    }

    private ScimSettings Load()
    {
        var defaults = ScimSettings.FromOptions(options.CurrentValue);
        var row = GetRow();
        if (row is null)
        {
            return defaults;
        }

        return new ScimSettings(
            ScimSettings.ParseMode(row.ScimSettingsMode, defaults.Mode),
            row.ScimSettingsAllowAdministratorRoleMapping,
            ScimSettings.ParseExclusions(row.ScimSettingsAdoptionExclusions),
            ScimSettings.AtLeastOne(row.ScimSettingsLogRetentionDays, defaults.LogRetentionDays),
            ScimSettings.AtLeastOne(row.ScimSettingsRateLimitPerMinute, defaults.RateLimitPerMinute))
        {
            LastModified = row.ScimSettingsLastModified,
        };
    }

    private ScimSettingsInfo? GetRow() =>
        settingsProvider.Get()
            .OrderBy(nameof(ScimSettingsInfo.ScimSettingsID))
            .TopN(1)
            .FirstOrDefault();
}
