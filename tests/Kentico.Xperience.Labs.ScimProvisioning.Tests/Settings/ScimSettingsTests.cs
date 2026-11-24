using Kentico.Xperience.Labs.ScimProvisioning.Settings;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Settings;

public class ScimSettingsTests
{
    [Test]
    public void FromOptions_Uses_Plan_Defaults()
    {
        var settings = ScimSettings.FromOptions(new ScimProvisioningOptions());

        Assert.That(settings.Mode, Is.EqualTo(ScimProvisioningMode.LifecycleAndRoles));
        Assert.That(settings.GroupsEnabled, Is.True);
        Assert.That(settings.AllowAdministratorRoleMapping, Is.False);
        Assert.That(settings.AdoptionExclusions, Is.Empty);
        Assert.That(settings.LogRetentionDays, Is.EqualTo(30));
        Assert.That(settings.RateLimitPerMinute, Is.EqualTo(600));
        Assert.That(settings.LastModified, Is.Null);
    }

    [Test]
    public void FromOptions_Replaces_Values_Below_One_And_Normalizes_Exclusions()
    {
        var settings = ScimSettings.FromOptions(new ScimProvisioningOptions
        {
            Mode = ScimProvisioningMode.LifecycleOnly,
            LogRetentionDays = 0,
            RateLimitPerMinute = -5,
            AdoptionExclusions = [" breakglass ", "", "BreakGlass", "ops"],
        });

        Assert.That(settings.GroupsEnabled, Is.False);
        Assert.That(settings.LogRetentionDays, Is.EqualTo(30));
        Assert.That(settings.RateLimitPerMinute, Is.EqualTo(600));
        Assert.That(settings.AdoptionExclusions, Is.EqualTo(new[] { "breakglass", "ops" }));
    }

    [TestCase("LifecycleOnly", ScimProvisioningMode.LifecycleOnly)]
    [TestCase("lifecycleandroles", ScimProvisioningMode.LifecycleAndRoles)]
    [TestCase("", ScimProvisioningMode.LifecycleOnly)]
    [TestCase(null, ScimProvisioningMode.LifecycleOnly)]
    [TestCase("Unknown", ScimProvisioningMode.LifecycleOnly)]
    [TestCase("7", ScimProvisioningMode.LifecycleOnly)]
    public void ParseMode_Falls_Back_For_Unknown_Values(string? value, ScimProvisioningMode expected) =>
        Assert.That(ScimSettings.ParseMode(value, ScimProvisioningMode.LifecycleOnly), Is.EqualTo(expected));

    [Test]
    public void ParseExclusions_Splits_Lines() =>
        Assert.That(ScimSettings.ParseExclusions("alice\r\n\r\n  bob \nALICE\n"), Is.EqualTo(new[] { "alice", "bob" }));

    [Test]
    public void FormatExclusions_Joins_Lines_And_Round_Trips()
    {
        string stored = ScimSettings.FormatExclusions(["alice", " bob", ""]);

        Assert.That(stored, Is.EqualTo("alice\nbob"));
        Assert.That(ScimSettings.ParseExclusions(stored), Is.EqualTo(new[] { "alice", "bob" }));
    }

    [TestCase("administrator", false)]
    [TestCase("Administrator", false)]
    [TestCase("breakglass@example.com", false)]
    [TestCase("BREAKGLASS@example.com", false)]
    [TestCase("alice@example.com", true)]
    public void CanAdopt_Excludes_Builtin_Administrator_And_Exclusions(string userName, bool expected)
    {
        var settings = new ScimSettings(ScimProvisioningMode.LifecycleAndRoles, false, ["breakglass@example.com"], 30, 600);

        Assert.That(settings.CanAdopt(userName), Is.EqualTo(expected));
    }
}
