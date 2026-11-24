namespace Kentico.Xperience.Labs.ScimProvisioning.Data;

/// <summary>
/// Object type configuration for <see cref="ScimGroupMemberInfo"/> (kept out of the generated file). The generated
/// required dependencies on the group and the user delete a membership together with either of them.
/// </summary>
public partial class ScimGroupMemberInfo
{
    static ScimGroupMemberInfo() =>
        // Runtime data pushed by the identity provider (PLAN D6)
        TYPEINFO.ContinuousIntegrationSettings.Enabled = false;
}
