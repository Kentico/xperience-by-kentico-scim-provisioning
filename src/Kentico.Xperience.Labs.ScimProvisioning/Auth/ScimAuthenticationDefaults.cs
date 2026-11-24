namespace Kentico.Xperience.Labs.ScimProvisioning.Auth;

/// <summary>
/// Names of the SCIM authentication scheme, authorization policy, and claims. The scheme is never a default scheme,
/// so administration and live site authentication are not affected.
/// </summary>
public static class ScimAuthenticationDefaults
{
    /// <summary>
    /// Bearer token authentication scheme used only by the <c>/scim/v2</c> routes.
    /// </summary>
    public const string AuthenticationScheme = "ScimBearer";

    /// <summary>
    /// Authorization policy required by the <c>/scim/v2</c> routes.
    /// </summary>
    public const string AuthorizationPolicy = "ScimProvisioning";

    /// <summary>
    /// Claim with the lookup prefix of the token that authenticated the request.
    /// </summary>
    public const string TokenPrefixClaim = "scim:token_prefix";

    /// <summary>
    /// Claim with the GUID of the token that authenticated the request.
    /// </summary>
    public const string TokenIdClaim = "scim:token_id";
}
