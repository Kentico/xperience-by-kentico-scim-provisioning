namespace Kentico.Xperience.Labs.ScimProvisioning.Settings;

/// <summary>
/// The settings in effect: the saved database row, or the <see cref="ScimProvisioningOptions"/> defaults when none was saved.
/// </summary>
/// <param name="Mode">Which resources are served.</param>
/// <param name="AllowAdministratorRoleMapping">Whether a group may be mapped to the Administrator role.</param>
/// <param name="AdoptionExclusions">User names SCIM never adopts, besides the built-in <c>administrator</c>.</param>
/// <param name="LogRetentionDays">Days request log entries are kept (at least 1).</param>
/// <param name="RateLimitPerMinute">Requests one token may send per minute (at least 1).</param>
public sealed record ScimSettings(
    ScimProvisioningMode Mode,
    bool AllowAdministratorRoleMapping,
    IReadOnlyList<string> AdoptionExclusions,
    int LogRetentionDays,
    int RateLimitPerMinute)
{
    /// <summary>
    /// Default log retention in days.
    /// </summary>
    public const int DefaultLogRetentionDays = 30;

    /// <summary>
    /// Default per-token rate limit.
    /// </summary>
    public const int DefaultRateLimitPerMinute = 600;

    /// <summary>
    /// User name of the built-in administrator account, which SCIM never adopts.
    /// </summary>
    public const string BuiltInAdministratorUserName = "administrator";

    /// <summary>
    /// Whether <c>/Groups</c> is served.
    /// </summary>
    public bool GroupsEnabled => Mode == ScimProvisioningMode.LifecycleAndRoles;

    /// <summary>
    /// When the settings were last saved by an administrator; <see langword="null"/> while the configuration defaults apply.
    /// </summary>
    public DateTime? LastModified { get; init; }

    /// <summary>
    /// Whether SCIM may adopt an existing user with this user name (the built-in <c>administrator</c> and
    /// <see cref="AdoptionExclusions"/> are excluded; compared case-insensitively).
    /// </summary>
    public bool CanAdopt(string userName) =>
        !string.Equals(userName, BuiltInAdministratorUserName, StringComparison.OrdinalIgnoreCase)
        && !AdoptionExclusions.Contains(userName, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Settings from the configuration defaults.
    /// </summary>
    public static ScimSettings FromOptions(ScimProvisioningOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new ScimSettings(
            options.Mode,
            options.AllowAdministratorRoleMapping,
            NormalizeExclusions(options.AdoptionExclusions),
            AtLeastOne(options.LogRetentionDays, DefaultLogRetentionDays),
            AtLeastOne(options.RateLimitPerMinute, DefaultRateLimitPerMinute));
    }

    /// <summary>
    /// Parses a stored mode name; unknown or empty values fall back to <paramref name="fallback"/>.
    /// </summary>
    public static ScimProvisioningMode ParseMode(string? value, ScimProvisioningMode fallback) =>
        Enum.TryParse<ScimProvisioningMode>(value, ignoreCase: true, out var mode) && Enum.IsDefined(mode) ? mode : fallback;

    /// <summary>
    /// Splits newline-separated user names (blank lines and surrounding whitespace removed, duplicates dropped).
    /// </summary>
    public static IReadOnlyList<string> ParseExclusions(string? value) =>
        NormalizeExclusions((value ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Joins user names for storage, one per line.
    /// </summary>
    public static string FormatExclusions(IEnumerable<string> userNames) => string.Join('\n', NormalizeExclusions(userNames));

    internal static int AtLeastOne(int value, int fallback) => value >= 1 ? value : fallback;

    private static List<string> NormalizeExclusions(IEnumerable<string>? userNames) =>
        [.. (userNames ?? [])
            .Select(u => u.Trim())
            .Where(u => u.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}
