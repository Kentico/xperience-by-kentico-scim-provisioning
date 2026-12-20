using Kentico.Xperience.Labs.ScimProvisioning.Auth;
using Kentico.Xperience.Labs.ScimProvisioning.Endpoints;
using Kentico.Xperience.Labs.ScimProvisioning.Installation;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kentico.Xperience.Labs.ScimProvisioning;

/// <summary>
/// Registers SCIM Provisioning.
/// </summary>
public static class ScimProvisioningServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SCIM Provisioning services, the <c>ScimBearer</c> authentication scheme (never a default scheme),
    /// and its authorization policy. Options come from the <c>KenticoLabsScimProvisioning</c> configuration section.
    /// Then call <c>app.MapScimProvisioning()</c> after <c>app.UseKentico()</c>.
    /// </summary>
    public static IServiceCollection AddScimProvisioning(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<ScimProvisioningOptions>(configuration.GetSection(ScimProvisioningOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<ScimRequestProcessor>();
        services.AddSingleton<IScimSettingsService, ScimSettingsService>();
        services.AddSingleton<ScimRateLimiter>();
        services.AddSingleton<ScimRejectionThrottle>();
        services.AddSingleton<IScimRequestLogService, ScimRequestLogService>();
        services.AddSingleton<ScimModuleInstaller>();

        services.AddScoped<ScimTokenService>();
        services.AddScoped<IScimTokenService>(sp => sp.GetRequiredService<ScimTokenService>());
        services.AddScoped<IScimTokenValidator>(sp => sp.GetRequiredService<ScimTokenService>());
        services.AddScoped<ScimAdministratorGuard>();
        services.AddScoped<ScimRoleSynchronizer>();
        services.AddScoped<ScimUserService>();
        services.AddScoped<ScimGroupService>();

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, ScimBearerAuthenticationHandler>(ScimAuthenticationDefaults.AuthenticationScheme, displayName: null, _ => { });

        services.AddAuthorizationBuilder()
            .AddPolicy(ScimAuthenticationDefaults.AuthorizationPolicy, policy => policy
                .AddAuthenticationSchemes(ScimAuthenticationDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());

        return services;
    }
}
