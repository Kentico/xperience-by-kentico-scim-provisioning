using Kentico.Xperience.Admin.Base;

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Props for the built-in simple status table cell (<see cref="NamedComponentCellComponentNames.SIMPLE_STATUS_COMPONENT"/>).
/// </summary>
internal static class ScimStatusCells
{
    public static SimpleStatusNamedComponentCellProps Success(string label, string? tooltip = null) =>
        Create(label, Icons.CheckCircle, Color.SuccessIcon, Color.SuccessText, tooltip);

    public static SimpleStatusNamedComponentCellProps Warning(string label, string? tooltip = null) =>
        Create(label, Icons.ExclamationTriangle, Color.WarningIcon, Color.WarningText, tooltip);

    public static SimpleStatusNamedComponentCellProps Alert(string label, string? tooltip = null) =>
        Create(label, Icons.TimesCircle, Color.AlertIcon, Color.AlertText, tooltip);

    public static SimpleStatusNamedComponentCellProps Info(string label, string? tooltip = null) =>
        Create(label, Icons.ICircle, Color.InfoIcon, Color.InfoText, tooltip);

    public static SimpleStatusNamedComponentCellProps Neutral(string label, string? tooltip = null) =>
        Create(label, Icons.MinusCircle, Color.IconLowEmphasis, Color.TextLowEmphasis, tooltip);

    public static SimpleStatusNamedComponentCellProps ForToken(ScimTokenStatus status) => status switch
    {
        ScimTokenStatus.Active => Success("Active"),
        ScimTokenStatus.Expired => Neutral("Expired", "The token is past its expiry date and is rejected."),
        ScimTokenStatus.Revoked => Alert("Revoked", "The token was revoked and is rejected."),
        _ => Neutral(status.ToString()),
    };

    /// <summary>
    /// HTTP status of a request log entry: 2xx success, 4xx warning, 5xx alert.
    /// </summary>
    public static SimpleStatusNamedComponentCellProps ForHttpStatus(int status) => status switch
    {
        >= 200 and < 300 => Success(status.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        >= 500 => Alert(status.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        _ => Warning(status.ToString(System.Globalization.CultureInfo.InvariantCulture)),
    };

    private static SimpleStatusNamedComponentCellProps Create(string label, string iconName, Color iconColor, Color labelColor, string? tooltip) =>
        new()
        {
            Label = label,
            IconName = iconName,
            IconColor = iconColor,
            LabelColor = labelColor,
            TooltipText = tooltip,
        };
}
