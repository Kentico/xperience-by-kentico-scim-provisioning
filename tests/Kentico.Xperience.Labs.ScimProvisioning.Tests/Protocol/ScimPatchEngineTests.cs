using System.Text.Json;
using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimPatchEngineTests
{
    private const string BabsId = "2819c223-7f76-453a-919d-413861904646";

    private static ScimChangeResult PatchUser(string operations, JsonObject? user = null) =>
        ScimPatchEngine.Apply(ScimResourceSchema.User, user ?? Fixture.User().ToJson(), ScimPatchRequest.Parse(Fixture.Patch(operations)));

    private static ScimChangeResult PatchGroup(string operations, JsonObject? group = null) =>
        ScimPatchEngine.Apply(ScimResourceSchema.Group, group ?? Fixture.Group().ToJson(), ScimPatchRequest.Parse(Fixture.Patch(operations)));

    private static ScimException Fails(Func<ScimChangeResult> action) => Assert.Throws<ScimException>(() => action())!;

    private static string?[] MemberValues(JsonObject group) =>
        group["members"] is JsonArray members ? [.. members.Select(m => (string?)m!["value"])] : [];

    [Test]
    public void Parse_Rejects_Too_Many_Operations()
    {
        string operations = $"[{string.Join(',', Enumerable.Repeat("""{"op":"replace","path":"displayName","value":"x"}""", ScimPatchRequest.MaxOperations + 1))}]";

        var ex = Assert.Throws<ScimException>(() => ScimPatchRequest.Parse(Fixture.Patch(operations)));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Parse_Rejects_Too_Many_Value_Items()
    {
        string members = string.Join(',', Enumerable.Range(0, ScimPatchRequest.MaxValueItems + 1).Select(i => $$"""{"value":"{{Guid.NewGuid()}}"}"""));

        var ex = Assert.Throws<ScimException>(() => ScimPatchRequest.Parse(Fixture.Patch($$"""[{"op":"add","path":"members","value":[{{members}}]}]""")));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Add_Max_Members_Merges_Duplicates_Case_Insensitively()
    {
        var ids = Enumerable.Range(0, ScimPatchRequest.MaxValueItems - 1).Select(_ => Guid.NewGuid().ToString()).ToList();
        string members = string.Join(',', ids.Select(id => $$"""{"value":"{{id}}"}""").Append($$"""{"value":"{{ids[0].ToUpperInvariant()}}"}"""));

        var result = PatchGroup($$"""[{"op":"add","path":"members","value":[{{members}}]}]""");

        Assert.That(MemberValues(result.Resource), Has.Length.EqualTo(2 + ids.Count));
        Assert.That(result.MembersAdded, Has.Count.EqualTo(ids.Count));
    }

    // RFC 7644 §3.5.2.1: add members.
    [Test]
    public void Add_Members_Appends()
    {
        var result = PatchGroup($$$"""
            [{"op":"add","path":"members","value":[{"display":"Babs Jensen","$ref":"https://example.com/v2/Users/{{{BabsId}}}","value":"{{{BabsId}}}"}]}]
            """);

        Assert.That(MemberValues(result.Resource), Is.EqualTo(new[] { Fixture.JohnId, Fixture.JaneId, BabsId }));
        Assert.That(result.MembersAdded, Is.EqualTo(new[] { BabsId }));
        Assert.That(result.MembersRemoved, Is.Empty);
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "members" }));
        Assert.That((string?)result.Resource["members"]![2]!["$ref"], Is.EqualTo($"https://example.com/v2/Users/{BabsId}"));
    }

    [Test]
    public void Add_Existing_Member_Is_Not_Duplicated()
    {
        var result = PatchGroup($$$"""[{"op":"add","path":"members","value":[{"value":"{{{Fixture.JohnId.ToUpperInvariant()}}}","display":"john.doe@example.com"}]}]""");

        Assert.That(MemberValues(result.Resource), Has.Length.EqualTo(2));
        Assert.That(result.MembersAdded, Is.Empty);
        Assert.That(result.HasChanges, Is.False);
    }

    [Test]
    public void Add_Single_Object_To_Multi_Valued_Attribute()
    {
        var result = PatchGroup($$$"""[{"op":"add","path":"members","value":{"value":"{{{BabsId}}}"}}]""");

        Assert.That(result.MembersAdded, Is.EqualTo(new[] { BabsId }));
    }

    [Test]
    public void Add_Members_To_Group_Without_Members()
    {
        var group = Fixture.Group();
        group.Members = null;

        var result = PatchGroup($$$"""[{"op":"add","path":"members","value":[{"value":"{{{BabsId}}}"}]}]""", group.ToJson());

        Assert.That(MemberValues(result.Resource), Is.EqualTo(new[] { BabsId }));
    }

    // RFC 7644 §3.5.2.1: add without path.
    [Test]
    public void Add_Without_Path_Merges_Attributes()
    {
        var result = PatchUser("""[{"op":"add","value":{"emails":[{"value":"babs@jensen.org","type":"home"}],"externalId":"new-ext"}}]""");

        var emails = result.Resource["emails"]!.AsArray();
        Assert.That(emails, Has.Count.EqualTo(2));
        Assert.That((string?)emails[1]!["value"], Is.EqualTo("babs@jensen.org"));
        Assert.That((string?)result.Resource["externalId"], Is.EqualTo("new-ext"));
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "emails", "externalId" }));
    }

    [Test]
    public void Add_Without_Path_Ignores_Read_Only_Attributes()
    {
        var result = PatchGroup("""[{"op":"replace","value":{"id":"other-id","meta":{"resourceType":"X"},"displayName":"Content Managers"}}]""");

        Assert.That((string?)result.Resource["id"], Is.EqualTo(Fixture.GroupId));
        Assert.That((string?)result.Resource["meta"]!["resourceType"], Is.EqualTo("Group"));
        Assert.That((string?)result.Resource["displayName"], Is.EqualTo("Content Managers"));
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "displayName" }));
    }

    [Test]
    public void Add_Without_Path_Accepts_Core_Schema_Urn_Object()
    {
        var result = PatchUser("""[{"op":"replace","value":{"urn:ietf:params:scim:schemas:core:2.0:User":{"active":false}}}]""");

        Assert.That((bool?)result.Resource["active"], Is.False);
    }

    [Test]
    public void Add_Without_Path_Requires_Object_Value()
    {
        var ex = Fails(() => PatchUser("""[{"op":"add","value":"text"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Add_Without_Path_Unknown_Attribute_Fails()
    {
        var ex = Fails(() => PatchUser("""[{"op":"add","value":{"nickName":"Babs"}}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Add_Sub_Attribute_Creates_Parent()
    {
        var user = Fixture.User();
        user.Name = null;

        var result = PatchUser("""[{"op":"add","path":"name.familyName","value":"Jensen"}]""", user.ToJson());

        Assert.That((string?)result.Resource["name"]!["familyName"], Is.EqualTo("Jensen"));
    }

    [Test]
    public void Add_With_Filter_Sets_Sub_Attribute_Of_Matches()
    {
        var result = PatchUser("""[{"op":"add","path":"emails[type eq \"work\"].value","value":"new@example.com"}]""");

        Assert.That((string?)result.Resource["emails"]![0]!["value"], Is.EqualTo("new@example.com"));
        Assert.That(result.Resource["emails"]!.AsArray(), Has.Count.EqualTo(1));
    }

    [Test]
    public void Add_With_Filter_And_No_Match_Creates_Value_From_Filter()
    {
        var user = Fixture.User();
        user.Emails = null;

        var result = PatchUser("""[{"op":"add","path":"emails[type eq \"work\"].value","value":"new@example.com"}]""", user.ToJson());

        var email = result.Resource["emails"]![0]!.AsObject();
        Assert.That((string?)email["type"], Is.EqualTo("work"));
        Assert.That((string?)email["value"], Is.EqualTo("new@example.com"));
    }

    [Test]
    public void Add_Requires_Value()
    {
        var ex = Fails(() => PatchUser("""[{"op":"add","path":"externalId"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    // RFC 7644 §3.5.2.2: remove a single member.
    [Test]
    public void Remove_Member_By_Filter()
    {
        var result = PatchGroup($$$"""[{"op":"remove","path":"members[value eq \"{{{Fixture.JaneId}}}\"]"}]""");

        Assert.That(MemberValues(result.Resource), Is.EqualTo(new[] { Fixture.JohnId }));
        Assert.That(result.MembersRemoved, Is.EqualTo(new[] { Fixture.JaneId }));
        Assert.That(result.MembersAdded, Is.Empty);
    }

    [Test]
    public void Remove_Member_By_Filter_Without_Match_Changes_Nothing()
    {
        var result = PatchGroup($$$"""[{"op":"remove","path":"members[value eq \"{{{BabsId}}}\"]"}]""");

        Assert.That(result.HasChanges, Is.False);
    }

    // RFC 7644 §3.5.2.2: remove all members.
    [Test]
    public void Remove_All_Members()
    {
        var result = PatchGroup("""[{"op":"remove","path":"members"}]""");

        Assert.That(result.Resource.ContainsKey("members"), Is.False);
        Assert.That(result.MembersRemoved, Is.EquivalentTo(new[] { Fixture.JohnId, Fixture.JaneId }));
    }

    [Test]
    public void Remove_Last_Filtered_Member_Unassigns_Attribute()
    {
        var group = Fixture.Group();
        group.Members = [new ScimMember { Value = Fixture.JohnId }];

        var result = PatchGroup($$$"""[{"op":"remove","path":"members[value eq \"{{{Fixture.JohnId}}}\"]"}]""", group.ToJson());

        Assert.That(result.Resource.ContainsKey("members"), Is.False);
    }

    // RFC 7644 §3.5.2.2: remove all members, then add new ones (same as replace).
    [Test]
    public void Remove_All_Then_Add_Members()
    {
        var result = PatchGroup($$$"""
            [{"op":"remove","path":"members"},{"op":"add","path":"members","value":[{"value":"{{{BabsId}}}"},{"value":"{{{Fixture.JohnId}}}"}]}]
            """);

        Assert.That(MemberValues(result.Resource), Is.EqualTo(new[] { BabsId, Fixture.JohnId }));
        Assert.That(result.MembersAdded, Is.EqualTo(new[] { BabsId }));
        Assert.That(result.MembersRemoved, Is.EqualTo(new[] { Fixture.JaneId }));
    }

    [Test]
    public void Remove_Without_Path_Fails_With_NoTarget()
    {
        var ex = Fails(() => PatchGroup("""[{"op":"remove"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.NoTarget));
    }

    [Test]
    public void Remove_Sub_Attribute()
    {
        var result = PatchUser("""[{"op":"remove","path":"name.givenName"}]""");

        Assert.That(result.Resource["name"]!.AsObject().ContainsKey("givenName"), Is.False);
        Assert.That((string?)result.Resource["name"]!["familyName"], Is.EqualTo("Doe"));
    }

    [Test]
    public void Remove_Required_Attribute_Fails_Validation()
    {
        var ex = Fails(() => PatchUser("""[{"op":"remove","path":"userName"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Remove_Sub_Attribute_Of_Filtered_Values()
    {
        var result = PatchUser("""[{"op":"remove","path":"emails[type eq \"work\"].primary"}]""");

        Assert.That(result.Resource["emails"]![0]!.AsObject().ContainsKey("primary"), Is.False);
    }

    // RFC 7644 §3.5.2.3: replace all members.
    [Test]
    public void Replace_Members_Replaces_Collection()
    {
        var result = PatchGroup($$$"""[{"op":"replace","path":"members","value":[{"display":"Babs Jensen","value":"{{{BabsId}}}"}]}]""");

        Assert.That(MemberValues(result.Resource), Is.EqualTo(new[] { BabsId }));
        Assert.That(result.MembersAdded, Is.EqualTo(new[] { BabsId }));
        Assert.That(result.MembersRemoved, Is.EquivalentTo(new[] { Fixture.JohnId, Fixture.JaneId }));
    }

    [Test]
    public void Replace_Members_With_Empty_Array_Unassigns()
    {
        var result = PatchGroup("""[{"op":"replace","path":"members","value":[]}]""");

        Assert.That(result.Resource.ContainsKey("members"), Is.False);
        Assert.That(result.MembersRemoved, Has.Count.EqualTo(2));
    }

    // RFC 7644 §3.5.2.3: replace a sub-attribute of filtered values.
    [Test]
    public void Replace_Filtered_Sub_Attribute()
    {
        var result = PatchUser("""[{"op":"replace","path":"emails[type eq \"work\"].value","value":"replaced@example.com"}]""");

        Assert.That((string?)result.Resource["emails"]![0]!["value"], Is.EqualTo("replaced@example.com"));
        Assert.That((bool?)result.Resource["emails"]![0]!["primary"], Is.True);
    }

    [Test]
    public void Replace_Filtered_Value_Without_Match_Fails_With_NoTarget()
    {
        var ex = Fails(() => PatchUser("""[{"op":"replace","path":"emails[type eq \"home\"].value","value":"x@example.com"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.NoTarget));
    }

    [Test]
    public void Replace_Filtered_Whole_Value_Merges()
    {
        var result = PatchUser("""[{"op":"replace","path":"emails[type eq \"work\"]","value":{"value":"merged@example.com"}}]""");

        var email = result.Resource["emails"]![0]!.AsObject();
        Assert.That((string?)email["value"], Is.EqualTo("merged@example.com"));
        Assert.That((string?)email["type"], Is.EqualTo("work"));
    }

    // RFC 7644 §3.5.2.3: replace without path.
    [Test]
    public void Replace_Without_Path()
    {
        var result = PatchUser("""[{"op":"replace","value":{"emails":[{"value":"bjensen@example.com","type":"work","primary":true}],"userName":"bjensen@example.com","name":{"givenName":"Barbara"}}}]""");

        Assert.That((string?)result.Resource["userName"], Is.EqualTo("bjensen@example.com"));
        Assert.That(result.Resource["emails"]!.AsArray(), Has.Count.EqualTo(1));
        Assert.That((string?)result.Resource["name"]!["givenName"], Is.EqualTo("Barbara"));
        Assert.That((string?)result.Resource["name"]!["familyName"], Is.EqualTo("Doe"), "replace on a complex attribute keeps sub-attributes not in the value");
        Assert.That(result.ChangedAttributes, Is.EquivalentTo(new[] { "userName", "emails", "name" }));
    }

    [Test]
    public void Replace_Active()
    {
        var result = PatchUser("""[{"op":"replace","path":"active","value":false}]""");

        Assert.That((bool?)result.Resource["active"], Is.False);
        Assert.That(result.IsChanged("ACTIVE"), Is.True);
        Assert.That(ScimUser.FromJson(result.Resource).Active, Is.False);
    }

    [Test]
    public void Replace_With_Null_Unassigns()
    {
        var result = PatchUser("""[{"op":"replace","path":"externalId","value":null}]""");

        Assert.That(result.Resource.ContainsKey("externalId"), Is.False);
    }

    [Test]
    public void Replace_Missing_Attribute_Adds_It()
    {
        var user = Fixture.User();
        user.ExternalId = null;

        var result = PatchUser("""[{"op":"replace","path":"externalId","value":"abc"}]""", user.ToJson());

        Assert.That((string?)result.Resource["externalId"], Is.EqualTo("abc"));
    }

    [Test]
    public void Replace_Group_DisplayName()
    {
        var result = PatchGroup("""[{"op":"replace","path":"displayName","value":"Content Managers"}]""");

        Assert.That(ScimGroup.FromJson(result.Resource).DisplayName, Is.EqualTo("Content Managers"));
        Assert.That(result.MembersAdded, Is.Empty);
        Assert.That(result.MembersRemoved, Is.Empty);
    }

    [Test]
    public void Attribute_Names_In_Paths_Are_Case_Insensitive()
    {
        var result = PatchUser("""[{"op":"replace","path":"NAME.GIVENNAME","value":"Jonathan"},{"op":"replace","path":"urn:ietf:params:scim:schemas:core:2.0:User:Active","value":false}]""");

        Assert.That((string?)result.Resource["name"]!["givenName"], Is.EqualTo("Jonathan"));
        Assert.That(result.Resource.ContainsKey("active"), Is.True);
    }

    [Test]
    public void Setting_Primary_Clears_Other_Primary_Values()
    {
        var result = PatchUser("""[{"op":"add","path":"emails","value":[{"value":"other@example.com","type":"home","primary":true}]}]""");

        var emails = result.Resource["emails"]!.AsArray();
        Assert.That((bool?)emails[0]!["primary"], Is.False);
        Assert.That((bool?)emails[1]!["primary"], Is.True);
        Assert.That(ScimUser.FromJson(result.Resource).GetPrimaryEmail(), Is.EqualTo("other@example.com"));
    }

    [TestCase("id")]
    [TestCase("meta")]
    [TestCase("meta.created")]
    [TestCase("groups")]
    [TestCase("displayName")]
    public void Path_To_Read_Only_Attribute_Fails_With_Mutability(string path)
    {
        var ex = Fails(() => PatchUser($$$"""[{"op":"replace","path":"{{{path}}}","value":"x"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.Mutability));
    }

    [Test]
    public void Remove_Read_Only_Attribute_Fails_With_Mutability()
    {
        var ex = Fails(() => PatchUser("""[{"op":"remove","path":"groups"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.Mutability));
    }

    [TestCase("title")]
    [TestCase("name.middleName")]
    [TestCase("urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:department")]
    [TestCase("urn:ietf:params:scim:schemas:extension:enterprise:2.0:User")]
    [TestCase("active[value eq \"x\"]")]
    [TestCase("emails.value")]
    [TestCase("emails[unknown eq \"x\"].value")]
    public void Invalid_Paths_Fail_With_InvalidPath(string path)
    {
        var ex = Fails(() => PatchUser($$$"""[{"op":"add","path":{{{JsonSerializer.Serialize(path)}}},"value":"x"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidPath));
    }

    [Test]
    public void Wrong_Value_Type_Fails_With_InvalidValue()
    {
        var ex = Fails(() => PatchUser("""[{"op":"replace","path":"active","value":"False"}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void Operation_Name_Is_Case_Sensitive_In_The_Engine()
    {
        var ex = Fails(() => PatchUser("""[{"op":"Replace","path":"active","value":false}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidSyntax));
    }

    [Test]
    public void Failure_Leaves_Input_Unchanged_And_Success_Does_Not_Mutate_Input()
    {
        var user = Fixture.User().ToJson();
        string original = user.ToJsonString();

        Fails(() => PatchUser("""[{"op":"replace","path":"active","value":false},{"op":"remove"}]""", user));
        PatchUser("""[{"op":"replace","path":"active","value":false}]""", user);

        Assert.That(user.ToJsonString(), Is.EqualTo(original));
    }

    [Test]
    public void Operations_Apply_In_Order()
    {
        var result = PatchUser("""[{"op":"replace","path":"externalId","value":"one"},{"op":"replace","path":"externalId","value":"two"}]""");

        Assert.That((string?)result.Resource["externalId"], Is.EqualTo("two"));
    }

    [Test]
    public void Members_Without_Value_Fail_Validation()
    {
        var ex = Fails(() => PatchGroup("""[{"op":"add","path":"members","value":[{"display":"no id"}]}]"""));

        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }
}
