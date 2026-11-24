using System.Globalization;
using System.Text.Json.Nodes;

using CMS.DataEngine;
using CMS.Membership;

using Kentico.Xperience.Labs.ScimProvisioning.Data;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// SCIM Groups stored as <see cref="ScimGroupInfo"/> and linked to existing roles by ID (source plan "Groups and roles").
/// A new group whose name matches a role code name is linked automatically (never to Administrator unless allowed);
/// unmatched groups are stored unmapped. Membership changes recompute roles (PLAN D14). Each write runs in one
/// <see cref="CMSTransactionScope"/>. Groups return 404 in lifecycle-only mode (PLAN D8).
/// </summary>
internal sealed class ScimGroupService(
    IInfoProvider<ScimGroupInfo> groupProvider,
    IInfoProvider<ScimGroupMemberInfo> memberProvider,
    IUserInfoProvider userProvider,
    IRoleInfoProvider roleProvider,
    ScimRoleSynchronizer roleSynchronizer,
    IScimSettingsService settingsService,
    ScimRequestProcessor processor,
    TimeProvider timeProvider)
{
    public ScimListResult List(string? filter, ScimPagination page, string baseUrl)
    {
        EnsureEnabled();
        var terms = ScimFilterTranslator.ParseEqualityTerms(filter, ScimResourceSchema.Group);

        var query = groupProvider.Get();
        if (!terms.All(term => TryApplyTerm(query, term)))
        {
            return new ScimListResult([], 0);
        }

        int total = query.Count;
        if (page.Count == 0 || page.Skip >= total)
        {
            return new ScimListResult([], total);
        }

        query.OrderBy(nameof(ScimGroupInfo.ScimGroupID));
        query.Offset = page.Skip;
        query.MaxRecords = page.Count;
        var groups = query.ToList();

        var members = LoadMembers(groups.Select(g => g.ScimGroupID));
        return new ScimListResult([.. groups.Select(g => ToJson(g, members, baseUrl))], total);
    }

    public JsonObject Get(Guid id, string baseUrl)
    {
        EnsureEnabled();
        var group = GetGroup(id);
        return ToJson(group, LoadMembers([group.ScimGroupID]), baseUrl);
    }

    public ScimWriteResult Create(JsonObject body, string baseUrl)
    {
        EnsureEnabled();
        var prepared = processor.PrepareCreate(ScimResourceSchema.Group, body);
        var scimGroup = ScimGroup.FromJson(prepared);
        var values = ScimGroupMapper.FromScim(scimGroup);

        ScimGroupInfo group;
        string outcome;
        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            if (FindByDisplayName(values.DisplayName) is not null)
            {
                throw ScimException.Conflict($"A group with displayName '{values.DisplayName}' already exists.");
            }

            var now = timeProvider.GetLocalNow().DateTime;
            var role = FindRoleForName(values.DisplayName);
            group = new ScimGroupInfo
            {
                ScimGroupGuid = Guid.NewGuid(),
                ScimGroupDisplayName = values.DisplayName,
                ScimGroupExternalId = values.ExternalId ?? string.Empty,
                ScimGroupRoleID = role?.RoleID ?? 0,
                ScimGroupCreated = now,
                ScimGroupLastModified = now,
            };
            groupProvider.Set(group);

            var added = AddMembers(group, ResolveUserIds(ScimGroupMapper.ParseMemberIds((scimGroup.Members ?? []).Select(m => m.Value)), managedOnly: true));
            if (group.ScimGroupRoleID > 0)
            {
                roleSynchronizer.Synchronize(added);
            }

            scope.Commit();
            outcome = role is null ? "Created group (unmapped)" : $"Created group mapped to role '{role.RoleName}'";
        }

        return Result(group, baseUrl, outcome);
    }

    public ScimWriteResult Replace(Guid id, JsonObject body, string baseUrl) =>
        Update(id, baseUrl, current => processor.Replace(ScimResourceSchema.Group, current, body));

    public ScimWriteResult Patch(Guid id, JsonObject body, string baseUrl) =>
        Update(id, baseUrl, current => processor.Patch(ScimResourceSchema.Group, current, body));

    public string Delete(Guid id)
    {
        EnsureEnabled();
        var group = GetGroup(id);
        int roleId = group.ScimGroupRoleID;

        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            var memberUserIds = memberProvider.Get()
                .WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), group.ScimGroupID)
                .Column(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID))
                .GetListResult<int>();

            memberProvider.BulkDelete(
                new WhereCondition().WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), group.ScimGroupID),
                new BulkDeleteSettings());
            groupProvider.Delete(group);

            if (roleId > 0)
            {
                roleSynchronizer.Synchronize(memberUserIds, [roleId]);
            }

            scope.Commit();
        }

        return "Deleted group";
    }

    /// <summary>
    /// Maps a group to a role, or unmaps it (<paramref name="roleId"/> 0), for the administration. Members' roles are
    /// recomputed (PLAN D14): they gain the new role and lose the old one unless another mapped group grants it; losing a
    /// role updates the security stamp. Works in both modes, so mappings can be prepared before groups are enabled.
    /// </summary>
    /// <returns>A short description of the change.</returns>
    /// <exception cref="ScimException">404 when the group or role does not exist; 400 <c>mutability</c> when the role is
    /// Administrator and the setting forbids it, or when the last enabled administrator would lose the Administrator role.</exception>
    public string MapRole(int groupId, int roleId)
    {
        var group = groupProvider.Get(groupId) ?? throw ScimException.NotFound("The group no longer exists.");
        RoleInfo? role = null;
        if (roleId > 0)
        {
            role = roleProvider.Get(roleId) ?? throw ScimException.NotFound("The role no longer exists.");
            bool isAdministratorRole = string.Equals(role.RoleName, RoleName.ADMINISTRATOR, StringComparison.OrdinalIgnoreCase);
            if (isAdministratorRole && group.ScimGroupRoleID != role.RoleID && !settingsService.GetSettings().AllowAdministratorRoleMapping)
            {
                throw ScimException.Mutability("Mapping a group to the Administrator role is not allowed. Enable it in Settings first.");
            }
        }

        int previousRoleId = group.ScimGroupRoleID;
        int newRoleId = role?.RoleID ?? 0;
        if (previousRoleId == newRoleId)
        {
            return "No changes";
        }

        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            group.ScimGroupRoleID = newRoleId;
            group.ScimGroupLastModified = timeProvider.GetLocalNow().DateTime;
            groupProvider.Set(group);

            var memberUserIds = memberProvider.Get()
                .WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), group.ScimGroupID)
                .Column(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID))
                .GetListResult<int>();
            roleSynchronizer.Synchronize(memberUserIds, previousRoleId > 0 ? [previousRoleId] : null);

            scope.Commit();
        }

        return role is null ? "Unmapped group" : $"Mapped group to role '{role.RoleDisplayName}'";
    }

    private ScimWriteResult Update(Guid id, string baseUrl, Func<JsonObject, ScimChangeResult> change)
    {
        EnsureEnabled();
        var group = GetGroup(id);
        var current = ToJson(group, LoadMembers([group.ScimGroupID]), baseUrl);
        var result = change(current);
        if (!result.HasChanges)
        {
            return new ScimWriteResult(current, FormatId(group.ScimGroupGuid), "No changes");
        }

        var values = ScimGroupMapper.FromScim(ScimGroup.FromJson(result.Resource));
        var outcome = new List<string>();
        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            var affectedUsers = new List<int>();
            bool remapped = false;
            if (!string.Equals(group.ScimGroupDisplayName, values.DisplayName, StringComparison.Ordinal))
            {
                group.ScimGroupDisplayName = values.DisplayName;
                outcome.Add("renamed");

                // Name matching only runs for unmapped groups; a mapped group keeps its role on rename
                if (group.ScimGroupRoleID == 0 && FindRoleForName(values.DisplayName) is { } role)
                {
                    group.ScimGroupRoleID = role.RoleID;
                    remapped = true;
                    outcome.Add($"mapped to role '{role.RoleName}'");
                }
            }

            group.ScimGroupExternalId = values.ExternalId ?? string.Empty;
            group.ScimGroupLastModified = timeProvider.GetLocalNow().DateTime;
            groupProvider.Set(group);

            var added = AddMembers(group, ResolveUserIds(ScimGroupMapper.ParseMemberIds(result.MembersAdded), managedOnly: true));
            var removed = RemoveMembers(group, ResolveUserIds(ScimGroupMapper.ParseMemberIds(result.MembersRemoved), managedOnly: false));
            affectedUsers.AddRange(added);
            affectedUsers.AddRange(removed);
            if (added.Count > 0)
            {
                outcome.Add($"{added.Count} member(s) added");
            }

            if (removed.Count > 0)
            {
                outcome.Add($"{removed.Count} member(s) removed");
            }

            if (remapped)
            {
                affectedUsers.AddRange(memberProvider.Get()
                    .WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), group.ScimGroupID)
                    .Column(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID))
                    .GetListResult<int>());
            }

            if (group.ScimGroupRoleID > 0)
            {
                roleSynchronizer.Synchronize(affectedUsers);
            }

            scope.Commit();
        }

        string summary = outcome.Count == 0 ? "Updated group" : $"Updated group: {string.Join(", ", outcome)}";
        return Result(group, baseUrl, summary);
    }

    private List<int> AddMembers(ScimGroupInfo group, IReadOnlyList<int> userIds)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var existing = memberProvider.Get()
            .WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), group.ScimGroupID)
            .WhereIn(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), userIds.ToList())
            .Column(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID))
            .GetListResult<int>()
            .ToHashSet();

        var added = new List<int>();
        foreach (int userId in userIds.Where(id => !existing.Contains(id)))
        {
            memberProvider.Set(new ScimGroupMemberInfo
            {
                ScimGroupMemberGroupID = group.ScimGroupID,
                ScimGroupMemberUserID = userId,
            });
            added.Add(userId);
        }

        return added;
    }

    private List<int> RemoveMembers(ScimGroupInfo group, IReadOnlyList<int> userIds)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var memberships = memberProvider.Get()
            .WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), group.ScimGroupID)
            .WhereIn(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), userIds.ToList())
            .ToList();

        foreach (var membership in memberships)
        {
            memberProvider.Delete(membership);
        }

        return [.. memberships.Select(m => m.ScimGroupMemberUserID)];
    }

    /// <summary>
    /// User IDs for SCIM member ids. Unknown ids are ignored: members are only users SCIM provisioned.
    /// </summary>
    private List<int> ResolveUserIds(IReadOnlyList<Guid> userGuids, bool managedOnly)
    {
        if (userGuids.Count == 0)
        {
            return [];
        }

        var query = userProvider.Get().WhereIn(nameof(UserInfo.UserGUID), userGuids.ToList());
        if (managedOnly)
        {
            query.WhereTrue(ScimUserColumns.Managed);
        }

        return query.Column(nameof(UserInfo.UserID)).GetListResult<int>().ToList();
    }

    private RoleInfo? FindRoleForName(string displayName)
    {
        var role = roleProvider.Get()
            .WhereEquals(nameof(RoleInfo.RoleName), displayName)
            .TopN(1)
            .FirstOrDefault();

        if (role is null)
        {
            return null;
        }

        bool isAdministratorRole = string.Equals(role.RoleName, RoleName.ADMINISTRATOR, StringComparison.OrdinalIgnoreCase);
        return isAdministratorRole && !settingsService.GetSettings().AllowAdministratorRoleMapping ? null : role;
    }

    private ScimGroupInfo? FindByDisplayName(string displayName) =>
        groupProvider.Get()
            .WhereEquals(nameof(ScimGroupInfo.ScimGroupDisplayName), displayName)
            .TopN(1)
            .FirstOrDefault();

    private ScimGroupInfo GetGroup(Guid id)
    {
        var group = id == Guid.Empty
            ? null
            : groupProvider.Get().WhereEquals(nameof(ScimGroupInfo.ScimGroupGuid), id).TopN(1).FirstOrDefault();
        return group ?? throw ScimException.NotFound($"Group '{FormatId(id)}' not found.");
    }

    private void EnsureEnabled()
    {
        if (!settingsService.GetSettings().GroupsEnabled)
        {
            throw ScimException.NotFound("Groups are disabled: SCIM provisioning runs in lifecycle-only mode.");
        }
    }

    private static bool TryApplyTerm(ObjectQuery<ScimGroupInfo> query, ScimEqualityTerm term)
    {
        string path = term.AttributePath;
        string value = term.Value.StringValue
            ?? throw ScimException.InvalidFilter($"'{path}' must be compared with a string.");

        switch (path.ToLowerInvariant())
        {
            case "id":
                if (!Guid.TryParse(value, out var id))
                {
                    return false;
                }

                query.WhereEquals(nameof(ScimGroupInfo.ScimGroupGuid), id);
                return true;
            case "displayname":
                query.WhereEquals(nameof(ScimGroupInfo.ScimGroupDisplayName), value);
                return true;
            case "externalid":
                query.WhereEquals(nameof(ScimGroupInfo.ScimGroupExternalId), value);
                return true;
            default:
                throw ScimException.InvalidFilter($"Filtering on '{path}' is not supported.");
        }
    }

    private Dictionary<int, List<ScimMemberRecord>> LoadMembers(IEnumerable<int> groupIds)
    {
        var result = new Dictionary<int, List<ScimMemberRecord>>();
        var ids = groupIds.ToList();
        if (ids.Count == 0)
        {
            return result;
        }

        var memberships = memberProvider.Get()
            .WhereIn(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), ids)
            .OrderBy(nameof(ScimGroupMemberInfo.ScimGroupMemberID))
            .ToList();
        if (memberships.Count == 0)
        {
            return result;
        }

        var users = userProvider.Get()
            .WhereIn(nameof(UserInfo.UserID), memberships.Select(m => m.ScimGroupMemberUserID).Distinct().ToList())
            .WhereTrue(ScimUserColumns.Managed)
            .Columns(nameof(UserInfo.UserID), nameof(UserInfo.UserGUID), nameof(UserInfo.UserName))
            .ToDictionary(u => u.UserID);

        foreach (var membership in memberships)
        {
            if (!users.TryGetValue(membership.ScimGroupMemberUserID, out var user))
            {
                continue;
            }

            if (!result.TryGetValue(membership.ScimGroupMemberGroupID, out var list))
            {
                list = [];
                result[membership.ScimGroupMemberGroupID] = list;
            }

            list.Add(new ScimMemberRecord(user.UserGUID, user.UserName));
        }

        return result;
    }

    private ScimWriteResult Result(ScimGroupInfo group, string baseUrl, string outcome) =>
        new(ToJson(group, LoadMembers([group.ScimGroupID]), baseUrl), FormatId(group.ScimGroupGuid), outcome);

    private static JsonObject ToJson(ScimGroupInfo group, Dictionary<int, List<ScimMemberRecord>> members, string baseUrl)
    {
        var record = new ScimGroupRecord(
            group.ScimGroupGuid,
            group.ScimGroupDisplayName,
            group.ScimGroupExternalId,
            group.ScimGroupCreated,
            group.ScimGroupLastModified);

        var groupMembers = members.TryGetValue(group.ScimGroupID, out var list) ? list : [];
        return ScimGroupMapper.ToScim(record, groupMembers, baseUrl).ToJson();
    }

    private static string FormatId(Guid id) => id.ToString("D", CultureInfo.InvariantCulture);
}
