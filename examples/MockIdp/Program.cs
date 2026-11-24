#nullable enable

using MockIdp;

// Mock identity provider: holds an IdP-side directory (users, groups) in a JSON file and pushes
// changes to a SCIM 2.0 service provider the way Okta or Microsoft Entra do, quirks included.
//
// Control API (JSON, what e2e tests drive). Every action returns
// { item, exchanges: [SCIM request/response...], ok, message }; a failed SCIM call is data, not a 500.
//   GET|PUT    /api/config                       scimBaseUrl, token (write-only), profile (okta|entra), aadOptscim062020
//   GET|POST   /api/users                        POST { userName, givenName, familyName, email, active?, assigned? }
//   GET|PUT|DELETE /api/users/{id}               PUT changes profile fields; SCIM update when assigned
//   POST       /api/users/{id}/assign | unassign | deactivate | reactivate
//   GET|POST   /api/groups                       POST { displayName, members? (IdP user ids) }
//   GET|PUT|DELETE /api/groups/{id}              PUT { displayName?, members? }
//   POST       /api/groups/{id}/push
//   POST|DELETE /api/groups/{id}/members/{userId}
//   POST       /api/sync                         re-send state of assigned users and pushed groups
//   POST       /api/reset                        clear users and groups (config kept)
//   GET|DELETE /api/log?take=n                   SCIM exchange log, newest first
// Test helper: /echo/scim/v2 is an in-memory SCIM server that records requests (GET /echo/requests, DELETE /echo).

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<DirectoryStore>();
builder.Services.AddSingleton<ExchangeLog>();
builder.Services.AddSingleton<EchoScimServer>();
builder.Services.AddHttpClient<ScimClient>(http => http.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHealthChecks();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.WriteIndented = true);

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHealthChecks("/health");
EchoScimServer.Map(app);

var api = app.MapGroup("/api");

// Config

api.MapGet("/config", (DirectoryStore store) => store.ReadAsync(s => ConfigView.From(s.Config)));

api.MapPut("/config", (ConfigInput input, DirectoryStore store) =>
{
    if (input.Profile is not null && !Profiles.IsValid(input.Profile))
    {
        return Task.FromResult<IResult>(Results.BadRequest(new { error = "profile must be 'okta' or 'entra'" }));
    }
    return store.RunAsync<IResult>(s =>
    {
        var config = s.Config;
        config.ScimBaseUrl = input.ScimBaseUrl ?? config.ScimBaseUrl;
        config.Token = input.Token ?? config.Token;
        config.Profile = input.Profile ?? config.Profile;
        config.AadOptscim062020 = input.AadOptscim062020 ?? config.AadOptscim062020;
        return Task.FromResult<IResult>(Results.Ok(ConfigView.From(config)));
    });
});

// Users

api.MapGet("/users", (DirectoryStore store) => store.ReadAsync(s => s.Users.ToList()));

api.MapGet("/users/{id}", (string id, DirectoryStore store) =>
    store.ReadAsync(s => s.FindUser(id) is { } user ? Results.Ok(user) : NotFound("user", id)));

api.MapPost("/users", (UserInput input, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (string.IsNullOrWhiteSpace(input.UserName))
    {
        return Results.BadRequest(new { error = "userName is required" });
    }
    if (s.Users.Any(u => string.Equals(u.UserName, input.UserName, StringComparison.OrdinalIgnoreCase)))
    {
        return Results.Conflict(new { error = $"userName '{input.UserName}' already exists in the IdP" });
    }

    var user = new IdpUser
    {
        Id = Guid.NewGuid().ToString(),
        UserName = input.UserName.Trim(),
        GivenName = input.GivenName,
        FamilyName = input.FamilyName,
        Email = input.Email,
        Active = input.Active ?? true,
    };
    s.Users.Add(user);

    var scim = ScimProfile.Create(client, s);
    if (input.Assigned == true)
    {
        user.Assigned = true;
        await scim.ProvisionUserAsync(user);
    }
    return Results.Created($"/api/users/{user.Id}", new ActionResult(user, scim.Exchanges));
}));

api.MapPut("/users/{id}", (string id, UserInput input, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindUser(id) is not { } user)
    {
        return NotFound("user", id);
    }
    if (input.UserName is { } newName && s.Users.Any(u => u != user && string.Equals(u.UserName, newName, StringComparison.OrdinalIgnoreCase)))
    {
        return Results.Conflict(new { error = $"userName '{newName}' already exists in the IdP" });
    }

    var before = ScimUserState.From(user);
    user.UserName = string.IsNullOrWhiteSpace(input.UserName) ? user.UserName : input.UserName.Trim();
    user.GivenName = input.GivenName ?? user.GivenName;
    user.FamilyName = input.FamilyName ?? user.FamilyName;
    user.Email = input.Email ?? user.Email;

    var scim = ScimProfile.Create(client, s);
    if (user.Assigned)
    {
        await (user.ScimId is null ? scim.ProvisionUserAsync(user) : scim.UpdateUserAsync(user, before));
    }
    return Results.Ok(new ActionResult(user, scim.Exchanges));
}));

api.MapDelete("/users/{id}", (string id, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindUser(id) is not { } user)
    {
        return NotFound("user", id);
    }

    var scim = ScimProfile.Create(client, s);
    await scim.DeleteUserAsync(user);
    s.Users.Remove(user);
    foreach (var group in s.Groups)
    {
        group.Members.Remove(user.Id);
    }
    return Results.Ok(new ActionResult(user, scim.Exchanges));
}));

api.MapPost("/users/{id}/assign", (string id, DirectoryStore store, ScimClient client) =>
    UserAction(id, store, client, async (user, scim) =>
    {
        user.Assigned = true;
        await scim.ProvisionUserAsync(user);
    }));

api.MapPost("/users/{id}/unassign", (string id, DirectoryStore store, ScimClient client) =>
    UserAction(id, store, client, async (user, scim) =>
    {
        // Both vendors deactivate on unassignment; the SCIM id is kept so a new assignment relinks
        var before = ScimUserState.From(user);
        user.Assigned = false;
        await scim.UpdateUserAsync(user, before);
    }));

api.MapPost("/users/{id}/deactivate", (string id, DirectoryStore store, ScimClient client) =>
    UserAction(id, store, client, async (user, scim) =>
    {
        var before = ScimUserState.From(user);
        user.Active = false;
        if (user.Assigned)
        {
            await scim.UpdateUserAsync(user, before);
        }
    }));

api.MapPost("/users/{id}/reactivate", (string id, DirectoryStore store, ScimClient client) =>
    UserAction(id, store, client, async (user, scim) =>
    {
        var before = ScimUserState.From(user);
        user.Active = true;
        if (user.Assigned)
        {
            await (user.ScimId is null ? scim.ProvisionUserAsync(user) : scim.UpdateUserAsync(user, before));
        }
    }));

// Groups

api.MapGet("/groups", (DirectoryStore store) => store.ReadAsync(s => s.Groups.ToList()));

api.MapGet("/groups/{id}", (string id, DirectoryStore store) =>
    store.ReadAsync(s => s.FindGroup(id) is { } group ? Results.Ok(group) : NotFound("group", id)));

api.MapPost("/groups", (GroupInput input, DirectoryStore store) => store.RunAsync<IResult>(s =>
{
    if (string.IsNullOrWhiteSpace(input.DisplayName))
    {
        return Task.FromResult<IResult>(Results.BadRequest(new { error = "displayName is required" }));
    }
    if (input.Members?.FirstOrDefault(m => s.FindUser(m) is null) is { } unknown)
    {
        return Task.FromResult<IResult>(NotFound("user", unknown));
    }

    var group = new IdpGroup
    {
        Id = Guid.NewGuid().ToString(),
        DisplayName = input.DisplayName.Trim(),
        Members = input.Members?.Distinct().ToList() ?? [],
    };
    s.Groups.Add(group);
    return Task.FromResult<IResult>(Results.Created($"/api/groups/{group.Id}", new ActionResult(group, [])));
}));

api.MapPut("/groups/{id}", (string id, GroupInput input, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindGroup(id) is not { } group)
    {
        return NotFound("group", id);
    }
    if (input.Members?.FirstOrDefault(m => s.FindUser(m) is null) is { } unknown)
    {
        return NotFound("user", unknown);
    }

    var renamed = !string.IsNullOrWhiteSpace(input.DisplayName) && input.DisplayName.Trim() != group.DisplayName;
    if (renamed)
    {
        group.DisplayName = input.DisplayName!.Trim();
    }
    var added = new List<string>();
    var removed = new List<string>();
    if (input.Members is { } members)
    {
        added.AddRange(members.Distinct().Except(group.Members));
        removed.AddRange(group.Members.Except(members));
        group.Members = members.Distinct().ToList();
    }

    return Results.Ok(await ChangeGroupAsync(s, client, group, renamed, added, removed));
}));

api.MapDelete("/groups/{id}", (string id, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindGroup(id) is not { } group)
    {
        return NotFound("group", id);
    }

    var scim = ScimProfile.Create(client, s);
    if (group.Pushed)
    {
        await scim.DeleteGroupAsync(group);
    }
    s.Groups.Remove(group);
    return Results.Ok(new ActionResult(group, scim.Exchanges));
}));

api.MapPost("/groups/{id}/push", (string id, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindGroup(id) is not { } group)
    {
        return NotFound("group", id);
    }

    var scim = ScimProfile.Create(client, s);
    group.Pushed = true;
    await scim.PushGroupAsync(group);
    return Results.Ok(new ActionResult(group, scim.Exchanges));
}));

api.MapPost("/groups/{id}/members/{userId}", (string id, string userId, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindGroup(id) is not { } group)
    {
        return NotFound("group", id);
    }
    if (s.FindUser(userId) is null)
    {
        return NotFound("user", userId);
    }
    if (group.Members.Contains(userId))
    {
        return Results.Ok(new ActionResult(group, [], "Already a member"));
    }

    group.Members.Add(userId);
    return Results.Ok(await ChangeGroupAsync(s, client, group, false, [userId], []));
}));

api.MapDelete("/groups/{id}/members/{userId}", (string id, string userId, DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    if (s.FindGroup(id) is not { } group)
    {
        return NotFound("group", id);
    }
    if (!group.Members.Remove(userId))
    {
        return Results.Ok(new ActionResult(group, [], "Not a member"));
    }
    return Results.Ok(await ChangeGroupAsync(s, client, group, false, [], [userId]));
}));

// Directory-wide

api.MapPost("/sync", (DirectoryStore store, ScimClient client) => store.RunAsync<IResult>(async s =>
{
    // Entra provisioning cycle analog: every assigned user, then every pushed group
    var scim = ScimProfile.Create(client, s);
    foreach (var user in s.Users.Where(u => u.Assigned))
    {
        await scim.ProvisionUserAsync(user);
    }
    foreach (var group in s.Groups.Where(g => g.Pushed))
    {
        await scim.PushGroupAsync(group);
    }
    return Results.Ok(new ActionResult(new { users = s.Users, groups = s.Groups }, scim.Exchanges));
}));

api.MapPost("/reset", (DirectoryStore store) => store.RunAsync<IResult>(s =>
{
    s.Users.Clear();
    s.Groups.Clear();
    return Task.FromResult<IResult>(Results.NoContent());
}));

api.MapGet("/log", (int? take, ExchangeLog log) => log.Recent(take ?? 50));

api.MapDelete("/log", (ExchangeLog log) =>
{
    log.Clear();
    return Results.NoContent();
});

app.Run();

static IResult NotFound(string kind, string id) => Results.NotFound(new { error = $"No {kind} '{id}' in the IdP" });

static Task<IResult> UserAction(string id, DirectoryStore store, ScimClient client, Func<IdpUser, ScimProfile, Task> action) =>
    store.RunAsync<IResult>(async s =>
    {
        if (s.FindUser(id) is not { } user)
        {
            return NotFound("user", id);
        }

        var scim = ScimProfile.Create(client, s);
        await action(user, scim);
        return Results.Ok(new ActionResult(user, scim.Exchanges));
    });

/// <summary>Sends a group change if the group is pushed. Only provisioned members are sent.</summary>
static async Task<ActionResult> ChangeGroupAsync(DirectoryState s, ScimClient client, IdpGroup group, bool renamed, IReadOnlyList<string> added, IReadOnlyList<string> removed)
{
    var scim = ScimProfile.Create(client, s);
    if (group.Pushed)
    {
        if (group.ScimId is null)
        {
            await scim.PushGroupAsync(group);
        }
        else
        {
            string[] ScimIds(IEnumerable<string> userIds) =>
                userIds.Select(s.FindUser).Where(u => u is { Assigned: true, ScimId: not null }).Select(u => u!.ScimId!).ToArray();
            await scim.UpdateGroupAsync(group, renamed, ScimIds(added), ScimIds(removed));
        }
    }
    return new ActionResult(group, scim.Exchanges);
}
