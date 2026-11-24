using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Kentico.Xperience.Labs.ScimProvisioning.Auth;

/// <summary>
/// Bearer token format (PLAN D11): <c>xpscim_&lt;8-char lookup prefix&gt;_&lt;secret&gt;</c>, where the secret is 32 random
/// bytes encoded as base64url. Only the lookup prefix and a SHA-256 hash of the whole token are stored. The token is
/// high-entropy random data, so a fast hash is enough.
/// </summary>
internal static class ScimTokenFormat
{
    /// <summary>Fixed start of every token.</summary>
    public const string Marker = "xpscim_";

    /// <summary>Length of the lookup prefix.</summary>
    public const int PrefixLength = 8;

    /// <summary>Number of random bytes in the secret.</summary>
    public const int SecretByteCount = 32;

    private const string PrefixAlphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>
    /// Creates a new random token.
    /// </summary>
    /// <returns>The plaintext token (show once) and its lookup prefix.</returns>
    public static (string Token, string Prefix) Generate()
    {
        string prefix = new(RandomNumberGenerator.GetItems<char>(PrefixAlphabet, PrefixLength));
        string secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretByteCount));
        return ($"{Marker}{prefix}_{secret}", prefix);
    }

    /// <summary>
    /// Reads the lookup prefix of a presented token without validating the secret.
    /// </summary>
    public static bool TryGetPrefix(string? token, out string prefix)
    {
        prefix = string.Empty;
        int separatorIndex = Marker.Length + PrefixLength;
        if (token is null
            || token.Length <= separatorIndex + 1
            || !token.StartsWith(Marker, StringComparison.Ordinal)
            || token[separatorIndex] != '_')
        {
            return false;
        }

        string candidate = token.Substring(Marker.Length, PrefixLength);
        if (!candidate.All(PrefixAlphabet.Contains))
        {
            return false;
        }

        prefix = candidate;
        return true;
    }

    /// <summary>
    /// SHA-256 of the UTF-8 token, as lowercase hex (64 characters).
    /// </summary>
    public static string ComputeHash(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>
    /// Compares the hash of <paramref name="token"/> with a stored hash in constant time.
    /// </summary>
    public static bool Matches(string token, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(ComputeHash(token)),
            Encoding.ASCII.GetBytes(storedHash ?? string.Empty));
}
