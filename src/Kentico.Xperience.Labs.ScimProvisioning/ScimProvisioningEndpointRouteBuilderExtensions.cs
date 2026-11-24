using Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Kentico.Xperience.Labs.ScimProvisioning;

/// <summary>
/// Maps the SCIM 2.0 endpoint.
/// </summary>
public static class ScimProvisioningEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the SCIM 2.0 service provider endpoint under <c>/scim/v2</c>. Call after <c>app.UseKentico()</c>.
    /// The routes use their own bearer token scheme, no cookie authentication and no antiforgery.
    /// </summary>
    public static IEndpointConventionBuilder MapScimProvisioning(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return ScimEndpoints.Map(endpoints);
    }
}
