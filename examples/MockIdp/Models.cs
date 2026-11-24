#nullable enable

using System.Text.Json.Nodes;

namespace MockIdp;

/// <summary>Everything stored in the directory file.</summary>
public sealed class DirectoryState
{
    public MockIdpConfig Config { get; set; } = new();

    public List<IdpUser> Users { get; set; } = [];

    public List<IdpGroup> Groups { get; set; } = [];

    public IdpUser? FindUser(string id) => Users.Find(u => u.Id == id);

    public IdpGroup? FindGroup(string id) => Groups.Find(g => g.Id == id);
}

public static class Profiles
{
    public const string Okta = "okta";
    public const string Entra = "entra";

    public static bool IsValid(string? profile) => profile is Okta or Entra;
}

public sealed class MockIdpConfig
{
    /// <summary>SCIM base URL of the service provider, e.g. http://localhost:44221/scim/v2.</summary>
    public string? ScimBaseUrl { get; set; }

    /// <summary>Bearer token sent in the Authorization header.</summary>
    public string? Token { get; set; }

    /// <summary><see cref="Profiles.Okta"/> or <see cref="Profiles.Entra"/>.</summary>
    public string? Profile { get; set; }

    /// <summary>Entra only: append ?aadOptscim062020 to every URL and send spec-style PATCH.</summary>
    public bool AadOptscim062020 { get; set; }
}

/// <summary>A user in the IdP's own directory.</summary>
public sealed class IdpUser
{
    public string Id { get; set; } = "";

    public string UserName { get; set; } = "";

    public string? GivenName { get; set; }

    public string? FamilyName { get; set; }

    public string? Email { get; set; }

    /// <summary>Active in the IdP (false = suspended / disabled there).</summary>
    public bool Active { get; set; } = true;

    /// <summary>Assigned to the SCIM app.</summary>
    public bool Assigned { get; set; }

    /// <summary>The service provider's id, once provisioned.</summary>
    public string? ScimId { get; set; }

    public string DisplayName => string.Join(' ', new[] { GivenName, FamilyName }.Where(n => !string.IsNullOrWhiteSpace(n)));

    public IdpUser Clone() => (IdpUser)MemberwiseClone();
}

/// <summary>A group in the IdP's own directory.</summary>
public sealed class IdpGroup
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>IdP user ids.</summary>
    public List<string> Members { get; set; } = [];

    /// <summary>Pushed to the SCIM app (Okta "Push Groups", Entra group assignment).</summary>
    public bool Pushed { get; set; }

    /// <summary>The service provider's id, once pushed.</summary>
    public string? ScimId { get; set; }
}

/// <summary>One SCIM request/response pair. Never holds the Authorization header value.</summary>
public sealed class ScimExchange
{
    public long Id { get; set; }

    public DateTimeOffset Time { get; set; }

    public string Profile { get; set; } = "";

    public string Method { get; set; } = "";

    public string Url { get; set; } = "";

    public JsonNode? RequestBody { get; set; }

    /// <summary>HTTP status, 0 when no response was received.</summary>
    public int Status { get; set; }

    public JsonNode? ResponseBody { get; set; }

    public long DurationMs { get; set; }

    /// <summary>Transport error (connection refused, timeout) or non-JSON response text.</summary>
    public string? Error { get; set; }

    public bool Succeeded => Status is >= 200 and < 300;
}

/// <summary>Control API result: the IdP object plus the SCIM exchanges the action caused.</summary>
public sealed record ActionResult(object? Item, IReadOnlyList<ScimExchange> Exchanges, string? Message = null)
{
    /// <summary>True when every SCIM exchange returned 2xx (also true when none was sent).</summary>
    public bool Ok => Exchanges.All(e => e.Succeeded);
}

public sealed record UserInput(string? UserName, string? GivenName, string? FamilyName, string? Email, bool? Active, bool? Assigned);

public sealed record GroupInput(string? DisplayName, List<string>? Members);

public sealed record ConfigInput(string? ScimBaseUrl, string? Token, string? Profile, bool? AadOptscim062020);

/// <summary>Config as returned by the control API: the token is only previewed.</summary>
public sealed record ConfigView(string? ScimBaseUrl, bool HasToken, string? TokenPreview, string Profile, bool AadOptscim062020)
{
    public static ConfigView From(MockIdpConfig config) => new(
        config.ScimBaseUrl,
        !string.IsNullOrEmpty(config.Token),
        // 16 chars = "xpscim_<prefix>_", the non-secret part of the token format
        config.Token is { Length: > 24 } token ? token[..16] + "…" : null,
        config.Profile ?? Profiles.Okta,
        config.AadOptscim062020);
}
