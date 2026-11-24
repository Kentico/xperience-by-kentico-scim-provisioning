using System.Globalization;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// The Xperience user values SCIM reads (source plan "Data model mapping").
/// </summary>
internal sealed record ScimUserRecord(
    Guid Id,
    string UserName,
    string? FirstName,
    string? LastName,
    string? Email,
    bool Enabled,
    string? ExternalId,
    DateTime Created,
    DateTime LastModified);

/// <summary>
/// The Xperience user values SCIM writes.
/// </summary>
internal sealed record ScimUserValues(
    string UserName,
    string FirstName,
    string LastName,
    string Email,
    bool Active,
    string? ExternalId);

/// <summary>
/// A group the user belongs to, for the read-only User <c>groups</c> attribute.
/// </summary>
internal sealed record ScimGroupReferenceRecord(Guid Id, string DisplayName);

/// <summary>
/// Maps Xperience users to SCIM Users and back. No Xperience types, so it is unit-tested on its own.
/// </summary>
internal static class ScimUserMapper
{
    /// <summary>Maximum length of <c>CMS_User.UserName</c>.</summary>
    public const int MaxUserNameLength = 254;

    /// <summary>Maximum length of <c>CMS_User.FirstName</c> and <c>LastName</c>.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Maximum length of <c>CMS_User.Email</c>.</summary>
    public const int MaxEmailLength = 254;

    /// <summary>Maximum length of <c>CMS_User.UserScimExternalId</c>.</summary>
    public const int MaxExternalIdLength = 255;

    /// <summary>
    /// SCIM representation with every supported attribute, so a PUT built from it (Okta) clears nothing.
    /// </summary>
    public static ScimUser ToScim(ScimUserRecord user, IEnumerable<ScimGroupReferenceRecord>? groups, string baseUrl)
    {
        string id = user.Id.ToString("D", CultureInfo.InvariantCulture);
        string? firstName = NullIfEmpty(user.FirstName);
        string? lastName = NullIfEmpty(user.LastName);
        string? fullName = NullIfEmpty(string.Join(' ', new[] { firstName, lastName }.OfType<string>()));
        string? email = NullIfEmpty(user.Email);

        return new ScimUser
        {
            Id = id,
            ExternalId = NullIfEmpty(user.ExternalId),
            UserName = user.UserName,
            Name = fullName is null ? null : new ScimName { GivenName = firstName, FamilyName = lastName, Formatted = fullName },
            DisplayName = fullName ?? user.UserName,
            Emails = email is null ? null : [new ScimEmail { Value = email, Type = "work", Primary = true }],
            Active = user.Enabled,
            Groups = groups?.Select(g => ToGroupReference(g, baseUrl)).ToList(),
            Meta = new ScimMeta
            {
                ResourceType = ScimResourceTypeNames.User,
                Created = ToOffset(user.Created),
                LastModified = ToOffset(user.LastModified),
                Location = ScimResourceSchema.User.GetLocation(baseUrl, id),
            },
        };
    }

    /// <summary>
    /// Values to store from a validated SCIM User (after POST, PUT, or PATCH processing).
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c> when a value does not fit the Xperience column.</exception>
    public static ScimUserValues FromScim(ScimUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        string userName = (user.UserName ?? string.Empty).Trim();
        if (userName.Length == 0)
        {
            throw ScimException.InvalidValue("'userName' is required.");
        }

        return new ScimUserValues(
            Fit(userName, MaxUserNameLength, "userName"),
            Fit(user.Name?.GivenName?.Trim() ?? string.Empty, MaxNameLength, "name.givenName"),
            Fit(user.Name?.FamilyName?.Trim() ?? string.Empty, MaxNameLength, "name.familyName"),
            Fit(user.GetPrimaryEmail()?.Trim() ?? string.Empty, MaxEmailLength, "emails"),
            user.Active,
            NullIfEmpty(user.ExternalId?.Trim()) is { } externalId ? Fit(externalId, MaxExternalIdLength, "externalId") : null);
    }

    /// <summary>
    /// Database dates have no offset; Xperience stores server local time.
    /// </summary>
    public static DateTimeOffset? ToOffset(DateTime value) =>
        value == DateTime.MinValue ? null : new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Local));

    private static ScimGroupReference ToGroupReference(ScimGroupReferenceRecord group, string baseUrl)
    {
        string groupId = group.Id.ToString("D", CultureInfo.InvariantCulture);
        return new ScimGroupReference
        {
            Value = groupId,
            Ref = ScimResourceSchema.Group.GetLocation(baseUrl, groupId),
            Display = group.DisplayName,
            Type = "direct",
        };
    }

    private static string Fit(string value, int maxLength, string attribute) =>
        value.Length <= maxLength
            ? value
            : throw ScimException.InvalidValue($"'{attribute}' can have at most {maxLength} characters.");

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
