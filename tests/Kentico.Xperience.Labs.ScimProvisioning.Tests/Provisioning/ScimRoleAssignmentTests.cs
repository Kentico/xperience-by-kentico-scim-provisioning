using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Provisioning;

public class ScimRoleAssignmentTests
{
    private const int Editor = 1;
    private const int Reviewer = 2;
    private const int Manual = 3;

    [Test]
    public void Adds_Granted_Role_The_User_Lacks()
    {
        var changes = ScimRoleAssignment.Compute([Editor, Reviewer], grantedRoleIds: [Editor], currentRoleIds: []);

        Assert.That(changes.Added, Is.EqualTo(new[] { Editor }));
        Assert.That(changes.Removed, Is.Empty);
    }

    [Test]
    public void Removes_Mapped_Role_No_Group_Grants()
    {
        var changes = ScimRoleAssignment.Compute([Editor, Reviewer], grantedRoleIds: [Editor], currentRoleIds: [Editor, Reviewer]);

        Assert.That(changes.Added, Is.Empty);
        Assert.That(changes.Removed, Is.EqualTo(new[] { Reviewer }));
    }

    [Test]
    public void Never_Touches_Unmapped_Roles()
    {
        var changes = ScimRoleAssignment.Compute([Editor], grantedRoleIds: [], currentRoleIds: [Manual]);

        Assert.That(changes.HasChanges, Is.False);
    }

    [Test]
    public void Keeps_Role_While_Another_Group_Grants_It()
    {
        // Two mapped groups grant Editor; the user left one of them (still granted once)
        var changes = ScimRoleAssignment.Compute([Editor], grantedRoleIds: [Editor], currentRoleIds: [Editor]);

        Assert.That(changes.HasChanges, Is.False);
    }

    [Test]
    public void Removes_Role_Of_Deleted_Group_When_Passed_As_Managed()
    {
        // The only group mapped to Reviewer was deleted: Reviewer is passed as managed for this recompute
        var changes = ScimRoleAssignment.Compute([Editor, Reviewer], grantedRoleIds: [Editor], currentRoleIds: [Editor, Reviewer, Manual]);

        Assert.That(changes.Removed, Is.EqualTo(new[] { Reviewer }));
    }

    [Test]
    public void Ignores_Granted_Roles_That_Are_Not_Managed()
    {
        var changes = ScimRoleAssignment.Compute([Editor], grantedRoleIds: [Editor, Manual], currentRoleIds: []);

        Assert.That(changes.Added, Is.EqualTo(new[] { Editor }));
    }
}
