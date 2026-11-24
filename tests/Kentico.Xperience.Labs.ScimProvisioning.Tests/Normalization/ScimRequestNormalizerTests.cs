using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Normalization;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Normalization;

public class ScimRequestNormalizerTests
{
    private static ScimPatchRequest Request(string operations) => ScimPatchRequest.Parse(Fixture.Patch(operations));

    private static string Normalize(IScimRequestNormalizer normalizer, string operations, ScimResourceSchema? schema = null) =>
        normalizer.Normalize(Request(operations), schema ?? ScimResourceSchema.User).ToJson()["Operations"]!.ToJsonString();

    private static string Operations(string operations) => Request(operations).ToJson()["Operations"]!.ToJsonString();

    [Test]
    public void OperationName_Lowercases_Known_Names() =>
        Assert.That(
            Normalize(new OperationNameNormalizer(), """[{"op":"Add","path":"externalId","value":"x"},{"op":"REPLACE","path":"active","value":true},{"op":"Remove","path":"externalId"},{"op":"Bogus"}]"""),
            Is.EqualTo(Operations("""[{"op":"add","path":"externalId","value":"x"},{"op":"replace","path":"active","value":true},{"op":"remove","path":"externalId"},{"op":"Bogus"}]""")));

    [TestCase("\"False\"", "false")]
    [TestCase("\"false\"", "false")]
    [TestCase("\"True\"", "true")]
    [TestCase("\"TRUE\"", "true")]
    [TestCase("false", "false")]
    [TestCase("\"maybe\"", "\"maybe\"")]
    public void BooleanString_Converts_Path_Value(string value, string expected) =>
        Assert.That(
            Normalize(new BooleanStringNormalizer(), $$$"""[{"op":"replace","path":"active","value":{{{value}}}}]"""),
            Is.EqualTo(Operations($$$"""[{"op":"replace","path":"active","value":{{{expected}}}}]""")));

    [Test]
    public void BooleanString_Converts_Pathless_And_Nested_Values() =>
        Assert.That(
            Normalize(new BooleanStringNormalizer(), """[{"op":"replace","value":{"active":"False","userName":"True","emails":[{"value":"a@example.com","primary":"True"}]}},{"op":"add","path":"emails[type eq \"work\"].primary","value":"true"}]"""),
            Is.EqualTo(Operations("""[{"op":"replace","value":{"active":false,"userName":"True","emails":[{"value":"a@example.com","primary":true}]}},{"op":"add","path":"emails[type eq \"work\"].primary","value":true}]""")));

    [Test]
    public void DottedAttributeName_Splits_Path_Keys_Into_Operations() =>
        Assert.That(
            Normalize(new DottedAttributeNameNormalizer(), """[{"op":"Add","value":{"name.givenName":"Barbara","active":true,"emails[type eq \"work\"].value":"b@example.com","urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:employeeNumber":"7"}}]"""),
            Is.EqualTo(Operations("""
                [{"op":"Add","value":{"active":true}},
                 {"op":"Add","path":"name.givenName","value":"Barbara"},
                 {"op":"Add","path":"emails[type eq \"work\"].value","value":"b@example.com"},
                 {"op":"Add","path":"urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:employeeNumber","value":"7"}]
                """)));

    [Test]
    public void DottedAttributeName_Keeps_Schema_Urn_Objects() =>
        Assert.That(
            Normalize(new DottedAttributeNameNormalizer(), """[{"op":"add","value":{"urn:ietf:params:scim:schemas:core:2.0:User":{"active":true}}}]"""),
            Is.EqualTo(Operations("""[{"op":"add","value":{"urn:ietf:params:scim:schemas:core:2.0:User":{"active":true}}}]""")));

    [Test]
    public void MemberRemovalValue_Becomes_Filtered_Removals() =>
        Assert.That(
            Normalize(new MemberRemovalValueNormalizer(), $$$"""[{"op":"Remove","path":"members","value":[{"value":"{{{Fixture.JohnId}}}"},{"value":"has \"quote\""},{"display":"no value"}]}]""", ScimResourceSchema.Group),
            Is.EqualTo(Operations($$$"""[{"op":"remove","path":"members[value eq \"{{{Fixture.JohnId}}}\"]"},{"op":"remove","path":"members[value eq \"has \\\"quote\\\"\"]"}]""")));

    [Test]
    public void MemberRemovalValue_Empty_List_Removes_Nothing() =>
        Assert.That(
            Normalize(new MemberRemovalValueNormalizer(), """[{"op":"remove","path":"members","value":[]}]""", ScimResourceSchema.Group),
            Is.EqualTo("[]"));

    [Test]
    public void MemberRemovalValue_Leaves_Spec_Removals_Alone()
    {
        const string operations = """[{"op":"remove","path":"members"},{"op":"remove","path":"members[value eq \"x\"]"},{"op":"add","path":"members","value":[{"value":"x"}]}]""";

        Assert.That(Normalize(new MemberRemovalValueNormalizer(), operations, ScimResourceSchema.Group), Is.EqualTo(Operations(operations)));
    }

    [Test]
    public void UnsupportedAttribute_Drops_Unknown_Paths_And_Keys() =>
        Assert.That(
            Normalize(new UnsupportedAttributeNormalizer(), """
                [{"op":"add","path":"title","value":"Editor"},
                 {"op":"add","path":"urn:ietf:params:scim:schemas:extension:enterprise:2.0:User:department","value":"x"},
                 {"op":"add","path":"urn:ietf:params:scim:schemas:extension:enterprise:2.0:User","value":{"department":"x"}},
                 {"op":"replace","path":"phoneNumbers[type eq \"work\"].value","value":"1"},
                 {"op":"replace","path":"name.middleName","value":"Q"},
                 {"op":"replace","path":"password","value":"secret"},
                 {"op":"replace","path":"name.givenName","value":"Barbara"},
                 {"op":"add","value":{"nickName":"Babs","active":true,"urn:ietf:params:scim:schemas:extension:enterprise:2.0:User":{"department":"x"}}},
                 {"op":"add","value":{"nickName":"Babs"}},
                 {"op":"remove","path":"bad[path"}]
                """),
            Is.EqualTo(Operations("""[{"op":"replace","path":"name.givenName","value":"Barbara"},{"op":"add","value":{"active":true}},{"op":"remove","path":"bad[path"}]""")));

    [Test]
    public void UserDisplayName_Drops_User_DisplayName_Paths_Only()
    {
        const string operations = """[{"op":"replace","path":"displayName","value":"x"},{"op":"replace","path":"active","value":false}]""";

        Assert.That(Normalize(new UserDisplayNameNormalizer(), operations), Is.EqualTo(Operations("""[{"op":"replace","path":"active","value":false}]""")));
        Assert.That(Normalize(new UserDisplayNameNormalizer(), operations, ScimResourceSchema.Group), Is.EqualTo(Operations(operations)));
    }

    private static readonly object[] specCorrectRequests =
    [
        new object[] { "Group", """[{"op":"add","path":"members","value":[{"value":"a"}]}]""" },
        new object[] { "Group", """[{"op":"remove","path":"members[value eq \"a\"]"}]""" },
        new object[] { "Group", """[{"op":"replace","value":{"displayName":"x"}}]""" },
        new object[] { "User", """[{"op":"replace","path":"active","value":false}]""" },
        new object[] { "User", """[{"op":"replace","value":{"active":false,"name":{"givenName":"x"}}}]""" },
        new object[] { "User", """[{"op":"add","path":"emails[type eq \"work\"].value","value":"a@example.com"}]""" },
    ];

    [TestCaseSource(nameof(specCorrectRequests))]
    public void Default_Composite_Leaves_Spec_Correct_Requests_Unchanged(string resourceType, string operations)
    {
        var normalizer = CompositeScimRequestNormalizer.CreateDefault();
        var schema = resourceType == "User" ? ScimResourceSchema.User : ScimResourceSchema.Group;

        Assert.That(Normalize(normalizer, operations, schema), Is.EqualTo(Operations(operations)));
    }

    [Test]
    public void Default_Composite_Is_Idempotent()
    {
        var normalizer = CompositeScimRequestNormalizer.CreateDefault();
        var request = ScimPatchRequest.Parse(Fixture.Load("Entra/user-patch-pathless.json"));

        var once = normalizer.Normalize(request, ScimResourceSchema.User);
        var twice = normalizer.Normalize(once, ScimResourceSchema.User);

        Assert.That(twice.ToJson().ToJsonString(), Is.EqualTo(once.ToJson().ToJsonString()));
        Assert.That(once.ToJson()["Operations"]!.ToJsonString(), Is.EqualTo(Operations("""
            [{"op":"add","value":{"active":true}},
             {"op":"add","path":"name.givenName","value":"Barbara"},
             {"op":"add","path":"name.familyName","value":"Jensen-Smith"}]
            """)));
    }

    [Test]
    public void Default_Composite_Order()
    {
        var names = CompositeScimRequestNormalizer.CreateDefault().Normalizers.Select(n => n.GetType().Name);

        Assert.That(names, Is.EqualTo(new[]
        {
            nameof(OperationNameNormalizer),
            nameof(MemberRemovalValueNormalizer),
            nameof(DottedAttributeNameNormalizer),
            nameof(UnsupportedAttributeNormalizer),
            nameof(UserDisplayNameNormalizer),
            nameof(BooleanStringNormalizer),
        }));
    }

    [Test]
    public void PatchRequest_Parse_Validates_Envelope()
    {
        AssertSyntax("""{"Operations":[{"op":"add","value":{}}]}""");
        AssertSyntax("""{"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"]}""");
        AssertSyntax("""{"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":[]}""");
        AssertSyntax("""{"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":["add"]}""");
        AssertSyntax("""{"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":[{"path":"active"}]}""");

        static void AssertSyntax(string json)
        {
            var ex = Assert.Throws<ScimException>(() => ScimPatchRequest.Parse(Fixture.Json(json)));
            Assert.That(ex!.ScimType, Is.EqualTo(ScimErrorTypes.InvalidSyntax), json);
        }
    }

    [Test]
    public void PatchRequest_Parse_Accepts_Any_Case_Member_Names()
    {
        var request = ScimPatchRequest.Parse(Fixture.Json("""{"SCHEMAS":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"operations":[{"OP":"add","Path":" active ","VALUE":true}]}"""));

        var operation = request.Operations.Single();
        Assert.That(operation.Op, Is.EqualTo("add"));
        Assert.That(operation.Path, Is.EqualTo("active"));
        Assert.That(operation.Value, Is.InstanceOf<JsonValue>());
    }
}
