using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimResourceBodyTests
{
    [Test]
    public void PrepareCreate_Drops_Read_Only_Unknown_And_Password()
    {
        var body = Fixture.Json("""
            {"schemas":["urn:ietf:params:scim:schemas:core:2.0:User"],"id":"client-id","userName":"a@example.com","displayName":"A","password":"secret",
             "locale":"en-US","groups":[{"value":"g"}],"meta":{"resourceType":"User"},"active":true,
             "urn:ietf:params:scim:schemas:extension:enterprise:2.0:User":{"department":"x"}}
            """);

        var result = ScimResourceBody.PrepareCreate(ScimResourceSchema.User, body);

        Assert.That(result.Select(p => p.Key), Is.EquivalentTo(new[] { "schemas", "userName", "active" }));
    }

    [Test]
    public void PrepareCreate_Canonicalizes_Names_And_Boolean_Strings()
    {
        var body = Fixture.Json("""{"USERNAME":"a@example.com","Active":"False","Emails":[{"VALUE":"a@example.com","Primary":"true"}]}""");

        var result = ScimResourceBody.PrepareCreate(ScimResourceSchema.User, body);
        var user = ScimUser.FromJson(result);

        Assert.That(result.ToJsonString(), Does.Contain("\"userName\"").And.Contain("\"active\":false").And.Contain("\"primary\":true"));
        Assert.That(user.UserName, Is.EqualTo("a@example.com"));
        Assert.That(user.Active, Is.False);
        Assert.That(user.GetPrimaryEmail(), Is.EqualTo("a@example.com"));
    }

    [Test]
    public void PrepareCreate_Defaults_Active_To_True_When_Omitted() =>
        Assert.That(ScimUser.FromJson(ScimResourceBody.PrepareCreate(ScimResourceSchema.User, Fixture.Json("""{"userName":"a"}"""))).Active, Is.True);

    [TestCase("""{"displayName":"x"}""")]
    [TestCase("""{"userName":""}""")]
    [TestCase("""{"userName":"   "}""")]
    [TestCase("""{"userName":null}""")]
    [TestCase("""{"userName":"a","active":"yes"}""")]
    [TestCase("""{"userName":"a","active":1}""")]
    [TestCase("""{"userName":123}""")]
    [TestCase("""{"userName":"a","name":"John"}""")]
    [TestCase("""{"userName":"a","emails":[{"value":5}]}""")]
    public void PrepareCreate_Rejects_Missing_UserName_And_Wrong_Types(string json)
    {
        var ex = Assert.Throws<ScimException>(() => ScimResourceBody.PrepareCreate(ScimResourceSchema.User, Fixture.Json(json)));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void PrepareCreate_Requires_Group_DisplayName()
    {
        var ex = Assert.Throws<ScimException>(() => ScimResourceBody.PrepareCreate(ScimResourceSchema.Group, Fixture.Json("""{"members":[]}""")));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Replace_Keeps_Read_Only_And_Clears_Omitted_Attributes()
    {
        var current = Fixture.User().ToJson();
        var body = Fixture.Json("""{"id":"ignored","userName":"john.doe@example.com","name":{"givenName":"Johnny"},"active":true,"displayName":"ignored","groups":[]}""");

        var result = ScimResourceBody.Replace(ScimResourceSchema.User, current, body);
        var user = ScimUser.FromJson(result.Resource);

        Assert.That(user.Id, Is.EqualTo(Fixture.JohnId));
        Assert.That(user.DisplayName, Is.EqualTo("John Doe"));
        Assert.That(user.Groups, Has.Count.EqualTo(1));
        Assert.That(user.Meta!.Location, Is.EqualTo($"https://example.com/scim/v2/Users/{Fixture.JohnId}"));
        Assert.That(user.ExternalId, Is.Null);
        Assert.That(user.Emails, Is.Null);
        Assert.That(user.Name!.FamilyName, Is.Null);
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "externalId", "emails", "name" }));
    }

    [Test]
    public void Replace_Without_Changes_Reports_None()
    {
        var current = Fixture.User().ToJson();

        var result = ScimResourceBody.Replace(ScimResourceSchema.User, current, current);

        Assert.That(result.HasChanges, Is.False);
    }

    [Test]
    public void Replace_Group_Members_Reports_Membership_Changes()
    {
        var body = Fixture.Json($$$"""{"displayName":"Content Editors","members":[{"value":"{{{Fixture.JohnId}}}"},{"value":"{{{Fixture.SamId}}}"}]}""");

        var result = ScimResourceBody.Replace(ScimResourceSchema.Group, Fixture.Group().ToJson(), body);

        Assert.That(result.MembersAdded, Is.EqualTo(new[] { Fixture.SamId }));
        Assert.That(result.MembersRemoved, Is.EqualTo(new[] { Fixture.JaneId }));
    }

    [Test]
    public void Replace_Requires_UserName()
    {
        var ex = Assert.Throws<ScimException>(() => ScimResourceBody.Replace(ScimResourceSchema.User, Fixture.User().ToJson(), Fixture.Json("""{"active":false}""")));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void User_Json_Round_Trip()
    {
        var json = Fixture.User().ToJson();
        var user = ScimUser.FromJson(json);

        Assert.That(json["schemas"]![0]!.GetValue<string>(), Is.EqualTo(ScimSchemaUris.User));
        Assert.That(json["groups"]![0]!["$ref"]!.GetValue<string>(), Does.EndWith(Fixture.GroupId));
        Assert.That(json["meta"]!["created"]!.GetValue<string>(), Is.EqualTo("2026-01-02T03:04:05+00:00"));
        Assert.That(json.ContainsKey("password"), Is.False);
        Assert.That(user.ToJson().ToJsonString(), Is.EqualTo(json.ToJsonString()));
    }

    [Test]
    public void Dto_Json_Is_Case_Insensitive_And_Omits_Nulls()
    {
        var json = new ScimGroup { DisplayName = "G" }.ToJson();

        Assert.That(json.ToJsonString(), Is.EqualTo("""{"schemas":["urn:ietf:params:scim:schemas:core:2.0:Group"],"displayName":"G"}"""));
        Assert.That(json["DISPLAYNAME"]?.GetValue<string>(), Is.EqualTo("G"));
    }

    [TestCase(true, "work", "p@example.com")]
    [TestCase(false, "work", "w@example.com")]
    [TestCase(false, "home", "h@example.com")]
    public void GetPrimaryEmail_Prefers_Primary_Then_Work_Then_First(bool hasPrimary, string type, string expected)
    {
        var user = new ScimUser
        {
            Emails = hasPrimary
                ? [new ScimEmail { Value = "w@example.com", Type = "work" }, new ScimEmail { Value = "p@example.com", Primary = true }]
                : [new ScimEmail { Value = "h@example.com", Type = "home" }, new ScimEmail { Value = $"{type[0]}@example.com", Type = type }],
        };

        Assert.That(user.GetPrimaryEmail(), Is.EqualTo(expected));
    }

    [Test]
    public void ParseObject_Rejects_Invalid_Json_And_Non_Objects()
    {
        Assert.That(Assert.Throws<ScimException>(() => ScimJson.ParseObject("{"))!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidSyntax));
        Assert.That(Assert.Throws<ScimException>(() => ScimJson.ParseObject("[]"))!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidSyntax));
    }

    [Test]
    public void ParseObject_Rejects_Attributes_Differing_Only_By_Case()
    {
        var ex = Assert.Throws<ScimException>(() => ScimJson.ParseObject("""{"userName":"a","USERNAME":"b"}"""));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidSyntax));
    }

    [Test]
    public async Task ParseObjectAsync_Reads_Stream()
    {
        using var stream = new MemoryStream("""{"userName":"a"}"""u8.ToArray());

        var json = await ScimJson.ParseObjectAsync(stream);

        Assert.That(json["USERNAME"]?.GetValue<string>(), Is.EqualTo("a"));
    }
}
