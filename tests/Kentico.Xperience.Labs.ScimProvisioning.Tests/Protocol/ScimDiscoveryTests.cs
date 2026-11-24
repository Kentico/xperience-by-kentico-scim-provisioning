using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Discovery;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimDiscoveryTests
{
    private const string BaseUrl = "https://example.com/scim/v2/";

    [Test]
    public void ServiceProviderConfig_Declares_Supported_Features()
    {
        var json = ScimDiscovery.GetServiceProviderConfig(BaseUrl);

        Assert.That(json["schemas"]![0]!.GetValue<string>(), Is.EqualTo(ScimSchemaUris.ServiceProviderConfig));
        Assert.That(json["patch"]!["supported"]!.GetValue<bool>(), Is.True);
        Assert.That(json["bulk"]!["supported"]!.GetValue<bool>(), Is.False);
        Assert.That(json["filter"]!["supported"]!.GetValue<bool>(), Is.True);
        Assert.That(json["filter"]!["maxResults"]!.GetValue<int>(), Is.EqualTo(100));
        Assert.That(json["changePassword"]!["supported"]!.GetValue<bool>(), Is.False);
        Assert.That(json["sort"]!["supported"]!.GetValue<bool>(), Is.False);
        Assert.That(json["etag"]!["supported"]!.GetValue<bool>(), Is.False);
        Assert.That(json["authenticationSchemes"]![0]!["type"]!.GetValue<string>(), Is.EqualTo("oauthbearertoken"));
        Assert.That(json["meta"]!["location"]!.GetValue<string>(), Is.EqualTo("https://example.com/scim/v2/ServiceProviderConfig"));
        Assert.That(json.ContainsKey("documentationUri"), Is.False);
    }

    [TestCase(true, new[] { "User", "Group" })]
    [TestCase(false, new[] { "User" })]
    public void ResourceTypes_Respect_Group_Flag(bool includeGroups, string[] expected)
    {
        var json = ScimDiscovery.GetResourceTypes(BaseUrl, includeGroups);
        var resources = json["Resources"]!.AsArray();

        Assert.That(json["totalResults"]!.GetValue<int>(), Is.EqualTo(expected.Length));
        Assert.That(resources.Select(r => r!["name"]!.GetValue<string>()), Is.EqualTo(expected));
        Assert.That(resources[0]!["endpoint"]!.GetValue<string>(), Is.EqualTo("/Users"));
        Assert.That(resources[0]!["schema"]!.GetValue<string>(), Is.EqualTo(ScimSchemaUris.User));
        Assert.That(resources[0]!["meta"]!["location"]!.GetValue<string>(), Is.EqualTo("https://example.com/scim/v2/ResourceTypes/User"));
    }

    [Test]
    public void ResourceType_By_Name()
    {
        Assert.That(ScimDiscovery.GetResourceType(BaseUrl, "group", includeGroups: true)?["endpoint"]?.GetValue<string>(), Is.EqualTo("/Groups"));
        Assert.That(ScimDiscovery.GetResourceType(BaseUrl, "Group", includeGroups: false), Is.Null);
        Assert.That(ScimDiscovery.GetResourceType(BaseUrl, "Device", includeGroups: true), Is.Null);
    }

    [TestCase(true, 2)]
    [TestCase(false, 1)]
    public void Schemas_Respect_Group_Flag(bool includeGroups, int count) =>
        Assert.That(ScimDiscovery.GetSchemas(BaseUrl, includeGroups)["Resources"]!.AsArray(), Has.Count.EqualTo(count));

    [Test]
    public void User_Schema_Describes_Attributes()
    {
        var schema = ScimDiscovery.GetSchema(BaseUrl, ScimSchemaUris.User, includeGroups: false)!;
        var attributes = schema["attributes"]!.AsArray().Select(a => a!.AsObject()).ToList();

        Assert.That(schema["meta"]!["location"]!.GetValue<string>(), Is.EqualTo($"https://example.com/scim/v2/Schemas/{ScimSchemaUris.User}"));
        Assert.That(attributes.Select(a => a["name"]!.GetValue<string>()), Is.EqualTo(new[] { "userName", "name", "displayName", "emails", "active", "groups" }));

        var userName = attributes[0];
        Assert.That(userName["required"]!.GetValue<bool>(), Is.True);
        Assert.That(userName["uniqueness"]!.GetValue<string>(), Is.EqualTo("server"));
        Assert.That(userName["caseExact"]!.GetValue<bool>(), Is.False);

        var emails = attributes.Single(a => a["name"]!.GetValue<string>() == "emails");
        Assert.That(emails["multiValued"]!.GetValue<bool>(), Is.True);
        Assert.That(emails["type"]!.GetValue<string>(), Is.EqualTo("complex"));
        Assert.That(emails["subAttributes"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()), Is.EqualTo(new[] { "value", "type", "primary" }));

        Assert.That(attributes.Single(a => a["name"]!.GetValue<string>() == "groups")["mutability"]!.GetValue<string>(), Is.EqualTo("readOnly"));
        Assert.That(attributes.Single(a => a["name"]!.GetValue<string>() == "active")["type"]!.GetValue<string>(), Is.EqualTo("boolean"));
    }

    [Test]
    public void Group_Schema_Describes_Members()
    {
        var schema = ScimDiscovery.GetSchema(BaseUrl, ScimSchemaUris.Group, includeGroups: true)!;
        var members = schema["attributes"]!.AsArray().Select(a => a!.AsObject()).Single(a => a["name"]!.GetValue<string>() == "members");
        var reference = members["subAttributes"]!.AsArray().Single(s => s!["name"]!.GetValue<string>() == "$ref")!;

        Assert.That(reference["type"]!.GetValue<string>(), Is.EqualTo("reference"));
        Assert.That(reference["referenceTypes"]!.AsArray().Select(r => r!.GetValue<string>()), Is.EqualTo(new[] { "User", "Group" }));
        Assert.That(ScimDiscovery.GetSchema(BaseUrl, ScimSchemaUris.Group, includeGroups: false), Is.Null);
    }

    [Test]
    public void Error_Serialization()
    {
        var json = ScimException.Conflict("User 'a' already exists.").ToError().ToJson();

        Assert.That(ScimJson.Serialize(json), Is.EqualTo("""{"schemas":["urn:ietf:params:scim:api:messages:2.0:Error"],"status":"409","scimType":"uniqueness","detail":"User 'a' already exists."}"""));
    }

    [Test]
    public void Error_Without_ScimType()
    {
        var error = ScimException.NotFound().ToError();

        Assert.That(error.ToJson().ContainsKey("scimType"), Is.False);
        Assert.That(error.ToJson()["status"]!.GetValue<string>(), Is.EqualTo("404"));
    }

    [Test]
    public void Exception_Factories_Set_Status_And_Type()
    {
        Assert.That(ScimException.Unauthorized().StatusCode, Is.EqualTo(401));
        Assert.That(ScimException.Forbidden("https").StatusCode, Is.EqualTo(403));
        Assert.That(ScimException.TooManyRequests().StatusCode, Is.EqualTo(429));
        Assert.That(ScimException.NotImplemented().StatusCode, Is.EqualTo(501));
        Assert.That(ScimException.TooMany("x").ScimType, Is.EqualTo(ScimErrorTypes.TooMany));
        Assert.That(ScimException.Mutability("x").ScimType, Is.EqualTo(ScimErrorTypes.Mutability));
        Assert.That(ScimException.BadRequest(ScimErrorTypes.Sensitive, "x").Detail, Is.EqualTo("x"));
    }
}
