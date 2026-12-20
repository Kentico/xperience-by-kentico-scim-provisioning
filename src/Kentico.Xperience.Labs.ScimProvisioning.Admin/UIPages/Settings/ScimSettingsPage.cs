using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Admin.Base.FormAnnotations;
using Kentico.Xperience.Admin.Base.Forms;
using Kentico.Xperience.Admin.Base.Forms.Internal;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

[assembly: UIPage(
    parentType: typeof(ScimProvisioningApplication),
    slug: "settings",
    uiPageType: typeof(ScimSettingsPage),
    name: "Settings",
    templateName: TemplateNames.EDIT,
    order: 500,
    Icon = Icons.Cogwheel)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// SCIM settings (PLAN D12), saved through <see cref="IScimSettingsService"/> so its cache is cleared.
/// </summary>
[UIEvaluatePermission(SystemPermissions.VIEW)]
internal sealed class ScimSettingsPage(
    IFormItemCollectionProvider formItemCollectionProvider,
    IFormDataBinder formDataBinder,
    IScimSettingsService settingsService,
    IUIPermissionEvaluator permissionEvaluator) : ModelEditPage<ScimSettingsModel>(formItemCollectionProvider, formDataBinder)
{
    private ScimSettingsModel? model;

    protected override ScimSettingsModel Model => model ??= ScimSettingsModel.From(settingsService.GetSettings());

    public override async Task ConfigurePage()
    {
        await base.ConfigurePage();

        var settings = settingsService.GetSettings();
        PageConfiguration.Headline = "Settings";
        PageConfiguration.SubmitConfiguration.Label = "Save";
        PageConfiguration.Callouts =
        [
            new CalloutConfiguration
            {
                Headline = settings.LastModified is null ? "Configuration defaults apply" : "Saved settings apply",
                Content = settings.LastModified is { } saved
                    ? $"Last saved {ScimAdminText.FormatDateTime(saved)}. The KenticoLabsScimProvisioning section in appsettings.json no longer applies, except RequireHttps. Changes take effect within 30 seconds."
                    : "These values come from the KenticoLabsScimProvisioning section in appsettings.json until you save this page. Changes take effect within 30 seconds.",
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnDesk,
            },
        ];

        if (!(await permissionEvaluator.Evaluate(SystemPermissions.UPDATE)).Succeeded)
        {
            PageConfiguration.EditMode = FormEditMode.Disabled;
        }
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public override Task<ICommandResponse> Submit(FormSubmissionCommandArguments args) => base.Submit(args);

    protected override Task<ICommandResponse> ProcessFormData(ScimSettingsModel model, ICollection<IFormItem> formItems)
    {
        settingsService.SaveSettings(model.ToSettings());
        return Task.FromResult<ICommandResponse>(ResponseFrom(new FormSubmissionResult(FormSubmissionStatus.ValidationSuccess))
            .AddSuccessMessage("Settings saved."));
    }
}

/// <summary>
/// Form of <see cref="ScimSettingsPage"/>.
/// </summary>
internal sealed class ScimSettingsModel
{
    [RequiredValidationRule]
    [RadioGroupComponent(
        Label = "Mode",
        Options = "LifecycleAndRoles;Lifecycle and roles: users and groups, group membership grants mapped roles\nLifecycleOnly;Lifecycle only: users only, roles come from elsewhere (for example sign-in claims)",
        Inline = false,
        Order = 1)]
    public string Mode { get; set; } = nameof(ScimProvisioningMode.LifecycleAndRoles);

    [CheckBoxComponent(
        Label = "Allow mapping groups to the Administrator role",
        ExplanationText = "Off by default: anyone who controls such a group in the identity provider can create administrators.",
        Order = 2)]
    public bool AllowAdministratorRoleMapping { get; set; }

    [TextAreaComponent(
        Label = "Adoption exclusions",
        ExplanationText = "User names SCIM never adopts, one per line. The built-in administrator account is always excluded.",
        MinRowsNumber = 3,
        Order = 3)]
    public string? AdoptionExclusions { get; set; }

    [RequiredValidationRule]
    [MinimumIntegerValueValidationRule(1)]
    [MaximumIntegerValueValidationRule(3650)]
    [NumberInputComponent(Label = "Log retention (days)", ExplanationText = "Activity entries older than this are deleted.", Order = 4)]
    public int LogRetentionDays { get; set; } = ScimSettings.DefaultLogRetentionDays;

    [RequiredValidationRule]
    [MinimumIntegerValueValidationRule(1)]
    [MaximumIntegerValueValidationRule(100000)]
    [NumberInputComponent(Label = "Rate limit (requests per minute per token)", ExplanationText = "Requests over the limit get 429 Too Many Requests.", Order = 5)]
    public int RateLimitPerMinute { get; set; } = ScimSettings.DefaultRateLimitPerMinute;

    public static ScimSettingsModel From(ScimSettings settings) => new()
    {
        Mode = settings.Mode.ToString(),
        AllowAdministratorRoleMapping = settings.AllowAdministratorRoleMapping,
        AdoptionExclusions = string.Join('\n', settings.AdoptionExclusions),
        LogRetentionDays = settings.LogRetentionDays,
        RateLimitPerMinute = settings.RateLimitPerMinute,
    };

    public ScimSettings ToSettings() => new(
        ScimSettings.ParseMode(Mode, ScimProvisioningMode.LifecycleAndRoles),
        AllowAdministratorRoleMapping,
        ScimSettings.ParseExclusions(AdoptionExclusions),
        LogRetentionDays,
        RateLimitPerMinute);
}
