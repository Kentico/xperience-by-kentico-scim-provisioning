using Kentico.Xperience.Labs.ScimProvisioning.Auth;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests;

public class ScimProvisioningServiceCollectionExtensionsTests
{
    [Test]
    public void AddScimProvisioning_Returns_Same_ServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddScimProvisioning(new ConfigurationBuilder().Build());

        Assert.That(result, Is.SameAs(services));
    }

    [Test]
    public async Task AddScimProvisioning_Registers_Scheme_And_Policy()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScimProvisioning(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var scheme = await provider.GetRequiredService<IAuthenticationSchemeProvider>().GetSchemeAsync(ScimAuthenticationDefaults.AuthenticationScheme);
        var policy = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(ScimAuthenticationDefaults.AuthorizationPolicy);

        Assert.That(scheme, Is.Not.Null);
        Assert.That(policy, Is.Not.Null);
        Assert.That(policy!.AuthenticationSchemes, Is.EqualTo(new[] { ScimAuthenticationDefaults.AuthenticationScheme }));
    }

    [Test]
    public void AddScimProvisioning_Binds_Options_From_Configuration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["KenticoLabsScimProvisioning:RequireHttps"] = "false",
                ["KenticoLabsScimProvisioning:Mode"] = "LifecycleOnly",
                ["KenticoLabsScimProvisioning:AdoptionExclusions:0"] = "breakglass",
                ["KenticoLabsScimProvisioning:RateLimitPerMinute"] = "60",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddScimProvisioning(configuration);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<ScimProvisioningOptions>>().Value;

        Assert.That(options.RequireHttps, Is.False);
        Assert.That(options.Mode, Is.EqualTo(ScimProvisioningMode.LifecycleOnly));
        Assert.That(options.AdoptionExclusions, Is.EqualTo(new[] { "breakglass" }));
        Assert.That(options.RateLimitPerMinute, Is.EqualTo(60));
        Assert.That(options.LogRetentionDays, Is.EqualTo(30));
    }
}
