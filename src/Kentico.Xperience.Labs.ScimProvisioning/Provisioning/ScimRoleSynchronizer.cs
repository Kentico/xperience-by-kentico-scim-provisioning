using CMS.DataEngine;
using CMS.Membership;

using Kentico.Xperience.Labs.ScimProvisioning.Data;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// Applies the role rule (PLAN D14) to users after a membership or mapping change. Call inside the request's
/// <see cref="CMSTransactionScope"/>. Removing a role updates the user's security stamp (PLAN D16).
/// </summary>
internal sealed class ScimRoleSynchronizer(
    IInfoProvider<ScimGroupInfo> groupProvider,
    IInfoProvider<ScimGroupMemberInfo> memberProvider,
    IUserInfoProvider userProvider,
    IUserRoleInfoProvider userRoleProvider,
    ScimAdministratorGuard administratorGuard)
{
    /// <summary>
    /// Recomputes the SCIM-managed roles of the given users.
    /// </summary>
    /// <param name="userIds">Users whose memberships or groups changed.</param>
    /// <param name="unmappedRoleIds">Roles whose last mapping the request removed (deleted or remapped group); still
    /// managed for this recompute, so members lose them.</param>
    /// <exception cref="Protocol.ScimException">400 <c>mutability</c> when the last enabled administrator would lose the Administrator role.</exception>
    public void Synchronize(IEnumerable<int> userIds, IEnumerable<int>? unmappedRoleIds = null)
    {
        var users = userIds.Where(id => id > 0).Distinct().ToList();
        if (users.Count == 0)
        {
            return;
        }

        var roleByGroup = groupProvider.Get()
            .WhereGreaterThan(nameof(ScimGroupInfo.ScimGroupRoleID), 0)
            .Columns(nameof(ScimGroupInfo.ScimGroupID), nameof(ScimGroupInfo.ScimGroupRoleID))
            .ToDictionary(g => g.ScimGroupID, g => g.ScimGroupRoleID);

        var managedRoles = roleByGroup.Values.Concat(unmappedRoleIds ?? []).Where(id => id > 0).ToHashSet();
        if (managedRoles.Count == 0)
        {
            return;
        }

        int administratorRoleId = administratorGuard.GetAdministratorRoleId();
        foreach (int userId in users)
        {
            SynchronizeUser(userId, roleByGroup, managedRoles, administratorRoleId);
        }
    }

    private void SynchronizeUser(int userId, Dictionary<int, int> roleByGroup, HashSet<int> managedRoles, int administratorRoleId)
    {
        var granted = memberProvider.Get()
            .WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), userId)
            .Column(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID))
            .GetListResult<int>()
            .Where(roleByGroup.ContainsKey)
            .Select(groupId => roleByGroup[groupId]);

        var current = userRoleProvider.Get()
            .WhereEquals(nameof(UserRoleInfo.UserID), userId)
            .Column(nameof(UserRoleInfo.RoleID))
            .GetListResult<int>();

        var changes = ScimRoleAssignment.Compute(managedRoles, granted, current);
        if (!changes.HasChanges)
        {
            return;
        }

        var user = userProvider.Get(userId);
        if (user is null)
        {
            return;
        }

        if (administratorRoleId > 0 && changes.Removed.Contains(administratorRoleId))
        {
            administratorGuard.EnsureNotLastAdministrator(user, "remove the Administrator role from");
        }

        foreach (int roleId in changes.Added)
        {
            userRoleProvider.Add(userId, roleId);
        }

        foreach (int roleId in changes.Removed)
        {
            userRoleProvider.Remove(userId, roleId);
        }

        if (changes.Removed.Count > 0)
        {
            // Removed permissions stop working at the next security stamp check
            user.UserSecurityStamp = ScimSecurityStamp.Create();
            userProvider.Set(user);
        }
    }
}
