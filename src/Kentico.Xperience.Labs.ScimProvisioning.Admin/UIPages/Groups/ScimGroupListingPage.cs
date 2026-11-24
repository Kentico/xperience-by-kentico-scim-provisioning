using System.Globalization;

using CMS.Base;
using CMS.DataEngine;
using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Data;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

[assembly: UIPage(
    parentType: typeof(ScimProvisioningApplication),
    slug: "groups",
    uiPageType: typeof(ScimGroupListingPage),
    name: "Groups",
    templateName: TemplateNames.LISTING,
    order: 200,
    Icon = Icons.Users)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// SCIM groups pushed by the identity provider and the roles they grant. Unmapped groups are listed first; mapped groups
/// whose name differs from the role code name are flagged. Mapping changes go through <see cref="ScimGroupService.MapRole"/>.
/// </summary>
internal sealed class ScimGroupListingPage(
    IInfoProvider<ScimGroupMemberInfo> memberProvider,
    IRoleInfoProvider roleProvider,
    IScimSettingsService settingsService,
    IUIPermissionEvaluator permissionEvaluator,
    ScimGroupService groupService) : ListingPage
{
    private const string MEMBERS_COLUMN = "ScimGroupMembers";
    private const string STATUS_COLUMN = "ScimGroupMappingStatus";

    private Dictionary<int, RoleInfo>? roles;
    private Dictionary<int, int>? memberCounts;

    protected override string ObjectType => ScimGroupInfo.OBJECT_TYPE;

    public override async Task ConfigurePage()
    {
        bool canUpdate = (await permissionEvaluator.Evaluate(SystemPermissions.UPDATE)).Succeeded;

        PageConfiguration.Caption = "Groups";
        var callout = settingsService.GetSettings().GroupsEnabled
            ? new CalloutConfiguration
            {
                Headline = "Map groups to roles",
                Content = "Select a group to map it to a role. A group named like a role's code name is mapped automatically when the identity provider pushes it. Unmapped groups grant nothing.",
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnDesk,
            }
            : new CalloutConfiguration
            {
                Headline = "Groups are disabled",
                Content = "SCIM provisioning runs in lifecycle-only mode, so the identity provider cannot push groups or memberships. Existing mappings and the roles they granted stay. Change the mode in Settings.",
                Type = CalloutType.FriendlyWarning,
                Placement = CalloutPlacement.OnDesk,
            };
        PageConfiguration.Callouts = [callout];

        PageConfiguration.ColumnConfigurations
            .AddColumn(nameof(ScimGroupInfo.ScimGroupDisplayName), "IdP group", searchable: true, sortable: true, minWidth: 20)
            .AddColumn(nameof(ScimGroupInfo.ScimGroupRoleID), "Mapped role", sortable: true, defaultSortDirection: SortTypeEnum.Asc,
                formatter: (value, _) => FindRole(value)?.RoleDisplayName ?? "—")
            .AddComponentColumn(
                STATUS_COLUMN,
                NamedComponentCellComponentNames.SIMPLE_STATUS_COMPONENT,
                "Status",
                loadedExternally: true,
                modelRetriever: (_, row) => GetMappingStatus(row))
            .AddComponentColumn(
                MEMBERS_COLUMN,
                NamedComponentCellComponentNames.STRING_COMPONENT,
                "Members",
                loadedExternally: true,
                modelRetriever: (_, row) => new StringNamedComponentCellProps
                {
                    Value = GetMemberCount(row).ToString(CultureInfo.InvariantCulture),
                });

        // Selecting a row opens the mapping form
        PageConfiguration.AddEditRowAction<ScimGroupMapPage>();
        PageConfiguration.TableActions
            .AddCommandWithConfirmation(new AddCommandParameters(nameof(Unmap), "Unmap")
            {
                Icon = Icons.ChainBroken,
                Destructive = true,
                Title = "Unmap",
                ConfirmationParameters = new ConfirmationWithContentParameters
                {
                    Confirmation = "Unmap this group? Its members lose the role unless another mapped group grants it.",
                    ConfirmationButton = "Unmap",
                },
                ActionStateEvaluator = (action, row, _) =>
                {
                    action.Disabled = !canUpdate || FindRole(row[nameof(ScimGroupInfo.ScimGroupRoleID)]) is null;
                    return Task.CompletedTask;
                },
            });

        await base.ConfigurePage();
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public Task<ICommandResponse<RowActionResult>> Unmap(int id)
    {
        var response = ResponseFrom(new RowActionResult(reload: true));
        try
        {
            string outcome = groupService.MapRole(id, 0);
            return Task.FromResult(response.AddSuccessMessage($"{outcome}. Members' roles were updated."));
        }
        catch (ScimException ex)
        {
            return Task.FromResult(response.AddErrorMessage(ex.Detail));
        }
    }

    private RoleInfo? FindRole(object? roleId)
    {
        roles ??= roleProvider.Get().ToDictionary(r => r.RoleID);
        return roleId is int id && roles.TryGetValue(id, out var role) ? role : null;
    }

    private int GetMemberCount(IDataContainer row)
    {
        memberCounts ??= memberProvider.Get()
            .Column(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID))
            .GetListResult<int>()
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        return row[nameof(ScimGroupInfo.ScimGroupID)] is int groupId && memberCounts.TryGetValue(groupId, out int count) ? count : 0;
    }

    private SimpleStatusNamedComponentCellProps GetMappingStatus(IDataContainer row)
    {
        var role = FindRole(row[nameof(ScimGroupInfo.ScimGroupRoleID)]);
        if (role is null)
        {
            return ScimStatusCells.Warning("Unmapped", "Members get no role from this group. Map it to a role.");
        }

        string groupName = Convert.ToString(row[nameof(ScimGroupInfo.ScimGroupDisplayName)], CultureInfo.InvariantCulture) ?? string.Empty;
        if (!string.Equals(groupName, role.RoleName, StringComparison.Ordinal))
        {
            return ScimStatusCells.Info("Name differs", $"The group name differs from the role code name '{role.RoleName}': the mapping was set manually.");
        }

        return ScimStatusCells.Success("Mapped", "The group name matches the role code name.");
    }
}
