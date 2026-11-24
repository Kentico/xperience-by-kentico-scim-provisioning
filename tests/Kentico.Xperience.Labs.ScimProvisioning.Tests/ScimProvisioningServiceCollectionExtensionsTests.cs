using Microsoft.Extensions.DependencyInjection;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests;

public class ScimProvisioningServiceCollectionExtensionsTests
{
    [Test]
    public void AddScimProvisioning_Returns_Same_ServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddScimProvisioning();

        Assert.That(result, Is.SameAs(services));
    }
}
