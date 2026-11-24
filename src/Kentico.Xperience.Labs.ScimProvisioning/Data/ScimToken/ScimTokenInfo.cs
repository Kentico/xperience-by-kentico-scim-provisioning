namespace Kentico.Xperience.Labs.ScimProvisioning.Data;

/// <summary>
/// Object type configuration for <see cref="ScimTokenInfo"/> (kept out of the generated file).
/// </summary>
public partial class ScimTokenInfo
{
    static ScimTokenInfo() =>
        // Token hashes must never land in source control (PLAN D6)
        TYPEINFO.ContinuousIntegrationSettings.Enabled = false;
}
