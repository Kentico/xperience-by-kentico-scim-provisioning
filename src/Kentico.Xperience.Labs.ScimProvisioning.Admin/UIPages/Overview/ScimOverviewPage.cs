using System.Globalization;

using CMS.DataEngine;
using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Auth;
using Kentico.Xperience.Labs.ScimProvisioning.Data;
using Kentico.Xperience.Labs.ScimProvisioning.Endpoints;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.AspNetCore.Http;

[assembly: UIPage(
    parentType: typeof(ScimProvisioningApplication),
    slug: "overview",
    uiPageType: typeof(ScimOverviewPage),
    name: "Overview",
    templateName: "@kentico/xperience-labs-scim-provisioning-admin/ScimOverview",
    order: 0,
    Icon = Icons.Home)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Setup values and current state: the base URL to give the identity provider, the mode, counts, and the last request.
/// Custom template (Client/src/overview) for the copy button.
/// </summary>
[UIEvaluatePermission(SystemPermissions.VIEW)]
internal sealed class ScimOverviewPage(
    IHttpContextAccessor httpContextAccessor,
    IScimSettingsService settingsService,
    IUserInfoProvider userProvider,
    IInfoProvider<ScimGroupInfo> groupProvider,
    IInfoProvider<ScimTokenInfo> tokenProvider,
    IInfoProvider<ScimRequestLogInfo> logProvider,
    TimeProvider timeProvider) : Page<ScimOverviewClientProperties>
{
    public override Task<ScimOverviewClientProperties> ConfigureTemplateProperties(ScimOverviewClientProperties properties)
    {
        var settings = settingsService.GetSettings();
        var now = timeProvider.GetLocalNow().DateTime;

        properties.BaseUrl = GetBaseUrl();
        properties.GroupsEnabled = settings.GroupsEnabled;
        properties.ModeLabel = ScimAdminText.ModeLabel(settings.Mode);
        properties.ManagedUsers = userProvider.Get().WhereTrue(ScimUserColumns.Managed).Count;
        properties.Groups = groupProvider.Get().Count;
        properties.UnmappedGroups = groupProvider.Get()
            .Where(w => w.WhereNull(nameof(ScimGroupInfo.ScimGroupRoleID)).Or().WhereEquals(nameof(ScimGroupInfo.ScimGroupRoleID), 0))
            .Count;
        properties.ActiveTokens = tokenProvider.Get()
            .WhereFalse(nameof(ScimTokenInfo.ScimTokenRevoked))
            .ToList()
            .Count(t => ScimTokenService.IsActive(t, now));

        var lastRequest = logProvider.Get()
            .OrderByDescending(nameof(ScimRequestLogInfo.ScimRequestLogTime))
            .TopN(1)
            .FirstOrDefault();
        if (lastRequest is not null)
        {
            properties.LastRequestTime = ScimAdminText.FormatTimestamp(lastRequest.ScimRequestLogTime);
            properties.LastRequestSummary = string.Create(
                CultureInfo.InvariantCulture,
                $"{lastRequest.ScimRequestLogMethod} {lastRequest.ScimRequestLogPath} → {lastRequest.ScimRequestLogStatus}");
        }

        return Task.FromResult(properties);
    }

    private string GetBaseUrl()
    {
        var request = httpContextAccessor.HttpContext?.Request;
        return request is null ? ScimEndpoints.RoutePrefix : ScimEndpoints.GetBaseUrl(request);
    }
}

/// <summary>
/// Properties of the <c>ScimOverviewTemplate</c> client template.
/// </summary>
internal sealed class ScimOverviewClientProperties : TemplateClientProperties
{
    public string BaseUrl { get; set; } = string.Empty;

    public string ModeLabel { get; set; } = string.Empty;

    public bool GroupsEnabled { get; set; }

    public int ManagedUsers { get; set; }

    public int Groups { get; set; }

    public int UnmappedGroups { get; set; }

    public int ActiveTokens { get; set; }

    public string? LastRequestTime { get; set; }

    public string? LastRequestSummary { get; set; }
}
