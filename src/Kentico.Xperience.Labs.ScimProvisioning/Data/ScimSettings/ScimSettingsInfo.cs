namespace Kentico.Xperience.Labs.ScimProvisioning.Data;

/// <summary>
/// Object type configuration for <see cref="ScimSettingsInfo"/> (kept out of the generated file).
/// </summary>
public partial class ScimSettingsInfo
{
    static ScimSettingsInfo() =>
        // Settings are owned by administrators per environment (PLAN D6, D12)
        TYPEINFO.ContinuousIntegrationSettings.Enabled = false;
}
