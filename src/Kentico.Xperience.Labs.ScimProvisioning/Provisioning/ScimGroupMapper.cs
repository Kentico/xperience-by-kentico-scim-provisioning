using System.Globalization;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// The stored SCIM group values.
/// </summary>
internal sealed record ScimGroupRecord(Guid Id, string DisplayName, string? ExternalId, DateTime Created, DateTime LastModified);

/// <summary>
/// A group member: the user's SCIM id (<c>UserGUID</c>) and user name.
/// </summary>
internal sealed record ScimMemberRecord(Guid UserId, string UserName);

/// <summary>
/// The group values SCIM writes.
/// </summary>
internal sealed record ScimGroupValues(string DisplayName, string? ExternalId);

/// <summary>
/// Maps stored SCIM groups to SCIM Groups and back. No Xperience types, so it is unit-tested on its own.
/// </summary>
internal static class ScimGroupMapper
{
    /// <summary>Maximum length of <c>ScimGroupDisplayName</c>.</summary>
    public const int MaxDisplayNameLength = 450;

    /// <summary>Maximum length of <c>ScimGroupExternalId</c>.</summary>
    public const int MaxExternalIdLength = 255;

    /// <summary>
    /// SCIM representation with all members (the PATCH engine needs the full list).
    /// </summary>
    public static ScimGroup ToScim(ScimGroupRecord group, IEnumerable<ScimMemberRecord> members, string baseUrl)
    {
        string id = group.Id.ToString("D", CultureInfo.InvariantCulture);
        return new ScimGroup
        {
            Id = id,
            ExternalId = string.IsNullOrWhiteSpace(group.ExternalId) ? null : group.ExternalId,
            DisplayName = group.DisplayName,
            Members = [.. members.Select(m => ToMember(m, baseUrl))],
            Meta = new ScimMeta
            {
                ResourceType = ScimResourceTypeNames.Group,
                Created = ScimUserMapper.ToOffset(group.Created),
                LastModified = ScimUserMapper.ToOffset(group.LastModified),
                Location = ScimResourceSchema.Group.GetLocation(baseUrl, id),
            },
        };
    }

    /// <summary>
    /// Values to store from a validated SCIM Group.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c> when a value does not fit the column.</exception>
    public static ScimGroupValues FromScim(ScimGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);

        string displayName = (group.DisplayName ?? string.Empty).Trim();
        if (displayName.Length == 0)
        {
            throw ScimException.InvalidValue("'displayName' is required.");
        }

        if (displayName.Length > MaxDisplayNameLength)
        {
            throw ScimException.InvalidValue($"'displayName' can have at most {MaxDisplayNameLength} characters.");
        }

        string? externalId = string.IsNullOrWhiteSpace(group.ExternalId) ? null : group.ExternalId.Trim();
        if (externalId?.Length > MaxExternalIdLength)
        {
            throw ScimException.InvalidValue($"'externalId' can have at most {MaxExternalIdLength} characters.");
        }

        return new ScimGroupValues(displayName, externalId);
    }

    /// <summary>
    /// Parses member values (user SCIM ids). Values that are not GUIDs cannot match a user and are skipped.
    /// </summary>
    public static IReadOnlyList<Guid> ParseMemberIds(IEnumerable<string?> values) =>
        [.. values
            .Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()];

    private static ScimMember ToMember(ScimMemberRecord member, string baseUrl)
    {
        string userId = member.UserId.ToString("D", CultureInfo.InvariantCulture);
        return new ScimMember
        {
            Value = userId,
            Display = member.UserName,
            Ref = ScimResourceSchema.User.GetLocation(baseUrl, userId),
            Type = ScimResourceTypeNames.User,
        };
    }
}
