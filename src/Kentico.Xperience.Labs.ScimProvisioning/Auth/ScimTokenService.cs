using CMS.DataEngine;

namespace Kentico.Xperience.Labs.ScimProvisioning.Auth;

/// <summary>
/// Validates presented bearer tokens.
/// </summary>
internal interface IScimTokenValidator
{
    /// <summary>
    /// Returns the matching active token (not revoked, not expired), or <see langword="null"/>.
    /// Updates <see cref="ScimTokenInfo.ScimTokenLastUsedAt"/> at most once per <see cref="ScimTokenService.LastUsedInterval"/>.
    /// </summary>
    public ScimTokenInfo? Validate(string presentedToken);
}

/// <inheritdoc cref="IScimTokenService" />
internal sealed class ScimTokenService(IInfoProvider<ScimTokenInfo> tokenProvider, TimeProvider timeProvider) : IScimTokenService, IScimTokenValidator
{
    internal static readonly TimeSpan LastUsedInterval = TimeSpan.FromMinutes(1);

    private const int MaxNameLength = 200;
    private const int MaxPrefixAttempts = 5;

    public ScimCreatedToken CreateToken(string name, DateTime? expiresAt)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("The token name is required.", nameof(name));
        }

        string trimmedName = name.Trim();
        if (trimmedName.Length > MaxNameLength)
        {
            throw new ArgumentException($"The token name can have at most {MaxNameLength} characters.", nameof(name));
        }

        for (int attempt = 0; attempt < MaxPrefixAttempts; attempt++)
        {
            var (token, prefix) = ScimTokenFormat.Generate();
            if (tokenProvider.Get().WhereEquals(nameof(ScimTokenInfo.ScimTokenPrefix), prefix).Count > 0)
            {
                continue;
            }

            var info = new ScimTokenInfo
            {
                ScimTokenGuid = Guid.NewGuid(),
                ScimTokenName = trimmedName,
                ScimTokenPrefix = prefix,
                ScimTokenHash = ScimTokenFormat.ComputeHash(token),
                ScimTokenCreated = Now(),
                ScimTokenRevoked = false,
            };
            if (expiresAt is { } expiry)
            {
                info.ScimTokenExpiresAt = expiry;
            }

            tokenProvider.Set(info);
            return new ScimCreatedToken(info, token);
        }

        throw new InvalidOperationException("Could not generate a unique token prefix.");
    }

    public void RevokeToken(int tokenId)
    {
        var info = tokenProvider.Get(tokenId);
        if (info is null || info.ScimTokenRevoked)
        {
            return;
        }

        info.ScimTokenRevoked = true;
        tokenProvider.Set(info);
    }

    public ScimTokenInfo? Validate(string presentedToken)
    {
        if (!ScimTokenFormat.TryGetPrefix(presentedToken, out string prefix))
        {
            return null;
        }

        var now = Now();
        var match = tokenProvider.Get()
            .WhereEquals(nameof(ScimTokenInfo.ScimTokenPrefix), prefix)
            .ToList()
            .Find(t => ScimTokenFormat.Matches(presentedToken, t.ScimTokenHash));

        if (match is null || !IsActive(match, now))
        {
            return null;
        }

        if (match.ScimTokenLastUsedAt == DateTime.MinValue || now - match.ScimTokenLastUsedAt >= LastUsedInterval)
        {
            // Writes only this column, and only while the token is still active. Set() writes every column, so a token
            // revoked between the read above and this write would be saved as active again.
            tokenProvider.BulkUpdate(
                [new KeyValuePair<string, object>(nameof(ScimTokenInfo.ScimTokenLastUsedAt), now)],
                new WhereCondition()
                    .WhereEquals(nameof(ScimTokenInfo.ScimTokenID), match.ScimTokenID)
                    .WhereFalse(nameof(ScimTokenInfo.ScimTokenRevoked)),
                useApi: false);
            match.ScimTokenLastUsedAt = now;
        }

        return match;
    }

    /// <summary>
    /// Whether the token can authenticate at <paramref name="now"/> (not revoked, not expired).
    /// </summary>
    internal static bool IsActive(ScimTokenInfo token, DateTime now) =>
        !token.ScimTokenRevoked && (token.ScimTokenExpiresAt == DateTime.MinValue || token.ScimTokenExpiresAt > now);

    private DateTime Now() => timeProvider.GetLocalNow().DateTime;
}
