namespace Kentico.Xperience.Labs.ScimProvisioning.Data;

/// <summary>
/// Names of the SCIM module and its classes in the Xperience database.
/// </summary>
public static class ScimModuleNames
{
    /// <summary>
    /// Code name of the module (resource) that owns the SCIM classes. The <c>CMS</c> prefix makes Xperience treat it
    /// as a system module, so <c>--kxp-codegen</c> in the host application does not generate classes that duplicate
    /// the Info classes this package ships (outside development mode). Keep it unchanged.
    /// </summary>
    public const string ModuleName = "CMS.Labs.ScimProvisioning";

    /// <summary>
    /// Code name the module had in pre-release builds. The installer renames a module with this name.
    /// </summary>
    public const string LegacyModuleName = "KenticoLabs.ScimProvisioning";

    /// <summary>
    /// Display name of the module.
    /// </summary>
    public const string ModuleDisplayName = "SCIM Provisioning (Labs)";
}
