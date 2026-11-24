using System.Globalization;

using Kentico.Xperience.Labs.ScimProvisioning.Settings;

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Shared labels and formats of the SCIM Provisioning application.
/// </summary>
internal static class ScimAdminText
{
    public const string NEVER = "Never";

    public const string DATE_TIME_FORMAT = "yyyy-MM-dd HH:mm";

    public const string TIMESTAMP_FORMAT = "yyyy-MM-dd HH:mm:ss";

    public static string ModeLabel(ScimProvisioningMode mode) => mode switch
    {
        ScimProvisioningMode.LifecycleOnly => "Lifecycle only",
        ScimProvisioningMode.LifecycleAndRoles => "Lifecycle and roles",
        _ => mode.ToString(),
    };

    /// <summary>
    /// Date and time with seconds, for request log entries.
    /// </summary>
    public static string FormatTimestamp(object? value) =>
        value is DateTime dateTime && dateTime != DateTime.MinValue
            ? dateTime.ToString(TIMESTAMP_FORMAT, CultureInfo.InvariantCulture)
            : "—";

    public static string FormatDateTime(DateTime value) =>
        value == DateTime.MinValue ? NEVER : value.ToString(DATE_TIME_FORMAT, CultureInfo.InvariantCulture);

    /// <summary>
    /// Formats a nullable date column value from a listing row (<see cref="DBNull"/> or <see langword="null"/> when empty).
    /// </summary>
    public static string FormatDateTime(object? value, string empty = NEVER) =>
        value is DateTime dateTime && dateTime != DateTime.MinValue
            ? dateTime.ToString(DATE_TIME_FORMAT, CultureInfo.InvariantCulture)
            : empty;
}
