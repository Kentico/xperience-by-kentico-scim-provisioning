#nullable enable

using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace MockIdp;

/// <summary>
/// Okta custom app (App Integration Wizard), SCIM 2.0, "HTTP Header" auth:
/// <list type="bullet">
/// <item>Lookup: <c>GET /Users?filter=userName eq "x"&amp;startIndex=1&amp;count=100</c>.</item>
/// <item>Create: <c>POST /Users</c> with <c>password</c>, <c>externalId</c>, <c>locale</c>, empty <c>groups</c>.</item>
/// <item>Every user change (profile, deactivate, reactivate): <c>GET /Users/{id}</c>, then <c>PUT</c> of that
/// response with the changes applied. Never sends DELETE for users.</item>
/// <item>Groups: <c>POST /Groups</c>, then <c>PUT /Groups/{id}</c> with the full member list for every change.</item>
/// </list>
/// </summary>
public sealed class OktaProfile(ScimClient client, MockIdpConfig config, DirectoryState directory) : ScimProfile(client, config, directory)
{
    public override async Task ProvisionUserAsync(IdpUser user)
    {
        if (user.ScimId is null)
        {
            var lookup = await SendAsync(HttpMethod.Get, "/Users", null,
                ("filter", FilterEq("userName", user.UserName)), ("startIndex", "1"), ("count", "100"));
            if (!lookup.Succeeded)
            {
                return;
            }

            if (IdOf(FirstResource(lookup)) is { } existingId)
            {
                // Okta links the existing account, then pushes its profile
                user.ScimId = existingId;
            }
            else
            {
                var created = await SendAsync(HttpMethod.Post, "/Users", CreateBody(user));
                if (created.Succeeded)
                {
                    user.ScimId = IdOf(created.ResponseBody);
                }
                return;
            }
        }

        await PutFromGetAsync(user);
    }

    public override async Task UpdateUserAsync(IdpUser user, ScimUserState before)
    {
        if (user.ScimId is not null && before != ScimUserState.From(user))
        {
            await PutFromGetAsync(user);
        }
    }

    public override async Task DeleteUserAsync(IdpUser user)
    {
        // Okta never deletes app users: deleting (or deactivating) the Okta user deactivates the app user
        if (user.ScimId is not null && ScimUserState.From(user).Active)
        {
            user.Active = false;
            await PutFromGetAsync(user);
        }
    }

    public override async Task PushGroupAsync(IdpGroup group)
    {
        if (group.ScimId is null)
        {
            var lookup = await SendAsync(HttpMethod.Get, "/Groups", null,
                ("filter", FilterEq("displayName", group.DisplayName)), ("startIndex", "1"), ("count", "100"));
            if (!lookup.Succeeded)
            {
                return;
            }

            if (IdOf(FirstResource(lookup)) is { } existingId)
            {
                group.ScimId = existingId;
            }
            else
            {
                var created = await SendAsync(HttpMethod.Post, "/Groups", new JsonObject
                {
                    ["schemas"] = new JsonArray(GroupSchema),
                    ["displayName"] = group.DisplayName,
                    ["members"] = MembersArray(group),
                });
                if (created.Succeeded)
                {
                    group.ScimId = IdOf(created.ResponseBody);
                }
                return;
            }
        }

        await PutGroupAsync(group);
    }

    public override async Task UpdateGroupAsync(IdpGroup group, bool renamed, IReadOnlyList<string> added, IReadOnlyList<string> removed)
    {
        if (group.ScimId is not null && (renamed || added.Count > 0 || removed.Count > 0))
        {
            await PutGroupAsync(group);
        }
    }

    private async Task PutGroupAsync(IdpGroup group) =>
        await SendAsync(HttpMethod.Put, $"/Groups/{Escape(group.ScimId!)}", new JsonObject
        {
            ["schemas"] = new JsonArray(GroupSchema),
            ["id"] = group.ScimId,
            ["displayName"] = group.DisplayName,
            ["members"] = MembersArray(group),
        });

    private JsonArray MembersArray(IdpGroup group) =>
        new(ProvisionedMembers(group)
            .Select(u => (JsonNode)new JsonObject { ["value"] = u.ScimId, ["display"] = u.UserName })
            .ToArray());

    /// <summary>Okta's PUT: the service provider's own GET response with Okta's values applied.</summary>
    private async Task PutFromGetAsync(IdpUser user)
    {
        var path = $"/Users/{Escape(user.ScimId!)}";
        var read = await SendAsync(HttpMethod.Get, path, null);
        if (!read.Succeeded || read.ResponseBody?.DeepClone() is not JsonObject resource)
        {
            return;
        }

        var state = ScimUserState.From(user);
        resource["userName"] = state.UserName;
        if (resource["name"] is not JsonObject name)
        {
            resource["name"] = name = new JsonObject();
        }
        name["givenName"] = state.GivenName;
        name["familyName"] = state.FamilyName;
        resource["displayName"] = state.DisplayName;
        SetWorkEmail(resource, state.Email);
        resource["active"] = state.Active;

        await SendAsync(HttpMethod.Put, path, resource);
    }

    private static void SetWorkEmail(JsonObject resource, string? email)
    {
        if (resource["emails"] is not JsonArray emails)
        {
            resource["emails"] = emails = new JsonArray();
        }
        var primary = emails.OfType<JsonObject>().FirstOrDefault(e => e["primary"] is JsonValue p && p.TryGetValue<bool>(out var isPrimary) && isPrimary)
            ?? emails.OfType<JsonObject>().FirstOrDefault();
        if (primary is not null)
        {
            primary["value"] = email;
        }
        else if (email is not null)
        {
            emails.Add(WorkEmail(email));
        }
    }

    private static JsonObject WorkEmail(string email) => new() { ["primary"] = true, ["value"] = email, ["type"] = "work" };

    private static JsonObject CreateBody(IdpUser user)
    {
        var state = ScimUserState.From(user);
        var body = new JsonObject
        {
            ["schemas"] = new JsonArray(UserSchema),
            ["userName"] = state.UserName,
            ["name"] = new JsonObject { ["givenName"] = state.GivenName, ["familyName"] = state.FamilyName },
            ["emails"] = state.Email is null ? new JsonArray() : new JsonArray(WorkEmail(state.Email)),
            ["displayName"] = state.DisplayName,
            ["locale"] = "en-US",
            ["externalId"] = user.Id,
            ["groups"] = new JsonArray(),
            // Okta sends a generated password even when password sync is off; the service provider ignores it
            ["password"] = RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz0123456789", 8),
            ["active"] = state.Active,
        };
        return body;
    }
}
