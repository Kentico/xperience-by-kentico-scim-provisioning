using System.Net;

using Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Endpoints;

public class ScimRejectionThrottleTests
{
    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Test]
    public void Logs_First_Rejection_Per_Window_And_Counts_The_Rest()
    {
        var time = new ManualTimeProvider();
        var throttle = new ScimRejectionThrottle(time);

        Assert.That(throttle.ShouldLog("401-Invalid", "10.0.0.1", out int first), Is.True);
        Assert.That(first, Is.Zero);
        for (int i = 0; i < 5; i++)
        {
            Assert.That(throttle.ShouldLog("401-Invalid", "10.0.0.1", out _), Is.False);
        }

        time.Now += ScimRejectionThrottle.Window;

        Assert.That(throttle.ShouldLog("401-Invalid", "10.0.0.1", out int suppressed), Is.True);
        Assert.That(suppressed, Is.EqualTo(5));
    }

    [Test]
    public void Kinds_And_Clients_Are_Throttled_Separately()
    {
        var throttle = new ScimRejectionThrottle(new ManualTimeProvider());

        Assert.That(throttle.ShouldLog("401-Invalid", "10.0.0.1", out _), Is.True);
        Assert.That(throttle.ShouldLog("401-Missing", "10.0.0.1", out _), Is.True);
        Assert.That(throttle.ShouldLog("401-Invalid", "10.0.0.2", out _), Is.True);
    }

    [Test]
    public void New_Clients_Share_An_Overflow_Bucket_When_Full()
    {
        var throttle = new ScimRejectionThrottle(new ManualTimeProvider());
        for (int i = 0; i < ScimRejectionThrottle.MaxKeys; i++)
        {
            throttle.ShouldLog("401-Invalid", $"client-{i}", out _);
        }

        Assert.That(throttle.ShouldLog("401-Invalid", "new-1", out _), Is.True);
        Assert.That(throttle.ShouldLog("401-Invalid", "new-2", out _), Is.False);
    }

    [Test]
    public void Expired_Clients_Are_Pruned_When_Full()
    {
        var time = new ManualTimeProvider();
        var throttle = new ScimRejectionThrottle(time);
        for (int i = 0; i < ScimRejectionThrottle.MaxKeys; i++)
        {
            throttle.ShouldLog("401-Invalid", $"client-{i}", out _);
        }

        time.Now += ScimRejectionThrottle.Window;

        Assert.That(throttle.ShouldLog("401-Invalid", "new-1", out _), Is.True);
        Assert.That(throttle.ShouldLog("401-Invalid", "new-2", out _), Is.True);
    }

    [TestCase("203.0.113.7", "203.0.113.7")]
    [TestCase("::ffff:203.0.113.7", "203.0.113.7")]
    [TestCase("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::/64")]
    public void ClientKey_Uses_IPv4_Or_IPv6_Prefix(string address, string expected) =>
        Assert.That(ScimRejectionThrottle.ClientKey(IPAddress.Parse(address)), Is.EqualTo(expected));

    [Test]
    public void ClientKey_Without_Address() =>
        Assert.That(ScimRejectionThrottle.ClientKey(null), Is.EqualTo("unknown"));
}
