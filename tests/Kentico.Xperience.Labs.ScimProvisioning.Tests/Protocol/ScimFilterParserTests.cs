using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimFilterParserTests
{
    [Test]
    public void Parse_Equality_On_UserName()
    {
        var filter = ScimFilterParser.Parse("userName eq \"bjensen\"");

        Assert.That(filter, Is.EqualTo(new ScimEqualityFilter(new ScimAttributePath(null, "userName", null), ScimFilterValue.FromString("bjensen"))));
    }

    [Test]
    public void Parse_Operators_And_Keywords_Case_Insensitively()
    {
        var filter = ScimFilterParser.Parse("userName EQ \"a\" AND active Eq TRUE");

        Assert.That(filter, Is.TypeOf<ScimAndFilter>());
        var and = (ScimAndFilter)filter;
        Assert.That(((ScimEqualityFilter)and.Right).Value, Is.EqualTo(ScimFilterValue.FromBoolean(true)));
    }

    [Test]
    public void Parse_Sub_Attribute_Path()
    {
        var filter = (ScimEqualityFilter)ScimFilterParser.Parse("name.familyName eq \"O'Malley\"");

        Assert.That(filter.Path, Is.EqualTo(new ScimAttributePath(null, "name", "familyName")));
        Assert.That(filter.Value.StringValue, Is.EqualTo("O'Malley"));
    }

    [Test]
    public void Parse_Urn_Prefixed_Path()
    {
        var filter = (ScimEqualityFilter)ScimFilterParser.Parse("urn:ietf:params:scim:schemas:core:2.0:User:userName eq \"bjensen\"");

        Assert.That(filter.Path, Is.EqualTo(new ScimAttributePath(ScimSchemaUris.User, "userName", null)));
    }

    [Test]
    public void Parse_Urn_Prefixed_Sub_Attribute_Path()
    {
        var filter = (ScimEqualityFilter)ScimFilterParser.Parse("urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:manager.value eq \"26118915-6090-4610-87e4-49d8ca9f808d\"");

        Assert.That(filter.Path, Is.EqualTo(new ScimAttributePath(ScimSchemaUris.EnterpriseUser, "manager", "value")));
    }

    [Test]
    public void Parse_Value_Path()
    {
        var filter = ScimFilterParser.Parse("emails[type eq \"work\" and value eq \"bjensen@example.com\"]");

        Assert.That(filter, Is.TypeOf<ScimValuePathFilter>());
        var valuePath = (ScimValuePathFilter)filter;
        Assert.That(valuePath.Path.Name, Is.EqualTo("emails"));
        Assert.That(valuePath.Filter, Is.TypeOf<ScimAndFilter>());
    }

    [Test]
    public void Parse_Accepts_Up_To_Max_And_Operators()
    {
        string text = string.Join(" and ", Enumerable.Repeat("userName eq \"a\"", ScimFilterParser.MaxAndOperators + 1));

        Assert.That(ScimFilterParser.Parse(text), Is.TypeOf<ScimAndFilter>());
    }

    [Test]
    public void Parse_Too_Many_And_Operators_Fails_With_InvalidFilter()
    {
        string text = string.Join(" and ", Enumerable.Repeat("userName eq \"a\"", ScimFilterParser.MaxAndOperators + 2));

        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.Parse(text));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }

    [Test]
    public void Parse_And_Operators_Count_Across_Value_Paths()
    {
        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.Parse(
            "emails[type eq \"a\" and value eq \"b\"] and emails[type eq \"c\" and value eq \"d\"] and userName eq \"e\""));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }

    [Test]
    public void Parse_Too_Long_Fails_With_InvalidFilter()
    {
        string text = $"userName eq \"{new string('a', ScimFilterParser.MaxLength)}\"";

        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.Parse(text));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }

    [Test]
    public void ParsePatchPath_Too_Long_Fails_With_InvalidPath()
    {
        string text = $"members[value eq \"{new string('a', ScimFilterParser.MaxLength)}\"]";

        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.ParsePatchPath(text));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidPath));
    }

    [Test]
    public void ParsePatchPath_Deep_Nesting_Fails_Without_Recursion()
    {
        string text = $"members[{new string('(', 400)}value eq \"x\"{new string(')', 400)}]";

        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.ParsePatchPath(text));

        Assert.That(ex!.StatusCode, Is.EqualTo(400));
    }

    [TestCase("userName eq \"a \\\"quoted\\\" name\"", "a \"quoted\" name")]
    [TestCase("userName eq \"back\\\\slash\"", "back\\slash")]
    [TestCase("userName eq \"caf\\u00e9\"", "café")]
    [TestCase("userName eq \"tab\\there\"", "tab\there")]
    [TestCase("userName eq \"has spaces and ] [ ( ) chars\"", "has spaces and ] [ ( ) chars")]
    public void Parse_String_Escapes(string text, string expected)
    {
        var filter = (ScimEqualityFilter)ScimFilterParser.Parse(text);

        Assert.That(filter.Value.StringValue, Is.EqualTo(expected));
    }

    [TestCase("active eq false", "Boolean")]
    [TestCase("externalId eq null", "Null")]
    [TestCase("meta.version eq 12.5", "Number")]
    public void Parse_Value_Kinds(string text, string kind)
    {
        var filter = (ScimEqualityFilter)ScimFilterParser.Parse(text);

        Assert.That(filter.Value.Kind.ToString(), Is.EqualTo(kind));
    }

    [TestCase("title pr")]
    [TestCase("userName ne \"a\"")]
    [TestCase("userName co \"a\"")]
    [TestCase("userName sw \"J\"")]
    [TestCase("userName ew \"n\"")]
    [TestCase("meta.lastModified gt \"2011-05-13T04:42:34Z\"")]
    [TestCase("meta.lastModified ge \"2011-05-13T04:42:34Z\"")]
    [TestCase("meta.lastModified lt \"2011-05-13T04:42:34Z\"")]
    [TestCase("meta.lastModified le \"2011-05-13T04:42:34Z\"")]
    [TestCase("userName eq \"a\" or userName eq \"b\"")]
    [TestCase("not (userName eq \"a\")")]
    [TestCase("emails[type eq \"work\" or type eq \"home\"]")]
    [TestCase("(userName eq \"a\") and (externalId eq \"b\")")]
    [TestCase("userName eq \"a\" and (externalId eq \"b\")")]
    [TestCase("emails[(type eq \"work\")]")]
    public void Parse_Unsupported_Operators_Fail_With_InvalidFilter(string text)
    {
        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.Parse(text));

        Assert.That(ex!.StatusCode, Is.EqualTo(400));
        Assert.That(ex.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }

    [TestCase("")]
    [TestCase("userName")]
    [TestCase("userName eq")]
    [TestCase("userName eq \"unterminated")]
    [TestCase("userName xx \"a\"")]
    [TestCase("userName eq \"a\" and")]
    [TestCase("(userName eq \"a\"")]
    [TestCase("userName eq \"a\")")]
    [TestCase("emails[type eq \"work\"")]
    [TestCase("emails[value[x eq \"y\"]]")]
    [TestCase("a.b.c eq \"x\"")]
    [TestCase("1abc eq \"x\"")]
    [TestCase("userName eq bare")]
    public void Parse_Invalid_Syntax_Fails_With_InvalidFilter(string text)
    {
        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.Parse(text));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }

    [Test]
    public void ParsePatchPath_Simple()
    {
        var path = ScimFilterParser.ParsePatchPath("active");

        Assert.That(path.AttributeName, Is.EqualTo("active"));
        Assert.That(path.ValueFilter, Is.Null);
        Assert.That(path.SubAttributeName, Is.Null);
    }

    [Test]
    public void ParsePatchPath_Sub_Attribute()
    {
        var path = ScimFilterParser.ParsePatchPath("name.familyName");

        Assert.That(path.AttributeName, Is.EqualTo("name"));
        Assert.That(path.SubAttributeName, Is.EqualTo("familyName"));
    }

    [Test]
    public void ParsePatchPath_Value_Filter()
    {
        var path = ScimFilterParser.ParsePatchPath("members[value eq \"2819c223-7f76-453a-919d-413861904646\"]");

        Assert.That(path.AttributeName, Is.EqualTo("members"));
        Assert.That(path.ValueFilter, Is.EqualTo(new ScimEqualityFilter(new ScimAttributePath(null, "value", null), ScimFilterValue.FromString("2819c223-7f76-453a-919d-413861904646"))));
    }

    [Test]
    public void ParsePatchPath_Value_Filter_With_Sub_Attribute()
    {
        var path = ScimFilterParser.ParsePatchPath("emails[type eq \"work\"].value");

        Assert.That(path.AttributeName, Is.EqualTo("emails"));
        Assert.That(path.ValueFilter, Is.Not.Null);
        Assert.That(path.SubAttributeName, Is.EqualTo("value"));
        Assert.That(path.ToString(), Is.EqualTo("emails[type eq \"work\"].value"));
    }

    [Test]
    public void ParsePatchPath_Extension_Urn_Alone()
    {
        var path = ScimFilterParser.ParsePatchPath(ScimSchemaUris.EnterpriseUser);

        Assert.That(path.SchemaUrn, Is.EqualTo(ScimSchemaUris.EnterpriseUser));
        Assert.That(path.AttributeName, Is.Empty);
    }

    [TestCase("")]
    [TestCase("members[")]
    [TestCase("members]")]
    [TestCase("name.givenName[value eq \"x\"]")]
    [TestCase("emails[type eq \"work\"].1bad")]
    [TestCase("emails[type eq \"work\"] extra")]
    public void ParsePatchPath_Invalid_Fails_With_InvalidPath(string text)
    {
        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.ParsePatchPath(text));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidPath));
    }

    [Test]
    public void ParsePatchPath_Unsupported_Operator_In_Filter_Fails_With_InvalidFilter()
    {
        var ex = Assert.Throws<ScimException>(() => ScimFilterParser.ParsePatchPath("emails[value co \"@example.com\"]"));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidFilter));
    }
}
