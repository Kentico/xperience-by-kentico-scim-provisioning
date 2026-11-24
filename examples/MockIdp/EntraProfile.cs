#nullable enable

using System.Text.Json.Nodes;

namespace MockIdp;

/// <summary>
/// Microsoft Entra non-gallery enterprise app, "Secret Token" auth. Without <c>?aadOptscim062020</c>
/// (default) it sends its known PATCH deviations:
/// <list type="bullet">
/// <item>Capitalized op names (<c>Add</c>, <c>Replace</c>, <c>Remove</c>).</item>
/// <item>Pathless <c>value</c> objects with dotted attribute names (<c>name.givenName</c>).</item>
/// <item>Booleans as strings (<c>"active": "False"</c>).</item>
/// <item>Member removal with the members listed in <c>value</c> instead of a path filter.</item>
/// </list>
/// With the flag on, the same changes are sent spec-style. Lookups by filter (no paging), creates without
/// password, every change as PATCH, hard delete as DELETE, groups read with <c>excludedAttributes=members</c>.
/// </summary>
public sealed class EntraProfile(ScimClient client, MockIdpConfig config, DirectoryState directory) : ScimProfile(client, config, directory)
{
    private const string EnterpriseUserSchema = "urn:ietf:params:scim:schemas:extension:enterprise:2.0:User";
    private const string AdScimGroupSchema = "http://schemas.microsoft.com/2006/11/ResourceManagement/ADSCIM/2.0/Group";
    private const string WorkEmailPath = "emails[type eq \"work\"].value";

    private bool SpecCompliant => Config.AadOptscim062020;

    private string Op(string name) => SpecCompliant ? name.ToLowerInvariant() : name;

    private JsonNode Bool(bool value) => SpecCompliant ? JsonValue.Create(value) : JsonValue.Create(value ? "True" : "False")!;

    public override async Task ProvisionUserAsync(IdpUser user)
    {
        // Matching: Entra queries by its matching attribute (userName) and compares the result
        var lookup = await SendAsync(HttpMethod.Get, "/Users", null, ("filter", FilterEq("userName", user.UserName)));
        if (!lookup.Succeeded)
        {
            return;
        }

        if (FirstResource(lookup) is { } existing)
        {
            user.ScimId = IdOf(existing);
            await PatchUserAsync(user, ScimUserState.FromResource(existing));
            return;
        }

        var created = await SendAsync(HttpMethod.Post, "/Users", CreateBody(user));
        if (created.Succeeded)
        {
            user.ScimId = IdOf(created.ResponseBody);
        }
    }

    public override Task UpdateUserAsync(IdpUser user, ScimUserState before) => PatchUserAsync(user, before);

    public override async Task DeleteUserAsync(IdpUser user)
    {
        // Sent once the user is hard-deleted in Entra (soft delete / unassignment only deactivates)
        if (user.ScimId is not null)
        {
            await SendAsync(HttpMethod.Delete, $"/Users/{Escape(user.ScimId)}", null);
        }
    }

    public override async Task PushGroupAsync(IdpGroup group)
    {
        var lookup = await SendAsync(HttpMethod.Get, "/Groups", null,
            ("excludedAttributes", "members"), ("filter", FilterEq("displayName", group.DisplayName)));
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
            // Entra creates the group empty, then adds members with PATCH
            var created = await SendAsync(HttpMethod.Post, "/Groups", new JsonObject
            {
                ["schemas"] = new JsonArray(GroupSchema, AdScimGroupSchema),
                ["externalId"] = group.Id,
                ["displayName"] = group.DisplayName,
                ["meta"] = new JsonObject { ["resourceType"] = "Group" },
            });
            if (!created.Succeeded)
            {
                return;
            }
            group.ScimId = IdOf(created.ResponseBody);
        }

        var members = ProvisionedMembers(group).Select(u => u.ScimId!).ToList();
        if (members.Count > 0)
        {
            await UpdateGroupAsync(group, renamed: false, members, []);
        }
    }

    public override async Task UpdateGroupAsync(IdpGroup group, bool renamed, IReadOnlyList<string> added, IReadOnlyList<string> removed)
    {
        if (group.ScimId is null)
        {
            return;
        }

        var operations = new List<JsonObject>();
        if (renamed)
        {
            operations.Add(new() { ["op"] = Op("Replace"), ["path"] = "displayName", ["value"] = group.DisplayName });
        }
        if (added.Count > 0)
        {
            operations.Add(new() { ["op"] = Op("Add"), ["path"] = "members", ["value"] = MemberValues(added) });
        }
        if (removed.Count > 0)
        {
            if (SpecCompliant)
            {
                operations.AddRange(removed.Select(id => new JsonObject { ["op"] = "remove", ["path"] = $"members[value eq \"{id}\"]" }));
            }
            else
            {
                operations.Add(new() { ["op"] = "Remove", ["path"] = "members", ["value"] = MemberValues(removed) });
            }
        }

        if (operations.Count > 0)
        {
            await SendAsync(HttpMethod.Patch, $"/Groups/{Escape(group.ScimId)}", PatchBody(operations));
        }
    }

    private static JsonArray MemberValues(IEnumerable<string> ids) =>
        new(ids.Select(id => (JsonNode)new JsonObject { ["value"] = id }).ToArray());

    /// <summary>PATCH with only what differs between <paramref name="before"/> and the user's current state.</summary>
    private async Task PatchUserAsync(IdpUser user, ScimUserState before)
    {
        if (user.ScimId is null)
        {
            return;
        }

        var after = ScimUserState.From(user);
        var changes = new List<(string Path, string? Before, string? After)>
        {
            ("userName", before.UserName, after.UserName),
            ("displayName", before.DisplayName, after.DisplayName),
            ("name.givenName", before.GivenName, after.GivenName),
            ("name.familyName", before.FamilyName, after.FamilyName),
            (WorkEmailPath, before.Email, after.Email),
        }.Where(c => !string.Equals(c.Before, c.After, StringComparison.Ordinal)).ToList();

        var operations = new List<JsonObject>();
        // Entra uses Add when the target had no value, Replace otherwise, Remove when cleared
        foreach (var group in changes.Where(c => c.After is not null).GroupBy(c => c.Before is null ? "Add" : "Replace"))
        {
            if (SpecCompliant)
            {
                operations.AddRange(group.Select(c => new JsonObject { ["op"] = Op(group.Key), ["path"] = c.Path, ["value"] = c.After }));
                continue;
            }

            // Quirk: simple and dotted names in one pathless value object; the email filter path stays a path
            var flat = group.Where(c => c.Path != WorkEmailPath).ToList();
            if (flat.Count > 0)
            {
                var value = new JsonObject();
                foreach (var c in flat)
                {
                    value[c.Path] = c.After;
                }
                operations.Add(new() { ["op"] = group.Key, ["value"] = value });
            }
            operations.AddRange(group.Where(c => c.Path == WorkEmailPath)
                .Select(c => new JsonObject { ["op"] = group.Key, ["path"] = c.Path, ["value"] = c.After }));
        }
        operations.AddRange(changes.Where(c => c.After is null).Select(c => new JsonObject { ["op"] = Op("Remove"), ["path"] = c.Path }));

        if (before.Active != after.Active)
        {
            operations.Add(new() { ["op"] = Op("Replace"), ["path"] = "active", ["value"] = Bool(after.Active) });
        }

        if (operations.Count > 0)
        {
            await SendAsync(HttpMethod.Patch, $"/Users/{Escape(user.ScimId)}", PatchBody(operations));
        }
    }

    private static JsonObject CreateBody(IdpUser user)
    {
        var state = ScimUserState.From(user);
        var name = new JsonObject
        {
            ["formatted"] = state.DisplayName,
            ["familyName"] = state.FamilyName,
            ["givenName"] = state.GivenName,
        };
        return new JsonObject
        {
            ["schemas"] = new JsonArray(UserSchema, EnterpriseUserSchema),
            ["externalId"] = user.Id,
            ["userName"] = state.UserName,
            ["active"] = state.Active,
            ["displayName"] = state.DisplayName,
            ["emails"] = state.Email is null
                ? new JsonArray()
                : new JsonArray(new JsonObject { ["primary"] = true, ["type"] = "work", ["value"] = state.Email }),
            ["meta"] = new JsonObject { ["resourceType"] = "User" },
            ["name"] = name,
            ["roles"] = new JsonArray(),
        };
    }
}
