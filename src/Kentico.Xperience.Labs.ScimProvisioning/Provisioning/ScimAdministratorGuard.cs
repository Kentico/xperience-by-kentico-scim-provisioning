using CMS.Membership;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// Last administrator rule (PLAN D15): Xperience needs at least one enabled user with the built-in Administrator role
/// (<see cref="RoleName.ADMINISTRATOR"/>). Requests that would disable, delete, or remove the role from the last one
/// fail with 400 <c>mutability</c>.
/// </summary>
internal sealed class ScimAdministratorGuard(IUserInfoProvider userProvider, IRoleInfoProvider roleProvider, IUserRoleInfoProvider userRoleProvider)
{
    /// <summary>
    /// ID of the built-in Administrator role, or 0 when it does not exist.
    /// </summary>
    public int GetAdministratorRoleId() =>
        roleProvider.Get()
            .WhereEquals(nameof(RoleInfo.RoleName), RoleName.ADMINISTRATOR)
            .Column(nameof(RoleInfo.RoleID))
            .GetScalarResult(0);

    /// <summary>
    /// Throws when <paramref name="user"/> is the only enabled user with the Administrator role.
    /// </summary>
    /// <param name="user">The user about to lose administrator access.</param>
    /// <param name="action">Verb phrase for the error detail, e.g. "disable".</param>
    /// <exception cref="ScimException">400 <c>mutability</c>.</exception>
    public void EnsureNotLastAdministrator(UserInfo user, string action)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!user.UserEnabled)
        {
            return;
        }

        int roleId = GetAdministratorRoleId();
        if (roleId == 0 || userRoleProvider.Get(user.UserID, roleId) is null)
        {
            return;
        }

        var administrators = userRoleProvider.Get()
            .WhereEquals(nameof(UserRoleInfo.RoleID), roleId)
            .Column(nameof(UserRoleInfo.UserID));

        int otherEnabledAdministrators = userProvider.Get()
            .WhereTrue(nameof(UserInfo.UserEnabled))
            .WhereNotEquals(nameof(UserInfo.UserID), user.UserID)
            .WhereIn(nameof(UserInfo.UserID), administrators)
            .Count;

        if (otherEnabledAdministrators == 0)
        {
            throw ScimException.Mutability($"Cannot {action} the last enabled Administrator.");
        }
    }
}
