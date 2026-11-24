namespace Kentico.Xperience.Labs.ScimProvisioning;

/// <summary>
/// Names of the SCIM module and its classes in the Xperience database.
/// </summary>
public static class ScimModuleNames
{
    /// <summary>
    /// Code name of the module (resource) that owns the SCIM classes. The <c>CMS</c> prefix makes Xperience treat it
    /// as a system module, so <c>--kxp-codegen</c> in the host application does not generate classes that duplicate
    /// the Info classes this package ships (outside development mode). Keep it unchanged once released: the installer
    /// finds the module by it.
    /// </summary>
    public const string ModuleName = "CMS.Labs.ScimProvisioning";

    /// <summary>
    /// Display name of the module.
    /// </summary>
    public const string ModuleDisplayName = "Kentico Labs - SCIM Provisioning";

    /// <summary>
    /// Namespace of the module's class code names (<c>KenticoLabsScimProvisioning.&lt;Entity&gt;</c>), which also
    /// prefixes their object types and tables.
    /// </summary>
    public const string ClassNamespace = "KenticoLabsScimProvisioning";
}
