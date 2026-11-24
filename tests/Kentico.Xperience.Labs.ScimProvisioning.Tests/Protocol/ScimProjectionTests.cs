using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimProjectionTests
{
    private static JsonObject ProjectUser(string? attributes, string? excluded) =>
        ScimProjection.Apply(Fixture.User().ToJson(), ScimResourceSchema.User, attributes, excluded);

    [Test]
    public void No_Parameters_Returns_Everything()
    {
        var user = Fixture.User().ToJson();

        Assert.That(ScimProjection.Apply(user, ScimResourceSchema.User, null, null).ToJsonString(), Is.EqualTo(user.ToJsonString()));
    }

    [Test]
    public void Attributes_Returns_Requested_Plus_Always_Returned()
    {
        var result = ProjectUser("userName", null);

        Assert.That(result.Select(p => p.Key), Is.EqualTo(new[] { "schemas", "id", "userName", "meta" }));
        Assert.That(result["meta"]!.AsObject().Select(p => p.Key), Is.EqualTo(new[] { "resourceType" }));
    }

    [Test]
    public void Attributes_With_Sub_Attributes_And_Urn()
    {
        var result = ProjectUser("NAME.givenName, emails.value,urn:ietf:params:scim:schemas:core:2.0:User:active", null);

        Assert.That(result["name"]!.ToJsonString(), Is.EqualTo("""{"givenName":"John"}"""));
        Assert.That(result["emails"]!.ToJsonString(), Is.EqualTo("""[{"value":"john.doe@example.com"}]"""));
        Assert.That((bool?)result["active"], Is.True);
        Assert.That(result.ContainsKey("userName"), Is.False);
    }

    [Test]
    public void Attributes_Meta_Returns_Whole_Meta()
    {
        var result = ProjectUser("meta", null);

        Assert.That(result["meta"]!.AsObject().ContainsKey("location"), Is.True);
    }

    [Test]
    public void ExcludedAttributes_Removes_Members()
    {
        var group = Fixture.Group().ToJson();

        var result = ScimProjection.Apply(group, ScimResourceSchema.Group, null, "members");

        Assert.That(result.ContainsKey("members"), Is.False);
        Assert.That((string?)result["displayName"], Is.EqualTo("Content Editors"));
        Assert.That(group.ContainsKey("members"), Is.True, "input is not modified");
    }

    [Test]
    public void ExcludedAttributes_Cannot_Remove_Always_Returned()
    {
        var result = ProjectUser(null, "id,schemas,meta,emails.primary,name.givenName");

        Assert.That(result.ContainsKey("id"), Is.True);
        Assert.That(result.ContainsKey("schemas"), Is.True);
        Assert.That(result["meta"]!.ToJsonString(), Is.EqualTo("""{"resourceType":"User"}"""));
        Assert.That(result["emails"]![0]!.AsObject().ContainsKey("primary"), Is.False);
        Assert.That(result["name"]!.ToJsonString(), Is.EqualTo("""{"familyName":"Doe"}"""));
    }

    [Test]
    public void ExcludedAttributes_Meta_Sub_Attribute_Keeps_ResourceType()
    {
        var result = ProjectUser(null, "meta.resourceType,meta.location");

        Assert.That(result["meta"]!.AsObject().Select(p => p.Key), Is.EqualTo(new[] { "resourceType", "created", "lastModified" }));
    }

    [Test]
    public void Attributes_Wins_Over_ExcludedAttributes()
    {
        var result = ProjectUser("userName", "userName");

        Assert.That(result.ContainsKey("userName"), Is.True);
    }

    [Test]
    public void Invalid_And_Unknown_Names_Are_Ignored()
    {
        var result = ProjectUser("userName,,not a path,nickName", null);

        Assert.That(result.Select(p => p.Key), Is.EqualTo(new[] { "schemas", "id", "userName", "meta" }));
    }
}
