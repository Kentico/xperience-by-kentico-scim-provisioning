using System.Globalization;

using CMS.DataEngine;
using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Admin.Base.Filters;
using Kentico.Xperience.Admin.Base.FormAnnotations;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Data;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

[assembly: UIPage(
    parentType: typeof(ScimProvisioningApplication),
    slug: "activity",
    uiPageType: typeof(ScimActivityListingPage),
    name: "Activity",
    templateName: TemplateNames.LISTING,
    order: 400,
    Icon = Icons.LogActivity)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// The SCIM request log, newest first, filterable by status and resource type. No request bodies or tokens are logged.
/// </summary>
[UIEvaluatePermission(SystemPermissions.VIEW)]
internal sealed class ScimActivityListingPage(IScimSettingsService settingsService) : ListingPage
{
    protected override string ObjectType => ScimRequestLogInfo.OBJECT_TYPE;

    public override Task ConfigurePage()
    {
        int retentionDays = settingsService.GetSettings().LogRetentionDays;

        PageConfiguration.Caption = "Activity";
        PageConfiguration.Callouts =
        [
            new CalloutConfiguration
            {
                Headline = "Requests from identity providers",
                Content = string.Create(CultureInfo.InvariantCulture,
                    $"Every SCIM request is logged without its body or token and kept for {retentionDays} days (Settings)."),
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnDesk,
            },
        ];
        PageConfiguration.FilterConfiguration.FormModel = new ScimActivityFilterModel();

        PageConfiguration.ColumnConfigurations
            .AddColumn(nameof(ScimRequestLogInfo.ScimRequestLogTime), "Time", sortable: true, defaultSortDirection: SortTypeEnum.Desc, minWidth: 14,
                formatter: (value, _) => ScimAdminText.FormatTimestamp(value))
            .AddColumn(nameof(ScimRequestLogInfo.ScimRequestLogMethod), "Method", sortable: true, maxWidth: 8)
            .AddColumn(nameof(ScimRequestLogInfo.ScimRequestLogPath), "Path", searchable: true, minWidth: 20)
            .AddComponentColumn(
                nameof(ScimRequestLogInfo.ScimRequestLogStatus),
                NamedComponentCellComponentNames.SIMPLE_STATUS_COMPONENT,
                "Status",
                sortable: true,
                modelRetriever: (value, _) => ScimStatusCells.ForHttpStatus(Convert.ToInt32(value, CultureInfo.InvariantCulture)))
            .AddColumn(nameof(ScimRequestLogInfo.ScimRequestLogResourceType), "Resource", sortable: true,
                formatter: (value, _) => value as string is { Length: > 0 } text ? text : "—")
            .AddColumn(nameof(ScimRequestLogInfo.ScimRequestLogOutcome), "Outcome", searchable: true, minWidth: 20)
            .AddColumn(nameof(ScimRequestLogInfo.ScimRequestLogTokenPrefix), "Token", visible: false,
                formatter: (value, _) => value as string is { Length: > 0 } prefix ? $"xpscim_{prefix}_…" : "—");

        return base.ConfigurePage();
    }
}

/// <summary>
/// Filter of <see cref="ScimActivityListingPage"/>.
/// </summary>
internal sealed class ScimActivityFilterModel
{
    [DropDownComponent(
        Label = "Status",
        Placeholder = "Any",
        Options = "2xx;Success (2xx)\n4xx;Client error (4xx)\n5xx;Server error (5xx)",
        Order = 0)]
    [FilterCondition(BuilderType = typeof(ScimStatusClassConditionBuilder), ColumnName = nameof(ScimRequestLogInfo.ScimRequestLogStatus))]
    [FilterLabel("Status")]
    public string? StatusClass { get; set; }

    [DropDownComponent(
        Label = "Resource",
        Placeholder = "Any",
        Options = "User;Users\nGroup;Groups\nDiscovery;Discovery\n-;None (rejected requests)",
        Order = 1)]
    [FilterCondition(BuilderType = typeof(ScimResourceTypeConditionBuilder), ColumnName = nameof(ScimRequestLogInfo.ScimRequestLogResourceType))]
    [FilterLabel("Resource")]
    public string? ResourceType { get; set; }
}

/// <summary>
/// <c>2xx</c>, <c>4xx</c>, or <c>5xx</c> → status range.
/// </summary>
internal sealed class ScimStatusClassConditionBuilder : IWhereConditionBuilder
{
    public Task<IWhereCondition> Build(string columnName, object value)
    {
        var where = new WhereCondition();
        if (value is string { Length: 3 } text && text.EndsWith("xx", StringComparison.Ordinal) && char.IsAsciiDigit(text[0]))
        {
            int from = (text[0] - '0') * 100;
            where.WhereGreaterOrEquals(columnName, from).WhereLessThan(columnName, from + 100);
        }

        return Task.FromResult<IWhereCondition>(where);
    }
}

/// <summary>
/// Resource type equality; <c>-</c> matches entries without one (requests rejected before routing, e.g. 401).
/// </summary>
internal sealed class ScimResourceTypeConditionBuilder : IWhereConditionBuilder
{
    public Task<IWhereCondition> Build(string columnName, object value)
    {
        var where = new WhereCondition();
        if (value is not string { Length: > 0 } text)
        {
            return Task.FromResult<IWhereCondition>(where);
        }

        if (text == "-")
        {
            where.Where(w => w.WhereNull(columnName).Or().WhereEquals(columnName, string.Empty));
        }
        else
        {
            where.WhereEquals(columnName, text);
        }

        return Task.FromResult<IWhereCondition>(where);
    }
}
