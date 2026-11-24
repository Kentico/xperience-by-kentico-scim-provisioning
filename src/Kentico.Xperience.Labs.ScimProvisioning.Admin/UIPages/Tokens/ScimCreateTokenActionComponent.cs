using Kentico.Xperience.Admin.Base;

namespace Kentico.Xperience.Labs.ScimProvisioning.Admin.UIPages;

/// <summary>
/// "Create token" header action of <see cref="ScimTokenListingPage"/>: opens the create dialog
/// (Client/src/tokens/ScimCreateTokenComponent.tsx), which calls <see cref="ScimTokenListingPage.CreateToken"/>.
/// </summary>
internal sealed class ScimCreateTokenActionComponent : ActionComponent<ScimCreateTokenActionProperties, ScimCreateTokenActionClientProperties>
{
    // The client loads "<name>Component": ScimCreateTokenComponent
    public override string ClientComponentName => "@kentico/xperience-labs-scim-provisioning-admin/ScimCreateToken";

    protected override Task ConfigureClientProperties(ScimCreateTokenActionClientProperties clientProperties)
    {
        clientProperties.CommandName = nameof(ScimTokenListingPage.CreateToken);
        return base.ConfigureClientProperties(clientProperties);
    }
}

internal sealed class ScimCreateTokenActionProperties : IActionComponentProperties
{
}

internal sealed class ScimCreateTokenActionClientProperties : IActionComponentClientProperties
{
    public string ComponentName { get; init; } = string.Empty;

    public string CommandName { get; set; } = string.Empty;
}
