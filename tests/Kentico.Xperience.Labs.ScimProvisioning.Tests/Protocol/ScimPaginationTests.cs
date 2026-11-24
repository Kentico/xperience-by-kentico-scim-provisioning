using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Protocol;

public class ScimPaginationTests
{
    [TestCase(null, null, 1, 100)]
    [TestCase(0, 10, 1, 10)]
    [TestCase(-5, 10, 1, 10)]
    [TestCase(11, -1, 11, 0)]
    [TestCase(1, 0, 1, 0)]
    [TestCase(1, 500, 1, 100)]
    public void Create_Applies_Rfc_Rules(int? startIndex, int? count, int expectedStart, int expectedCount)
    {
        var page = ScimPagination.Create(startIndex, count);

        Assert.That(page, Is.EqualTo(new ScimPagination(expectedStart, expectedCount)));
        Assert.That(page.Skip, Is.EqualTo(expectedStart - 1));
    }

    [TestCase(null, null, 1, 100)]
    [TestCase("", " ", 1, 100)]
    [TestCase("21", "20", 21, 20)]
    [TestCase("-3", "-3", 1, 0)]
    [TestCase("99999999999", "99999999999", int.MaxValue, 100)]
    public void Parse_Query_Values(string? startIndex, string? count, int expectedStart, int expectedCount) =>
        Assert.That(ScimPagination.Parse(startIndex, count), Is.EqualTo(new ScimPagination(expectedStart, expectedCount)));

    [TestCase("abc", null)]
    [TestCase(null, "1.5")]
    public void Parse_Rejects_Non_Integers(string? startIndex, string? count)
    {
        var ex = Assert.Throws<ScimException>(() => ScimPagination.Parse(startIndex, count));

        Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidValue));
    }

    [Test]
    public void ListResponse_Shape()
    {
        var page = ScimPagination.Create(3, 2);
        var json = ScimListResponse.Create([Fixture.User().ToJson()], 10, page);

        Assert.That(json["schemas"]![0]!.GetValue<string>(), Is.EqualTo(ScimSchemaUris.ListResponse));
        Assert.That(json["totalResults"]!.GetValue<int>(), Is.EqualTo(10));
        Assert.That(json["startIndex"]!.GetValue<int>(), Is.EqualTo(3));
        Assert.That(json["itemsPerPage"]!.GetValue<int>(), Is.EqualTo(1));
        Assert.That(json.ToJsonString(), Does.Contain("\"Resources\":["));
    }

    [Test]
    public void ListResponse_Writes_Empty_Resources()
    {
        var json = ScimListResponse.Create([], 0, ScimPagination.Create(null, null));

        Assert.That(json.ToJsonString(), Is.EqualTo("""{"schemas":["urn:ietf:params:scim:api:messages:2.0:ListResponse"],"totalResults":0,"startIndex":1,"itemsPerPage":0,"Resources":[]}"""));
    }
}
