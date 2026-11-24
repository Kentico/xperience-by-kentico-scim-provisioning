namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// Role changes for one user.
/// </summary>
/// <param name="Added">Role IDs to assign.</param>
/// <param name="Removed">Role IDs to remove.</param>
internal sealed record ScimRoleChanges(IReadOnlyList<int> Added, IReadOnlyList<int> Removed)
{
    public bool HasChanges => Added.Count > 0 || Removed.Count > 0;
}

/// <summary>
/// The role rule (PLAN D14): for every role mapped by at least one SCIM group (plus roles whose mapping was just
/// removed), the user has the role if and only if a mapped group they belong to grants it. Other roles are never touched.
/// </summary>
internal static class ScimRoleAssignment
{
    /// <summary>
    /// Computes the changes for one user.
    /// </summary>
    /// <param name="managedRoleIds">Roles SCIM controls: mapped by a group, or unmapped by the current request.</param>
    /// <param name="grantedRoleIds">Roles granted by the mapped groups the user belongs to.</param>
    /// <param name="currentRoleIds">Roles the user has now (any role; unmanaged ones are ignored).</param>
    public static ScimRoleChanges Compute(IEnumerable<int> managedRoleIds, IEnumerable<int> grantedRoleIds, IEnumerable<int> currentRoleIds)
    {
        var managed = managedRoleIds.ToHashSet();
        var granted = grantedRoleIds.Where(managed.Contains).ToHashSet();
        var current = currentRoleIds.ToHashSet();

        return new ScimRoleChanges(
            [.. granted.Where(r => !current.Contains(r)).Order()],
            [.. current.Where(r => managed.Contains(r) && !granted.Contains(r)).Order()]);
    }
}
