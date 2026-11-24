using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimFilterEvaluatorTests
{
    private static bool Matches(string filter) =>
        ScimFilterEvaluator.Matches(ScimFilterParser.Parse(filter), Fixture.User().ToJson(), ScimResourceSchema.User);

    [TestCase("userName eq \"john.doe@example.com\"", true)]
    [TestCase("USERNAME eq \"JOHN.DOE@EXAMPLE.COM\"", true)]
    [TestCase("userName eq \"jane@example.com\"", false)]
    [TestCase("externalId eq \"00ujl29u0le5T6Aj10h7\"", true)]
    [TestCase("externalId eq \"00UJL29U0LE5T6AJ10H7\"", false)]
    [TestCase("id eq \"23A35C27-23D3-4C03-B4C5-6443C09E7173\"", false)]
    [TestCase("name.givenName eq \"john\"", true)]
    [TestCase("emails.value eq \"JOHN.DOE@example.com\"", true)]
    [TestCase("emails eq \"john.doe@example.com\"", true)]
    [TestCase("emails[type eq \"work\" and primary eq true]", true)]
    [TestCase("emails[type eq \"home\"]", false)]
    [TestCase("active eq true", true)]
    [TestCase("active eq false", false)]
    [TestCase("userName eq \"john.doe@example.com\" and active eq true", true)]
    [TestCase("userName eq \"john.doe@example.com\" and active eq false", false)]
    [TestCase("name.formatted eq null", true)]
    [TestCase("userName eq null", false)]
    [TestCase("urn:ietf:params:scim:schemas:core:2.0:User:userName eq \"john.doe@example.com\"", true)]
    [TestCase("urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:department eq \"x\"", false)]
    public void Matches_User(string filter, bool expected) => Assert.That(Matches(filter), Is.EqualTo(expected));

    [Test]
    public void MatchesValue_Members_Value_Filter()
    {
        var group = Fixture.Group().ToJson();
        var members = group["members"]!.AsArray();
        var filter = ScimFilterParser.ParsePatchPath($"members[value eq \"{Fixture.JaneId}\"]").ValueFilter!;
        var attribute = ScimResourceSchema.Group.FindAttribute("members")!;

        Assert.That(members.Select(m => ScimFilterEvaluator.MatchesValue(filter, m!.AsObject(), attribute)), Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void ToEqualityTerms_Canonicalizes_Attribute_Names()
    {
        var terms = ScimFilterTranslator.ParseEqualityTerms("USERNAME eq \"a\" and emails eq \"b\" and Emails[Type eq \"work\"]", ScimResourceSchema.User);

        Assert.That(terms.Select(t => t.AttributePath), Is.EqualTo(new[] { "userName", "emails.value", "emails.type" }));
        Assert.That(terms[0].Value.StringValue, Is.EqualTo("a"));
        Assert.That(terms[0].CaseExact, Is.False);
    }

    [Test]
    public void ToEqualityTerms_ExternalId_Is_Case_Exact()
    {
        var terms = ScimFilterTranslator.ParseEqualityTerms("externalId eq \"x\"", ScimResourceSchema.User);

        Assert.That(terms.Single(), Is.EqualTo(new ScimEqualityTerm("externalId", ScimFilterValue.FromString("x"), true)));
    }

    [Test]
    public void ToEqualityTerms_Group_DisplayName()
    {
        var terms = ScimFilterTranslator.ParseEqualityTerms("displayName eq \"Content Editors\"", ScimResourceSchema.Group);

        Assert.That(terms.Single().AttributePath, Is.EqualTo("displayName"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void ToEqualityTerms_Empty_Filter(string? filter) =>
        Assert.That(ScimFilterTranslator.ParseEqualityTerms(filter, ScimResourceSchema.User), Is.Empty);

    [TestCase("title eq \"x\"")]
    [TestCase("name eq \"x\"")]
    [TestCase("name.middleName eq \"x\"")]
    [TestCase("urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:department eq \"x\"")]
    [TestCase("userName[value eq \"x\"]")]
    public void ToEqualityTerms_Unknown_Attributes_Fail_With_InvalidFilter(string filter)
    {
        var ex = Assert.Throws<ScimException>(() => ScimFilterTranslator.ParseEqualityTerms(filter, ScimResourceSchema.User));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }
}
