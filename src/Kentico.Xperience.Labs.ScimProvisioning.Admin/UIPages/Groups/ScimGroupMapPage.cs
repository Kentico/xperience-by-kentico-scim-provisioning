using System.Globalization;
using System.Text;

using CMS.DataEngine;
using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Admin.Base.FormAnnotations;
using Kentico.Xperience.Admin.Base.Forms;
using Kentico.Xperience.Admin.Base.Forms.Internal;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Data;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

[assembly: UIPage(
    parentType: typeof(ScimGroupListingPage),
    slug: PageParameterConstants.PARAMETERIZED_SLUG,
    uiPageType: typeof(ScimGroupMapPage),
    name: "Map role",
    templateName: TemplateNames.EDIT,
    order: 0)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Maps one SCIM group to a role, or unmaps it. Saving runs the role recompute for the group's members
/// (<see cref="ScimGroupService.MapRole"/>), not only the stored mapping.
/// </summary>
internal sealed class ScimGroupMapPage(
    IFormItemCollectionProvider formItemCollectionProvider,
    IFormDataBinder formDataBinder,
    IInfoProvider<ScimGroupInfo> groupProvider,
    IRoleInfoProvider roleProvider,
    IScimSettingsService settingsService,
    ScimGroupService groupService) : ModelEditPage<ScimGroupMapModel>(formItemCollectionProvider, formDataBinder)
{
    private const string UNMAPPED_VALUE = "0";

    private ScimGroupMapModel? model;

    [PageParameter(typeof(IntPageModelBinder))]
    public int GroupId { get; set; }

    protected override ScimGroupMapModel Model => model ??= new ScimGroupMapModel
    {
        RoleId = (Group?.ScimGroupRoleID ?? 0).ToString(CultureInfo.InvariantCulture),
    };

    private ScimGroupInfo? Group => field ??= groupProvider.Get(GroupId);

    public override async Task ConfigurePage()
    {
        await base.ConfigurePage();

        if (Group is null)
        {
            PageConfiguration.Headline = "Map role";
            PageConfiguration.ErrorMessage = "The group no longer exists.";
            PageConfiguration.EditMode = FormEditMode.Disabled;
            return;
        }

        PageConfiguration.Headline = $"Map role: {Group.ScimGroupDisplayName}";
        PageConfiguration.SubmitConfiguration.Label = "Save";
        PageConfiguration.Callouts =
        [
            new CalloutConfiguration
            {
                Headline = "How mapping works",
                Content = "Members of a mapped group get its role; when you change or remove the mapping, members lose the old role unless another mapped group grants it, and their administration sessions end at the next security check. Roles that no group maps are never changed.",
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnDesk,
            },
        ];
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public override Task<ICommandResponse> Submit(FormSubmissionCommandArguments args) => base.Submit(args);

    protected override async Task<ICollection<IFormItem>> GetFormItems()
    {
        var items = await base.GetFormItems();
        var dropDown = items.OfType<DropDownComponent>()
            .FirstOrDefault(i => string.Equals(i.Name, nameof(ScimGroupMapModel.RoleId), StringComparison.OrdinalIgnoreCase));
        if (dropDown is not null)
        {
            dropDown.Properties.Options = BuildRoleOptions();
            dropDown.Properties.OptionsValueSeparator = ";";
        }

        return items;
    }

    protected override Task<ICommandResponse> ProcessFormData(ScimGroupMapModel model, ICollection<IFormItem> formItems)
    {
        if (Group is null)
        {
            return Task.FromResult<ICommandResponse>(ResponseFrom(new FormSubmissionResult(FormSubmissionStatus.ValidationFailure))
                .AddErrorMessage("The group no longer exists."));
        }

        int roleId = int.TryParse(model.RoleId, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
        try
        {
            string outcome = groupService.MapRole(Group.ScimGroupID, roleId);
            return Task.FromResult<ICommandResponse>(ResponseFrom(new FormSubmissionResult(FormSubmissionStatus.ValidationSuccess))
                .AddSuccessMessage(outcome == "No changes" ? "No changes." : $"{outcome}. Members' roles were updated."));
        }
        catch (ScimException ex)
        {
            return Task.FromResult<ICommandResponse>(ResponseFrom(new FormSubmissionResult(FormSubmissionStatus.ValidationFailure))
                .AddErrorMessage(ex.Detail));
        }
    }

    /// <summary>
    /// "Unmapped" and every role; Administrator only when the setting allows it or the group already has it.
    /// </summary>
    private string BuildRoleOptions()
    {
        bool allowAdministrator = settingsService.GetSettings().AllowAdministratorRoleMapping;
        int currentRoleId = Group?.ScimGroupRoleID ?? 0;

        var options = new StringBuilder();
        options.Append(UNMAPPED_VALUE).Append(";Unmapped (grants no role)");
        foreach (var role in roleProvider.Get().OrderBy(nameof(RoleInfo.RoleDisplayName)))
        {
            bool isAdministrator = string.Equals(role.RoleName, RoleName.ADMINISTRATOR, StringComparison.OrdinalIgnoreCase);
            if (isAdministrator && !allowAdministrator && role.RoleID != currentRoleId)
            {
                continue;
            }

            // Separator characters in a display name would break the option list
            string text = role.RoleDisplayName.Replace(";", ",", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
            options.Append('\n').Append(role.RoleID.ToString(CultureInfo.InvariantCulture)).Append(';').Append(text)
                .Append(" (").Append(role.RoleName).Append(')');
        }

        return options.ToString();
    }
}

/// <summary>
/// Form of <see cref="ScimGroupMapPage"/>.
/// </summary>
internal sealed class ScimGroupMapModel
{
    [RequiredValidationRule]
    [DropDownComponent(
        Label = "Role",
        ExplanationText = "The Administrator role is listed only when Settings allow mapping a group to it.",
        Order = 1)]
    public string? RoleId { get; set; }
}
