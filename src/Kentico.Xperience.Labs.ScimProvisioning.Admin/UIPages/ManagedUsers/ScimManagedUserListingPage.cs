using System.Globalization;

using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Data;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

[assembly: UIPage(
    parentType: typeof(ScimProvisioningApplication),
    slug: "managed-users",
    uiPageType: typeof(ScimManagedUserListingPage),
    name: "Managed users",
    templateName: TemplateNames.LISTING,
    order: 300,
    Icon = Icons.User)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Administration users the identity provider manages (<see cref="ScimUserColumns.Managed"/>).
/// </summary>
internal sealed class ScimManagedUserListingPage(
    IUIPermissionEvaluator permissionEvaluator,
    ScimUserService userService) : ListingPage
{
    protected override string ObjectType => UserInfo.OBJECT_TYPE;

    public override async Task ConfigurePage()
    {
        bool canUpdate = (await permissionEvaluator.Evaluate(SystemPermissions.UPDATE)).Succeeded;

        PageConfiguration.Caption = "Managed users";
        PageConfiguration.QueryModifiers.AddModifier((query, _) => query.WhereTrue(ScimUserColumns.Managed));

        PageConfiguration.ColumnConfigurations
            .AddColumn(nameof(UserInfo.UserName), "User name", searchable: true, sortable: true, defaultSortDirection: SortTypeEnum.Asc, minWidth: 20)
            .AddColumn(nameof(UserInfo.Email), "Email", searchable: true, sortable: true)
            .AddColumn(nameof(UserInfo.UserGUID), "SCIM ID", searchable: true,
                formatter: (value, _) => value is Guid id ? id.ToString("D", CultureInfo.InvariantCulture) : string.Empty)
            .AddColumn(ScimUserColumns.ExternalId, "External ID", searchable: true,
                formatter: (value, _) => value as string is { Length: > 0 } text ? text : "—")
            .AddComponentColumn(
                nameof(UserInfo.UserEnabled),
                NamedComponentCellComponentNames.SIMPLE_STATUS_COMPONENT,
                "Status",
                sortable: true,
                modelRetriever: (value, row) => Convert.ToBoolean(row[nameof(UserInfo.UserEnabled)], CultureInfo.InvariantCulture)
                    ? ScimStatusCells.Success("Enabled")
                    : ScimStatusCells.Neutral("Disabled", "Deactivated by the identity provider."))
            .AddColumn(nameof(UserInfo.UserLastModified), "Last change", sortable: true, minWidth: 12,
                formatter: (value, _) => ScimAdminText.FormatDateTime(value, empty: "—"));

        PageConfiguration.TableActions.AddCommandWithConfirmation(new AddCommandParameters(nameof(StopManaging), "Stop managing")
        {
            Icon = Icons.ChainBroken,
            Destructive = true,
            Title = "Stop managing",
            ConfirmationParameters = new ConfirmationWithContentParameters
            {
                Confirmation = "Stop managing this user? The user, its roles, and its access stay; SCIM group memberships are removed. The identity provider adopts the user again the next time it sends the user.",
                ConfirmationButton = "Stop managing",
            },
            ActionStateEvaluator = (action, _, _) =>
            {
                action.Disabled = !canUpdate;
                return Task.CompletedTask;
            },
        });

        await base.ConfigurePage();
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public Task<ICommandResponse<RowActionResult>> StopManaging(int id)
    {
        var response = ResponseFrom(new RowActionResult(reload: true));
        return Task.FromResult(userService.StopManaging(id)
            ? response.AddSuccessMessage("The user is no longer managed by SCIM.")
            : response.AddErrorMessage("The user no longer exists or is not managed by SCIM."));
    }
}
