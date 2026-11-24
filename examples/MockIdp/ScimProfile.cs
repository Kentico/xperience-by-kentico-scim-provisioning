#nullable enable

using System.Text.Json.Nodes;

namespace MockIdp;

/// <summary>The SCIM attributes the IdP manages for a user, as the service provider should see them.</summary>
public sealed record ScimUserState(string UserName, string? GivenName, string? FamilyName, string? Email, string? DisplayName, bool Active)
{
    /// <summary>Assigned and active in the IdP means active at the service provider.</summary>
    public static ScimUserState From(IdpUser user) =>
        new(user.UserName, NullIfEmpty(user.GivenName), NullIfEmpty(user.FamilyName), NullIfEmpty(user.Email), NullIfEmpty(user.DisplayName), user.Assigned && user.Active);

    public static ScimUserState FromResource(JsonObject resource) => new(
        resource["userName"]?.GetValue<string>() ?? "",
        Text(resource["name"]?["givenName"]),
        Text(resource["name"]?["familyName"]),
        WorkEmail(resource["emails"] as JsonArray),
        Text(resource["displayName"]),
        resource["active"] is JsonValue active && (active.TryGetValue<bool>(out var b) ? b : string.Equals(active.ToString(), "true", StringComparison.OrdinalIgnoreCase)));

    private static string? WorkEmail(JsonArray? emails) =>
        Text(emails?.OfType<JsonObject>().FirstOrDefault(e => Text(e["type"]) == "work" || (e["primary"] is JsonValue p && p.TryGetValue<bool>(out var primary) && primary))?["value"]);

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? NullIfEmpty(s) : null;

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}

/// <summary>
/// One vendor's way of pushing directory changes over SCIM. A new instance per control API action;
/// it collects the exchanges that action caused. Methods stop at the first failed exchange.
/// </summary>
public abstract class ScimProfile(ScimClient client, MockIdpConfig config, DirectoryState directory)
{
    protected const string UserSchema = "urn:ietf:params:scim:schemas:core:2.0:User";
    protected const string GroupSchema = "urn:ietf:params:scim:schemas:core:2.0:Group";
    protected const string PatchOpSchema = "urn:ietf:params:scim:api:messages:2.0:PatchOp";

    private readonly List<ScimExchange> exchanges = [];

    public IReadOnlyList<ScimExchange> Exchanges => exchanges;

    protected MockIdpConfig Config => config;

    public static ScimProfile Create(ScimClient client, DirectoryState directory) =>
        directory.Config.Profile == Profiles.Entra
            ? new EntraProfile(client, directory.Config, directory)
            : new OktaProfile(client, directory.Config, directory);

    /// <summary>Assignment, or a sync cycle: find by userName, then create, or link and bring up to date.</summary>
    public abstract Task ProvisionUserAsync(IdpUser user);

    /// <summary>Profile or activation change of a provisioned user. <paramref name="before"/> is what was sent last.</summary>
    public abstract Task UpdateUserAsync(IdpUser user, ScimUserState before);

    /// <summary>User deleted in the IdP.</summary>
    public abstract Task DeleteUserAsync(IdpUser user);

    /// <summary>Push (or re-push in a sync cycle): find by displayName, then create, or link and send members.</summary>
    public abstract Task PushGroupAsync(IdpGroup group);

    /// <summary>Rename and/or membership change of a pushed group. Members are SCIM user ids.</summary>
    public abstract Task UpdateGroupAsync(IdpGroup group, bool renamed, IReadOnlyList<string> added, IReadOnlyList<string> removed);

    public async Task DeleteGroupAsync(IdpGroup group)
    {
        if (group.ScimId is not null)
        {
            await SendAsync(HttpMethod.Delete, $"/Groups/{Escape(group.ScimId)}", null);
        }
    }

    protected async Task<ScimExchange> SendAsync(HttpMethod method, string path, JsonNode? body, params (string Name, string Value)[] query)
    {
        var exchange = await client.SendAsync(config, method, path, body, query);
        exchanges.Add(exchange);
        return exchange;
    }

    /// <summary>SCIM ids of the group's members that are provisioned (assigned, with a SCIM id).</summary>
    protected IEnumerable<IdpUser> ProvisionedMembers(IdpGroup group) =>
        group.Members.Select(directory.FindUser).OfType<IdpUser>().Where(u => u.Assigned && u.ScimId is not null);

    protected static string Escape(string id) => Uri.EscapeDataString(id);

    protected static string FilterEq(string attribute, string value) =>
        $"{attribute} eq \"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    /// <summary>The first resource of a ListResponse, or null when there is none.</summary>
    protected static JsonObject? FirstResource(ScimExchange exchange) =>
        exchange.ResponseBody?["Resources"] is JsonArray { Count: > 0 } resources ? resources[0] as JsonObject : null;

    protected static string? IdOf(JsonNode? resource) =>
        resource?["id"] is JsonValue id ? id.ToString() : null;

    protected static JsonObject PatchBody(IEnumerable<JsonObject> operations) => new()
    {
        ["schemas"] = new JsonArray(PatchOpSchema),
        ["Operations"] = new JsonArray(operations.Cast<JsonNode>().ToArray()),
    };
}
