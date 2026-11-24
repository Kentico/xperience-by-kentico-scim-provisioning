using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Provisioning;

public class ScimGroupMapperTests
{
    private const string BaseUrl = "https://example.com/scim/v2";
    private static readonly Guid groupId = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
    private static readonly Guid alice = Guid.Parse("8f1d2c3b-4a5e-4f60-9a7b-1c2d3e4f5a6b");
    private static readonly Guid bob = Guid.Parse("1b2c3d4e-5f60-4a7b-8c9d-0e1f2a3b4c5d");

    private static ScimGroupRecord Record() => new(groupId, "Editors", "grp-1", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Local));

    [Test]
    public void ToScim_Returns_Members_With_Refs()
    {
        var group = ScimGroupMapper.ToScim(Record(), [new ScimMemberRecord(alice, "alice@example.com")], BaseUrl);

        Assert.That(group.Id, Is.EqualTo(groupId.ToString()));
        Assert.That(group.DisplayName, Is.EqualTo("Editors"));
        Assert.That(group.ExternalId, Is.EqualTo("grp-1"));
        Assert.That(group.Members!.Single().Value, Is.EqualTo(alice.ToString()));
        Assert.That(group.Members!.Single().Display, Is.EqualTo("alice@example.com"));
        Assert.That(group.Members!.Single().Ref, Is.EqualTo($"{BaseUrl}/Users/{alice}"));
        Assert.That(group.Meta!.Location, Is.EqualTo($"{BaseUrl}/Groups/{groupId}"));
    }

    [Test]
    public void FromScim_Requires_DisplayName()
    {
        var ex = Assert.Throws<ScimException>(() => ScimGroupMapper.FromScim(new ScimGroup { DisplayName = " " }));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void FromScim_Trims_And_Clears_Empty_ExternalId() =>
        Assert.That(ScimGroupMapper.FromScim(new ScimGroup { DisplayName = " Editors ", ExternalId = "" }), Is.EqualTo(new ScimGroupValues("Editors", null)));

    [Test]
    public void ParseMemberIds_Skips_Non_Guids_And_Duplicates() =>
        Assert.That(
            ScimGroupMapper.ParseMemberIds([alice.ToString(), "42", null, alice.ToString().ToUpperInvariant(), bob.ToString()]),
            Is.EqualTo(new[] { alice, bob }));

    [Test]
    public void Entra_Member_Removal_Patch_Reports_Removed_Member()
    {
        var current = ScimGroupMapper.ToScim(Record(), [new ScimMemberRecord(alice, "alice@example.com"), new ScimMemberRecord(bob, "bob@example.com")], BaseUrl).ToJson();
        var body = ScimJson.ParseObject($$"""
            {"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":[{"op":"Remove","path":"members","value":[{"value":"{{alice}}"}]}]}
            """);

        var result = new ScimRequestProcessor().Patch(ScimResourceSchema.Group, current, body);

        Assert.That(ScimGroupMapper.ParseMemberIds(result.MembersRemoved), Is.EqualTo(new[] { alice }));
        Assert.That(result.MembersAdded, Is.Empty);
    }

    [Test]
    public void Okta_Group_Put_Reports_Added_And_Removed_Members()
    {
        var current = ScimGroupMapper.ToScim(Record(), [new ScimMemberRecord(alice, "alice@example.com")], BaseUrl).ToJson();
        var body = ScimJson.ParseObject($$"""
            {"schemas":["urn:ietf:params:scim:schemas:core:2.0:Group"],"id":"{{groupId}}","displayName":"Content editors","members":[{"value":"{{bob}}","display":"bob@example.com"}]}
            """);

        var result = new ScimRequestProcessor().Replace(ScimResourceSchema.Group, current, body);

        Assert.That(ScimGroupMapper.ParseMemberIds(result.MembersAdded), Is.EqualTo(new[] { bob }));
        Assert.That(ScimGroupMapper.ParseMemberIds(result.MembersRemoved), Is.EqualTo(new[] { alice }));
        Assert.That(ScimGroupMapper.FromScim(ScimGroup.FromJson(result.Resource)).DisplayName, Is.EqualTo("Content editors"));
    }
}
