using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

namespace Kentico.Xperience.Labs.ScimProvisioning.Tests.Fixtures;

/// <summary>
/// Loads captured-style IdP request bodies from <c>Fixtures/</c> and builds sample resources.
/// </summary>
internal static class Fixture
{
    public const string JohnId = "23a35c27-23d3-4c03-b4c5-6443c09e7173";
    public const string JaneId = "89bb1940-b905-4575-9e7f-6f887cfb368e";
    public const string SamId = "c0d9e4a1-5f1b-4f7c-9a55-2b8f8d1e6a3c";
    public const string GroupId = "abf4dd94-a4c0-4f67-89c9-76b03340cb9b";

    private static readonly Lazy<string> fixtureDirectory = new(FindFixtureDirectory);

    /// <summary>
    /// Reads <c>Fixtures/{relativePath}</c> as a JSON object.
    /// </summary>
    public static JsonObject Load(string relativePath) =>
        ScimJson.ParseObject(File.ReadAllText(Path.Combine(fixtureDirectory.Value, relativePath)));

    /// <summary>
    /// Parses inline JSON into a case-insensitive object.
    /// </summary>
    public static JsonObject Json(string json) => ScimJson.ParseObject(json);

    /// <summary>
    /// A managed user as slice 3 would build it from Xperience data.
    /// </summary>
    public static ScimUser User() => new()
    {
        Id = JohnId,
        ExternalId = "00ujl29u0le5T6Aj10h7",
        UserName = "john.doe@example.com",
        Name = new ScimName { GivenName = "John", FamilyName = "Doe" },
        DisplayName = "John Doe",
        Emails = [new ScimEmail { Value = "john.doe@example.com", Type = "work", Primary = true }],
        Active = true,
        Groups = [new ScimGroupReference { Value = GroupId, Display = "Content Editors", Ref = $"https://example.com/scim/v2/Groups/{GroupId}" }],
        Meta = new ScimMeta
        {
            ResourceType = "User",
            Created = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            LastModified = new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero),
            Location = $"https://example.com/scim/v2/Users/{JohnId}",
        },
    };

    /// <summary>
    /// A group with John and Jane as members.
    /// </summary>
    public static ScimGroup Group() => new()
    {
        Id = GroupId,
        DisplayName = "Content Editors",
        Members =
        [
            new ScimMember { Value = JohnId, Display = "john.doe@example.com" },
            new ScimMember { Value = JaneId, Display = "jane.roe@example.com" },
        ],
        Meta = new ScimMeta { ResourceType = "Group", Location = $"https://example.com/scim/v2/Groups/{GroupId}" },
    };

    /// <summary>
    /// A PatchOp body with the given operations (JSON array text).
    /// </summary>
    public static JsonObject Patch(string operationsJson) =>
        Json($$$"""{"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":{{{operationsJson}}}}""");

    private static string FindFixtureDirectory()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null)
        {
            if (directory.GetFiles("Kentico.Xperience.Labs.ScimProvisioning.Tests.csproj").Length > 0)
            {
                return Path.Combine(directory.FullName, "Fixtures");
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the test project directory with the Fixtures folder.");
    }
}
