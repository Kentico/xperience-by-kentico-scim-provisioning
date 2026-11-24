using System.Text.RegularExpressions;

using Kentico.Xperience.Labs.ScimProvisioning.Auth;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Auth;

public partial class ScimTokenFormatTests
{
    [Test]
    public void Generate_Creates_Prefixed_Token_With_32_Byte_Secret()
    {
        var (token, prefix) = ScimTokenFormat.Generate();

        Assert.That(TokenPattern().IsMatch(token), Is.True, token);
        Assert.That(token, Does.StartWith($"xpscim_{prefix}_"));
        Assert.That(prefix, Has.Length.EqualTo(8));
        // 32 bytes as unpadded base64url = 43 characters
        Assert.That(token[(ScimTokenFormat.Marker.Length + 9)..], Has.Length.EqualTo(43));
    }

    [Test]
    public void Generate_Creates_Different_Tokens()
    {
        string first = ScimTokenFormat.Generate().Token;
        string second = ScimTokenFormat.Generate().Token;

        Assert.That(first, Is.Not.EqualTo(second));
    }

    [Test]
    public void TryGetPrefix_Reads_Prefix_Of_Generated_Token()
    {
        var (token, prefix) = ScimTokenFormat.Generate();

        Assert.That(ScimTokenFormat.TryGetPrefix(token, out string parsed), Is.True);
        Assert.That(parsed, Is.EqualTo(prefix));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Bearer xpscim_abcd1234_secret")]
    [TestCase("xpscim_abcd1234")]
    [TestCase("xpscim_abcd1234_")]
    [TestCase("xpscim_abcd123_secret")]
    [TestCase("xpscim_ABCD1234_secret")]
    [TestCase("xpscim_abcd-234_secret")]
    [TestCase("other_abcd1234_secret")]
    public void TryGetPrefix_Rejects_Malformed_Tokens(string? token)
    {
        Assert.That(ScimTokenFormat.TryGetPrefix(token, out string prefix), Is.False);
        Assert.That(prefix, Is.Empty);
    }

    [Test]
    public void ComputeHash_Is_Lowercase_Sha256_Hex() =>
        // SHA-256("abc")
        Assert.That(ScimTokenFormat.ComputeHash("abc"), Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));

    [Test]
    public void Matches_Compares_Token_With_Stored_Hash()
    {
        var (token, _) = ScimTokenFormat.Generate();
        string hash = ScimTokenFormat.ComputeHash(token);

        Assert.That(ScimTokenFormat.Matches(token, hash), Is.True);
        Assert.That(ScimTokenFormat.Matches(token + "x", hash), Is.False);
        Assert.That(ScimTokenFormat.Matches(token, hash.ToUpperInvariant()), Is.False);
        Assert.That(ScimTokenFormat.Matches(token, string.Empty), Is.False);
    }

    [GeneratedRegex("^xpscim_[a-z0-9]{8}_[A-Za-z0-9_-]+$")]
    private static partial Regex TokenPattern();
}
