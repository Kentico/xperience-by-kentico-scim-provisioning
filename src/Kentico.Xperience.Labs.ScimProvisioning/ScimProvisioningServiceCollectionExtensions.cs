using Microsoft.Extensions.DependencyInjection;

namespace Kentico.Xperience.Labs.ScimProvisioning;

public static class ScimProvisioningServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SCIM Provisioning services.
    /// </summary>
    public static IServiceCollection AddScimProvisioning(this IServiceCollection services) => services;
}
