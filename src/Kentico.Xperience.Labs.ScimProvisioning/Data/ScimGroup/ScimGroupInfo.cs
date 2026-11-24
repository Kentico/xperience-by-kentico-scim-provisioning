namespace Kentico.Xperience.Labs.ScimProvisioning.Data;

/// <summary>
/// Object type configuration for <see cref="ScimGroupInfo"/> (kept out of the generated file).
/// </summary>
public partial class ScimGroupInfo
{
    static ScimGroupInfo() =>
        // Runtime data pushed by the identity provider, not source-controlled configuration (PLAN D6)
        TYPEINFO.ContinuousIntegrationSettings.Enabled = false;
}
