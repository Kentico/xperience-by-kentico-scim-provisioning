#nullable enable

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MockIdp;

/// <summary>
/// Throwaway in-memory SCIM service provider at <c>/echo/scim/v2</c> that records every request it gets.
/// Lets MockIdp's request shapes be checked without the real SCIM server: point the config's
/// <c>scimBaseUrl</c> at <c>http://localhost:44231/echo/scim/v2</c>. It understands just enough
/// (eq filters, naive PATCH including the Entra quirks) to answer the flows; it is not a SCIM implementation.
/// </summary>
public sealed partial class EchoScimServer
{
    private const int MaxRequests = 500;

    private readonly Lock sync = new();
    private readonly Dictionary<string, Dictionary<string, JsonObject>> resources = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Users"] = [],
        ["Groups"] = [],
    };
    private readonly List<EchoRequest> requests = [];

    public sealed record EchoRequest(DateTimeOffset Time, string Method, string Url, string? ContentType, string? Accept, string? Authorization, string? UserAgent, JsonNode? Body);

    public static void Map(IEndpointRouteBuilder app)
    {
        var echo = app.ServiceProvider.GetRequiredService<EchoScimServer>();

        app.MapGet("/echo/requests", (int? take) => echo.Requests(take ?? 50));
        app.MapDelete("/echo", () =>
        {
            echo.Reset();
            return Results.NoContent();
        });
        app.Map("/echo/scim/v2/{**rest}", (HttpContext context, string? rest) => echo.HandleAsync(context, rest ?? ""));
    }

    public IReadOnlyList<EchoRequest> Requests(int take)
    {
        lock (sync)
        {
            return requests.AsEnumerable().Reverse().Take(take).ToList();
        }
    }

    public void Reset()
    {
        lock (sync)
        {
            requests.Clear();
            foreach (var store in resources.Values)
            {
                store.Clear();
            }
        }
    }

    private async Task<IResult> HandleAsync(HttpContext context, string rest)
    {
        var request = context.Request;
        JsonNode? body = null;
        if (request.ContentLength is > 0 || request.Headers.TransferEncoding.Count > 0)
        {
            using var reader = new StreamReader(request.Body);
            var text = await reader.ReadToEndAsync();
            body = string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
        }

        var authorization = request.Headers.Authorization.ToString();
        lock (sync)
        {
            requests.Add(new EchoRequest(
                DateTimeOffset.UtcNow,
                request.Method,
                request.Path + request.QueryString,
                request.ContentType,
                request.Headers.Accept.ToString(),
                // Never keep the token itself
                authorization.Length == 0 ? null : authorization.Split(' ')[0] + " <redacted>",
                request.Headers.UserAgent.ToString(),
                body?.DeepClone()));
            if (requests.Count > MaxRequests)
            {
                requests.RemoveAt(0);
            }

            var segments = rest.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length is 0 or > 2 || !resources.TryGetValue(segments[0], out var store))
            {
                return Error(404, "Unknown resource");
            }
            var type = segments[0].Equals("Users", StringComparison.OrdinalIgnoreCase) ? "Users" : "Groups";
            var id = segments.ElementAtOrDefault(1);

            return (request.Method, id) switch
            {
                ("GET", null) => List(type, store, request.Query["filter"], request.Query["excludedAttributes"]),
                ("POST", null) => Create(type, store, body as JsonObject, request),
                ("GET", { } getId) => store.TryGetValue(getId, out var found) ? Scim(200, Project(found, request.Query["excludedAttributes"])) : Error(404, "Not found"),
                ("PUT", { } putId) => Replace(type, store, putId, body as JsonObject, request),
                ("PATCH", { } patchId) => Patch(store, patchId, body as JsonObject),
                ("DELETE", { } deleteId) => store.Remove(deleteId) ? Results.StatusCode(204) : Error(404, "Not found"),
                _ => Error(405, "Method not allowed"),
            };
        }
    }

    private static IResult List(string type, Dictionary<string, JsonObject> store, string? filter, string? excluded)
    {
        IEnumerable<JsonObject> matches = store.Values;
        if (!string.IsNullOrEmpty(filter))
        {
            var match = EqFilter().Match(filter);
            if (!match.Success)
            {
                return Error(400, "Echo server understands only 'attribute eq \"value\"'", "invalidFilter");
            }
            var attribute = match.Groups[1].Value;
            var value = match.Groups[2].Value.Replace("\\\"", "\"").Replace("\\\\", "\\");
            matches = matches.Where(r => string.Equals(r[attribute]?.ToString(), value, StringComparison.OrdinalIgnoreCase));
        }

        var list = matches.Select(r => (JsonNode)Project(r, excluded)).ToArray();
        return Scim(200, new JsonObject
        {
            ["schemas"] = new JsonArray("urn:ietf:params:scim:api:messages:2.0:ListResponse"),
            ["totalResults"] = list.Length,
            ["startIndex"] = 1,
            ["itemsPerPage"] = list.Length,
            ["Resources"] = new JsonArray(list),
        });
    }

    private static IResult Create(string type, Dictionary<string, JsonObject> store, JsonObject? body, HttpRequest request)
    {
        if (body is null)
        {
            return Error(400, "Body required", "invalidSyntax");
        }
        var key = type == "Users" ? "userName" : "displayName";
        if (store.Values.Any(r => string.Equals(r[key]?.ToString(), body[key]?.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            return Error(409, $"{key} already exists", "uniqueness");
        }

        var id = Guid.NewGuid().ToString();
        var resource = Stored(type, id, body, request, created: DateTimeOffset.UtcNow);
        store[id] = resource;
        return Scim(201, resource.DeepClone());
    }

    private static IResult Replace(string type, Dictionary<string, JsonObject> store, string id, JsonObject? body, HttpRequest request)
    {
        if (!store.TryGetValue(id, out var existing))
        {
            return Error(404, "Not found");
        }
        if (body is null)
        {
            return Error(400, "Body required", "invalidSyntax");
        }
        var created = DateTimeOffset.TryParse(existing["meta"]?["created"]?.ToString(), out var c) ? c : DateTimeOffset.UtcNow;
        var resource = Stored(type, id, body, request, created);
        store[id] = resource;
        return Scim(200, resource.DeepClone());
    }

    private static JsonObject Stored(string type, string id, JsonObject body, HttpRequest request, DateTimeOffset created)
    {
        var resource = (JsonObject)body.DeepClone();
        // Write-only: a service provider never returns or stores the password
        resource.Remove("password");
        resource["id"] = id;
        resource["meta"] = new JsonObject
        {
            ["resourceType"] = type == "Users" ? "User" : "Group",
            ["created"] = created.ToString("O"),
            ["lastModified"] = DateTimeOffset.UtcNow.ToString("O"),
            ["location"] = $"{request.Scheme}://{request.Host}/echo/scim/v2/{type}/{id}",
        };
        return resource;
    }

    private static IResult Patch(Dictionary<string, JsonObject> store, string id, JsonObject? body)
    {
        if (!store.TryGetValue(id, out var resource))
        {
            return Error(404, "Not found");
        }
        if (body?["Operations"] is not JsonArray operations)
        {
            return Error(400, "Operations required", "invalidSyntax");
        }

        foreach (var operation in operations.OfType<JsonObject>())
        {
            var op = operation["op"]?.ToString().ToLowerInvariant();
            var path = operation["path"]?.ToString();
            var value = operation["value"];

            if (path is null && value is JsonObject pathless)
            {
                foreach (var (name, v) in pathless)
                {
                    SetPath(resource, name, v?.DeepClone());
                }
            }
            else if (path == "members")
            {
                var members = resource["members"] as JsonArray ?? [];
                resource["members"] = members;
                var ids = (value as JsonArray)?.Select(m => m?["value"]?.ToString()).ToHashSet() ?? [];
                if (op == "remove")
                {
                    foreach (var m in members.Where(m => ids.Contains(m?["value"]?.ToString())).ToList())
                    {
                        members.Remove(m);
                    }
                }
                else
                {
                    foreach (var newId in ids.Where(i => !members.Any(m => m?["value"]?.ToString() == i)))
                    {
                        members.Add(new JsonObject { ["value"] = newId });
                    }
                }
            }
            else if (path is not null && MemberFilter().Match(path) is { Success: true } memberMatch && op == "remove")
            {
                var members = resource["members"] as JsonArray ?? [];
                foreach (var m in members.Where(m => m?["value"]?.ToString() == memberMatch.Groups[1].Value).ToList())
                {
                    members.Remove(m);
                }
            }
            else if (path == "emails[type eq \"work\"].value")
            {
                var emails = resource["emails"] as JsonArray ?? [];
                resource["emails"] = emails;
                var work = emails.OfType<JsonObject>().FirstOrDefault(e => e["type"]?.ToString() == "work");
                if (work is null)
                {
                    emails.Add(new JsonObject { ["type"] = "work", ["primary"] = true, ["value"] = value?.DeepClone() });
                }
                else if (op == "remove")
                {
                    emails.Remove(work);
                }
                else
                {
                    work["value"] = value?.DeepClone();
                }
            }
            else if (path is not null)
            {
                SetPath(resource, path, op == "remove" ? null : value?.DeepClone());
            }
        }

        if (resource["meta"] is JsonObject meta)
        {
            meta["lastModified"] = DateTimeOffset.UtcNow.ToString("O");
        }
        return Scim(200, resource.DeepClone());
    }

    private static void SetPath(JsonObject resource, string path, JsonNode? value)
    {
        // Entra quirk: booleans as "True" / "False"
        if (path.Equals("active", StringComparison.OrdinalIgnoreCase) && value is JsonValue v && v.TryGetValue<string>(out var s) && bool.TryParse(s, out var b))
        {
            value = b;
        }

        var parts = path.Split('.', 2);
        if (parts.Length == 2)
        {
            if (resource[parts[0]] is not JsonObject parent)
            {
                resource[parts[0]] = parent = new JsonObject();
            }
            parent[parts[1]] = value;
        }
        else
        {
            resource[path] = value;
        }
    }

    private static JsonObject Project(JsonObject resource, string? excluded)
    {
        var copy = (JsonObject)resource.DeepClone();
        foreach (var attribute in (excluded ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            copy.Remove(attribute);
        }
        return copy;
    }

    private static IResult Scim(int status, JsonNode body) =>
        Results.Content(body.ToJsonString(), "application/scim+json", statusCode: status);

    private static IResult Error(int status, string detail, string? scimType = null)
    {
        var error = new JsonObject
        {
            ["schemas"] = new JsonArray("urn:ietf:params:scim:api:messages:2.0:Error"),
            ["status"] = status.ToString(),
            ["detail"] = detail,
        };
        if (scimType is not null)
        {
            error["scimType"] = scimType;
        }
        return Scim(status, error);
    }

    [GeneratedRegex("""^\s*(\w+)\s+eq\s+"((?:[^"\\]|\\.)*)"\s*$""", RegexOptions.IgnoreCase)]
    private static partial Regex EqFilter();

    [GeneratedRegex("""^members\[value eq "([^"]+)"\]$""", RegexOptions.IgnoreCase)]
    private static partial Regex MemberFilter();
}
