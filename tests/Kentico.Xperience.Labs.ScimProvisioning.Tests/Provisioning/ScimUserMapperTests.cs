using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Provisioning;

public class ScimUserMapperTests
{
    private const string BaseUrl = "https://example.com/scim/v2";
    private static readonly Guid userId = Guid.Parse("8f1d2c3b-4a5e-4f60-9a7b-1c2d3e4f5a6b");
    private static readonly Guid groupId = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");

    private static ScimUserRecord Record(string? first = "Alice", string? last = "Smith", string? email = "alice@example.com", bool enabled = true, string? externalId = "00u1") =>
        new(userId, "alice@example.com", first, last, email, enabled, externalId, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local), new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Local));

    [Test]
    public void ToScim_Returns_Every_Supported_Attribute()
    {
        var user = ScimUserMapper.ToScim(Record(), [new ScimGroupReferenceRecord(groupId, "Editors")], BaseUrl);

        Assert.That(user.Id, Is.EqualTo(userId.ToString()));
        Assert.That(user.ExternalId, Is.EqualTo("00u1"));
        Assert.That(user.UserName, Is.EqualTo("alice@example.com"));
        Assert.That(user.Name!.GivenName, Is.EqualTo("Alice"));
        Assert.That(user.Name.FamilyName, Is.EqualTo("Smith"));
        Assert.That(user.Name.Formatted, Is.EqualTo("Alice Smith"));
        Assert.That(user.DisplayName, Is.EqualTo("Alice Smith"));
        Assert.That(user.Emails!.Single().Value, Is.EqualTo("alice@example.com"));
        Assert.That(user.Emails!.Single().Type, Is.EqualTo("work"));
        Assert.That(user.Emails!.Single().Primary, Is.True);
        Assert.That(user.Active, Is.True);
        Assert.That(user.Groups!.Single().Value, Is.EqualTo(groupId.ToString()));
        Assert.That(user.Groups!.Single().Display, Is.EqualTo("Editors"));
        Assert.That(user.Groups!.Single().Ref, Is.EqualTo($"{BaseUrl}/Groups/{groupId}"));
        Assert.That(user.Meta!.ResourceType, Is.EqualTo("User"));
        Assert.That(user.Meta.Location, Is.EqualTo($"{BaseUrl}/Users/{userId}"));
        Assert.That(user.Meta.Created!.Value.DateTime, Is.EqualTo(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local)));
    }

    [Test]
    public void ToScim_Omits_Empty_Values_And_Falls_Back_To_UserName()
    {
        var user = ScimUserMapper.ToScim(Record(first: "", last: null, email: " ", enabled: false, externalId: ""), null, BaseUrl);

        Assert.That(user.Name, Is.Null);
        Assert.That(user.Emails, Is.Null);
        Assert.That(user.ExternalId, Is.Null);
        Assert.That(user.DisplayName, Is.EqualTo("alice@example.com"));
        Assert.That(user.Active, Is.False);
        Assert.That(user.Groups, Is.Null);
    }

    [Test]
    public void FromScim_Reads_Values_To_Store()
    {
        var values = ScimUserMapper.FromScim(new ScimUser
        {
            UserName = " alice@example.com ",
            Name = new ScimName { GivenName = "Alice", FamilyName = "Smith" },
            Emails =
            [
                new ScimEmail { Value = "home@example.com", Type = "home" },
                new ScimEmail { Value = "alice@example.com", Type = "work" },
            ],
            Active = false,
            ExternalId = " ",
        });

        Assert.That(values, Is.EqualTo(new ScimUserValues("alice@example.com", "Alice", "Smith", "alice@example.com", false, null)));
    }

    [Test]
    public void FromScim_Rejects_Values_Longer_Than_Columns()
    {
        var user = new ScimUser { UserName = "a@example.com", Name = new ScimName { GivenName = new string('x', 101) } };

        var ex = Assert.Throws<ScimException>(() => ScimUserMapper.FromScim(user));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Entra_Patch_On_Mapped_User_Updates_Name_And_Email()
    {
        var current = ScimUserMapper.ToScim(Record(), [], BaseUrl).ToJson();
        var body = ScimJson.ParseObject("""
            {"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":[
              {"op":"Replace","value":{"displayName":"Alicia Smith","name.givenName":"Alicia"}},
              {"op":"Replace","path":"emails[type eq \"work\"].value","value":"alicia@example.com"}]}
            """);

        var result = new ScimRequestProcessor().Patch(ScimResourceSchema.User, current, body);
        var values = ScimUserMapper.FromScim(ScimUser.FromJson(result.Resource));

        Assert.That(values.FirstName, Is.EqualTo("Alicia"));
        Assert.That(values.Email, Is.EqualTo("alicia@example.com"));
        Assert.That(values.Active, Is.True);
    }

    [Test]
    public void Entra_Deactivate_Patch_Sets_Active_False()
    {
        var current = ScimUserMapper.ToScim(Record(), [], BaseUrl).ToJson();
        var body = ScimJson.ParseObject("""
            {"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":[{"op":"Replace","path":"active","value":"False"}]}
            """);

        var result = new ScimRequestProcessor().Patch(ScimResourceSchema.User, current, body);

        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "active" }));
        Assert.That(ScimUserMapper.FromScim(ScimUser.FromJson(result.Resource)).Active, Is.False);
    }

    [Test]
    public void Okta_Put_Built_From_Get_Changes_Nothing()
    {
        var current = ScimUserMapper.ToScim(Record(), [], BaseUrl).ToJson();
        var body = ScimJson.CloneObject(current);
        body["password"] = "secret";

        var result = new ScimRequestProcessor().Replace(ScimResourceSchema.User, current, body);

        Assert.That(result.HasChanges, Is.False);
    }
}
