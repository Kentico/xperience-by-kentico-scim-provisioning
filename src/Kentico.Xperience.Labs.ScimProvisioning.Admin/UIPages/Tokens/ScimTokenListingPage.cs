using System.Globalization;

using CMS.Base;
using CMS.DataEngine;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;
using Kentico.Xperience.Labs.ScimProvisioning.Auth;
using Kentico.Xperience.Labs.ScimProvisioning.Data;

[assembly: UIPage(
    parentType: typeof(ScimProvisioningApplication),
    slug: "tokens",
    uiPageType: typeof(ScimTokenListingPage),
    name: "Tokens",
    templateName: TemplateNames.LISTING,
    order: 100,
    Icon = Icons.Key)]

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// Bearer tokens for identity providers. The secret of a new token is returned once by <see cref="CreateToken"/> to the
/// create dialog (Client/src/tokens) and never stored or shown again; the listing shows only the prefix.
/// </summary>
internal sealed class ScimTokenListingPage(
    IScimTokenService tokenService,
    IInfoProvider<ScimTokenInfo> tokenProvider,
    IUIPermissionEvaluator permissionEvaluator,
    TimeProvider timeProvider) : ListingPage
{
    private const int MAX_EXPIRY_DAYS = 3650;

    protected override string ObjectType => ScimTokenInfo.OBJECT_TYPE;

    public override async Task ConfigurePage()
    {
        bool canManage = (await permissionEvaluator.Evaluate(ScimPermissions.MANAGE_TOKENS)).Succeeded;

        PageConfiguration.Caption = "Tokens";
        PageConfiguration.Callouts =
        [
            new CalloutConfiguration
            {
                Headline = "One token per identity provider connection",
                Content = "Create a token, paste it into the identity provider's provisioning settings, and revoke it when you rotate it. The token is shown only once, right after you create it.",
                Type = CalloutType.QuickTip,
                Placement = CalloutPlacement.OnDesk,
            },
        ];

        PageConfiguration.HeaderActions.AddActionWithCustomComponent(
            new AddActionWithCustomComponentParameters("Create token", new ScimCreateTokenActionComponent())
            {
                Icon = Icons.Plus,
                Disabled = !canManage,
                Title = canManage ? "Create a bearer token for an identity provider" : "You need the Manage tokens permission",
            });

        PageConfiguration.ColumnConfigurations
            .AddColumn(nameof(ScimTokenInfo.ScimTokenName), "Name", searchable: true, sortable: true)
            .AddColumn(nameof(ScimTokenInfo.ScimTokenPrefix), "Prefix", tooltip: "Tokens start with xpscim_<prefix>_. Find it in the identity provider's settings to tell tokens apart.")
            .AddColumn(nameof(ScimTokenInfo.ScimTokenCreated), "Created", sortable: true, defaultSortDirection: SortTypeEnum.Desc, minWidth: 14,
                formatter: (value, _) => ScimAdminText.FormatDateTime(value))
            .AddColumn(nameof(ScimTokenInfo.ScimTokenExpiresAt), "Expires", sortable: true, minWidth: 14,
                formatter: (value, _) => ScimAdminText.FormatDateTime(value))
            .AddColumn(nameof(ScimTokenInfo.ScimTokenLastUsedAt), "Last used", sortable: true, minWidth: 14,
                formatter: (value, _) => ScimAdminText.FormatDateTime(value))
            .AddComponentColumn(
                nameof(ScimTokenInfo.ScimTokenRevoked),
                NamedComponentCellComponentNames.SIMPLE_STATUS_COMPONENT,
                "Status",
                modelRetriever: (_, row) => ScimStatusCells.ForToken(GetStatus(row)));

        PageConfiguration.TableActions.AddCommandWithConfirmation(
            new AddCommandParameters(nameof(Revoke), "Revoke")
            {
                Icon = Icons.BanSign,
                Destructive = true,
                Title = "Revoke",
                ConfirmationParameters = new ConfirmationWithContentParameters
                {
                    Confirmation = "Revoke this token? Identity providers that use it get 401 Unauthorized from now on. This cannot be undone.",
                    ConfirmationButton = "Revoke",
                },
                ActionStateEvaluator = (action, row, _) =>
                {
                    action.Disabled = !canManage || GetStatus(row) != ScimTokenStatus.Active;
                    return Task.CompletedTask;
                },
            })
            .AddCommandWithConfirmation(new AddCommandParameters(nameof(DeleteToken), "Delete")
            {
                Icon = Icons.Bin,
                Destructive = true,
                Title = "Delete (revoked or expired tokens only)",
                ConfirmationParameters = new ConfirmationWithContentParameters
                {
                    Confirmation = "Delete this token from the list?",
                    ConfirmationButton = "Delete",
                },
                ActionStateEvaluator = (action, row, _) =>
                {
                    action.Disabled = !canManage || GetStatus(row) == ScimTokenStatus.Active;
                    return Task.CompletedTask;
                },
            });

        await base.ConfigurePage();
    }

    /// <summary>
    /// Deletes a revoked or expired token. Active tokens must be revoked first, so a click cannot cut off an identity provider.
    /// </summary>
    [PageCommand(Permission = ScimPermissions.MANAGE_TOKENS)]
    public Task<ICommandResponse<RowActionResult>> DeleteToken(int id)
    {
        var response = ResponseFrom(new RowActionResult(reload: true));
        var token = tokenProvider.Get(id);
        if (token is null)
        {
            return Task.FromResult(response.AddErrorMessage("The token no longer exists."));
        }

        if (ScimTokenService.IsActive(token, timeProvider.GetLocalNow().DateTime))
        {
            return Task.FromResult(response.AddErrorMessage("Revoke the token before you delete it."));
        }

        tokenProvider.Delete(token);
        return Task.FromResult(response.AddSuccessMessage($"Token '{token.ScimTokenName}' was deleted."));
    }

    [PageCommand(Permission = ScimPermissions.MANAGE_TOKENS)]
    public Task<ICommandResponse<RowActionResult>> Revoke(int id)
    {
        var token = tokenProvider.Get(id);
        if (token is null)
        {
            return Task.FromResult(ResponseFrom(new RowActionResult(reload: true)).AddErrorMessage("The token no longer exists."));
        }

        tokenService.RevokeToken(id);
        return Task.FromResult(ResponseFrom(new RowActionResult(reload: true))
            .AddSuccessMessage($"Token '{token.ScimTokenName}' was revoked."));
    }

    /// <summary>
    /// Creates a token and returns its secret to the create dialog. The secret is not stored, logged, or returned again.
    /// </summary>
    [PageCommand(Permission = ScimPermissions.MANAGE_TOKENS)]
    public Task<ICommandResponse<ScimCreateTokenResult>> CreateToken(ScimCreateTokenArguments arguments)
    {
        string name = arguments?.Name?.Trim() ?? string.Empty;
        int days = arguments?.ExpiresInDays ?? 0;
        if (name.Length is 0 or > 200)
        {
            return Task.FromResult(ResponseFrom(ScimCreateTokenResult.Failed("Enter a name of 1 to 200 characters.")));
        }

        if (days is < 0 or > MAX_EXPIRY_DAYS)
        {
            return Task.FromResult(ResponseFrom(ScimCreateTokenResult.Failed("Choose a valid expiry.")));
        }

        DateTime? expiresAt = days == 0 ? null : timeProvider.GetLocalNow().DateTime.AddDays(days);
        var created = tokenService.CreateToken(name, expiresAt);

        return Task.FromResult(ResponseFrom(new ScimCreateTokenResult
        {
            Succeeded = true,
            Token = created.PlainTextToken,
            Name = created.Token.ScimTokenName,
            ExpiresAt = expiresAt is { } expiry ? ScimAdminText.FormatDateTime(expiry) : ScimAdminText.NEVER,
        }));
    }

    private ScimTokenStatus GetStatus(IDataContainer row)
    {
        if (Convert.ToBoolean(row[nameof(ScimTokenInfo.ScimTokenRevoked)], CultureInfo.InvariantCulture))
        {
            return ScimTokenStatus.Revoked;
        }

        return row[nameof(ScimTokenInfo.ScimTokenExpiresAt)] is DateTime expiresAt
            && expiresAt != DateTime.MinValue
            && expiresAt <= timeProvider.GetLocalNow().DateTime
            ? ScimTokenStatus.Expired
            : ScimTokenStatus.Active;
    }
}

internal enum ScimTokenStatus
{
    Active,
    Revoked,
    Expired,
}

/// <summary>
/// Data the create dialog sends.
/// </summary>
internal sealed class ScimCreateTokenArguments
{
    public string? Name { get; set; }

    /// <summary>
    /// Days until the token expires; 0 for no expiry.
    /// </summary>
    public int ExpiresInDays { get; set; }
}

/// <summary>
/// Result of <see cref="ScimTokenListingPage.CreateToken"/>.
/// </summary>
internal sealed class ScimCreateTokenResult
{
    public bool Succeeded { get; init; }

    public string? Error { get; init; }

    /// <summary>
    /// The bearer token. Present only in this response.
    /// </summary>
    public string? Token { get; init; }

    public string? Name { get; init; }

    public string? ExpiresAt { get; init; }

    public static ScimCreateTokenResult Failed(string error) => new() { Error = error };
}
