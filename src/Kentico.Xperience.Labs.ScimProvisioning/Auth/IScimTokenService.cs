using Kentico.Xperience.Labs.ScimProvisioning.Data;

namespace Kentico.Xperience.Labs.ScimProvisioning.Auth;

/// <summary>
/// Manages SCIM bearer tokens (PLAN D11). Several tokens can be active at once, so an administrator can rotate them.
/// </summary>
public interface IScimTokenService
{
    /// <summary>
    /// Creates a token. The plaintext value is returned only here; the database keeps its prefix and hash.
    /// </summary>
    /// <param name="name">Name shown to administrators (required, up to 200 characters).</param>
    /// <param name="expiresAt">Optional expiry; the token is rejected from that time on.</param>
    public ScimCreatedToken CreateToken(string name, DateTime? expiresAt);

    /// <summary>
    /// Revokes a token. Requests with it get 401 from then on. Revoking an unknown or revoked token does nothing.
    /// </summary>
    public void RevokeToken(int tokenId);
}

/// <summary>
/// A newly created token.
/// </summary>
/// <param name="Token">The stored token record (prefix and hash only).</param>
/// <param name="PlainTextToken">The bearer token to give the identity provider. Not stored; show it once.</param>
public sealed record ScimCreatedToken(ScimTokenInfo Token, string PlainTextToken);
