using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Normalization;

/// <summary>
/// Okta and Entra request bodies (Fixtures/) run end to end through <see cref="ScimRequestProcessor"/>.
/// </summary>
public class VendorRequestTests
{
    private readonly ScimRequestProcessor processor = new();

    [Test]
    public void Entra_Create_User_Ignores_Extension_And_Read_Only_Attributes()
    {
        var created = processor.PrepareCreate(ScimResourceSchema.User, Fixture.Load("Entra/user-create.json"));
        var user = ScimUser.FromJson(created);

        Assert.That(user.UserName, Is.EqualTo("bjensen@example.com"));
        Assert.That(user.ExternalId, Is.EqualTo("0a21f0f2-8d2a-4f8e-bf98-7363c4aed4ef"));
        Assert.That(user.Name!.GivenName, Is.EqualTo("Barbara"));
        Assert.That(user.Name.Formatted, Is.EqualTo("Barbara Jensen"));
        Assert.That(user.GetPrimaryEmail(), Is.EqualTo("bjensen@example.com"));
        Assert.That(user.Active, Is.True);
        Assert.That(user.DisplayName, Is.Null);
        Assert.That(created.ContainsKey(ScimSchemaUris.EnterpriseUser), Is.False);
        Assert.That(created.ContainsKey("roles"), Is.False);
    }

    [Test]
    public void Entra_Deactivate_With_String_Boolean_And_Capitalized_Op()
    {
        var result = processor.Patch(ScimResourceSchema.User, Fixture.User().ToJson(), Fixture.Load("Entra/user-patch-deactivate.json"));

        Assert.That(ScimUser.FromJson(result.Resource).Active, Is.False);
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "active" }));
    }

    [Test]
    public void Entra_Update_Ignores_DisplayName_Title_And_Extension()
    {
        var result = processor.Patch(ScimResourceSchema.User, Fixture.User().ToJson(), Fixture.Load("Entra/user-patch-update.json"));
        var user = ScimUser.FromJson(result.Resource);

        Assert.That(user.Name!.GivenName, Is.EqualTo("Babs"));
        Assert.That(user.GetPrimaryEmail(), Is.EqualTo("babs.jensen@example.com"));
        Assert.That(user.ExternalId, Is.EqualTo("0a21f0f2-8d2a-4f8e-bf98-7363c4aed4ef"));
        Assert.That(user.DisplayName, Is.EqualTo("John Doe"), "displayName is computed by the provider");
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "name", "emails", "externalId" }));
    }

    [Test]
    public void Entra_Pathless_Add_With_Dotted_Names()
    {
        var user = Fixture.User();
        user.Active = false;

        var result = processor.Patch(ScimResourceSchema.User, user.ToJson(), Fixture.Load("Entra/user-patch-pathless.json"));
        var updated = ScimUser.FromJson(result.Resource);

        Assert.That(updated.Name!.GivenName, Is.EqualTo("Barbara"));
        Assert.That(updated.Name.FamilyName, Is.EqualTo("Jensen-Smith"));
        Assert.That(updated.Active, Is.True);
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "name", "active" }));
    }

    [Test]
    public void Entra_Add_Members()
    {
        var group = Fixture.Group();
        group.Members = [new ScimMember { Value = Fixture.JohnId }];

        var result = processor.Patch(ScimResourceSchema.Group, group.ToJson(), Fixture.Load("Entra/group-patch-add-members.json"));

        Assert.That(result.MembersAdded, Is.EqualTo(new[] { Fixture.JaneId }));
        Assert.That(ScimGroup.FromJson(result.Resource).Members, Has.Count.EqualTo(2));
    }

    [Test]
    public void Entra_Remove_Members_Listed_In_Value()
    {
        var result = processor.Patch(ScimResourceSchema.Group, Fixture.Group().ToJson(), Fixture.Load("Entra/group-patch-remove-members.json"));

        Assert.That(result.MembersRemoved, Is.EqualTo(new[] { Fixture.JaneId }));
        Assert.That(ScimGroup.FromJson(result.Resource).Members!.Select(m => m.Value), Is.EqualTo(new[] { Fixture.JohnId }));
    }

    [Test]
    public void Entra_Rename_Group()
    {
        var result = processor.Patch(ScimResourceSchema.Group, Fixture.Group().ToJson(), Fixture.Load("Entra/group-patch-rename.json"));

        Assert.That(ScimGroup.FromJson(result.Resource).DisplayName, Is.EqualTo("Content Managers"));
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "displayName" }));
    }

    [Test]
    public void Okta_Create_User_Ignores_Password_And_Unknown_Attributes()
    {
        var created = processor.PrepareCreate(ScimResourceSchema.User, Fixture.Load("Okta/user-create.json"));

        Assert.That(created.Select(p => p.Key), Is.EquivalentTo(new[] { "schemas", "userName", "name", "emails", "externalId", "active" }));
        Assert.That(ScimUser.FromJson(created).UserName, Is.EqualTo("john.doe@example.com"));
    }

    [Test]
    public void Okta_Put_Deactivates_User_And_Keeps_Read_Only_Attributes()
    {
        var result = processor.Replace(ScimResourceSchema.User, Fixture.User().ToJson(), Fixture.Load("Okta/user-put-deactivate.json"));
        var user = ScimUser.FromJson(result.Resource);

        Assert.That(user.Active, Is.False);
        Assert.That(user.Groups, Has.Count.EqualTo(1), "groups is read-only; the empty array in the body is ignored");
        Assert.That(user.Meta!.Created, Is.Not.Null);
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "active" }));
    }

    [Test]
    public void Okta_Put_Group_Replaces_Members()
    {
        var result = processor.Replace(ScimResourceSchema.Group, Fixture.Group().ToJson(), Fixture.Load("Okta/group-put.json"));

        Assert.That(result.MembersAdded, Is.EqualTo(new[] { Fixture.SamId }));
        Assert.That(result.MembersRemoved, Is.EqualTo(new[] { Fixture.JaneId }));
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "members" }));
    }

    [Test]
    public void Okta_Patch_Deactivate()
    {
        var result = processor.Patch(ScimResourceSchema.User, Fixture.User().ToJson(), Fixture.Load("Okta/user-patch-deactivate.json"));

        Assert.That(ScimUser.FromJson(result.Resource).Active, Is.False);
    }

    [Test]
    public void Okta_Patch_Remove_Member()
    {
        var result = processor.Patch(ScimResourceSchema.Group, Fixture.Group().ToJson(), Fixture.Load("Okta/group-patch-remove-member.json"));

        Assert.That(result.MembersRemoved, Is.EqualTo(new[] { Fixture.JaneId }));
    }

    [Test]
    public void Okta_Patch_Rename_Ignores_Id_In_Value()
    {
        var result = processor.Patch(ScimResourceSchema.Group, Fixture.Group().ToJson(), Fixture.Load("Okta/group-patch-rename.json"));

        Assert.That(ScimGroup.FromJson(result.Resource).DisplayName, Is.EqualTo("Content Managers"));
        Assert.That(ScimGroup.FromJson(result.Resource).Id, Is.EqualTo(Fixture.GroupId));
    }

    [Test]
    public void Patch_Of_Read_Only_Attribute_Still_Fails_After_Normalization()
    {
        var ex = Assert.Throws<ScimException>(() => processor.Patch(
            ScimResourceSchema.User,
            Fixture.User().ToJson(),
            Fixture.Patch("""[{"op":"Replace","path":"groups","value":[]}]""")));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.Mutability));
    }
}
