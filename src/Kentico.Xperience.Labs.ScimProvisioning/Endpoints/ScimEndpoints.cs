using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Auth;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Discovery;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Provisioning;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Kentico.Xperience.Labs.ScimProvisioning.Endpoints;

/// <summary>
/// The <c>/scim/v2</c> route handlers (source plan "Endpoints and operations").
/// </summary>
internal static class ScimEndpoints
{
    /// <summary>Route prefix of the SCIM endpoint.</summary>
    public const string RoutePrefix = "/scim/v2";

    /// <summary>Largest request body accepted, in bytes (1 MB covers what Okta and Entra send).</summary>
    public const long MaxBodyBytes = 1024 * 1024;

    private const string Filter = "filter";
    private const string StartIndex = "startIndex";
    private const string Count = "count";
    private const string Attributes = "attributes";
    private const string ExcludedAttributes = "excludedAttributes";

    public static RouteGroupBuilder Map(IEndpointRouteBuilder endpoints)
    {
        var scim = endpoints.MapGroup(RoutePrefix)
            .RequireAuthorization(ScimAuthenticationDefaults.AuthorizationPolicy)
            .DisableAntiforgery()
            .ExcludeFromDescription()
            .AddEndpointFilter<ScimEndpointFilter>();

        scim.MapGet("/ServiceProviderConfig", ServiceProviderConfig);
        scim.MapGet("/ResourceTypes", ResourceTypes);
        scim.MapGet("/ResourceTypes/{name}", ResourceType);
        scim.MapGet("/Schemas", Schemas);
        scim.MapGet("/Schemas/{id}", Schema);

        scim.MapGet("/Users", ListUsers);
        scim.MapGet("/Users/{id:guid}", GetUser);
        scim.MapPost("/Users", CreateUser);
        scim.MapPut("/Users/{id:guid}", ReplaceUser);
        scim.MapPatch("/Users/{id:guid}", PatchUser);
        scim.MapDelete("/Users/{id:guid}", DeleteUser);

        scim.MapGet("/Groups", ListGroups);
        scim.MapGet("/Groups/{id:guid}", GetGroup);
        scim.MapPost("/Groups", CreateGroup);
        scim.MapPut("/Groups/{id:guid}", ReplaceGroup);
        scim.MapPatch("/Groups/{id:guid}", PatchGroup);
        scim.MapDelete("/Groups/{id:guid}", DeleteGroup);

        scim.Map("/Me", NotImplemented);
        scim.Map("/Me/{**rest}", NotImplemented);
        scim.Map("/Bulk", NotImplemented);
        scim.Map("/{**rest}", NotFound);

        return scim;
    }

    private static ScimResult ServiceProviderConfig(HttpContext context) =>
        Discovery(context, ScimDiscovery.GetServiceProviderConfig(GetBaseUrl(context.Request)));

    private static ScimResult ResourceTypes(HttpContext context, [FromServices] IScimSettingsService settings) =>
        Discovery(context, ScimDiscovery.GetResourceTypes(GetBaseUrl(context.Request), settings.GetSettings().GroupsEnabled));

    private static ScimResult ResourceType(HttpContext context, string name, [FromServices] IScimSettingsService settings) =>
        Discovery(context, ScimDiscovery.GetResourceType(GetBaseUrl(context.Request), name, settings.GetSettings().GroupsEnabled)
            ?? throw ScimException.NotFound($"Resource type '{name}' not found."));

    private static ScimResult Schemas(HttpContext context, [FromServices] IScimSettingsService settings) =>
        Discovery(context, ScimDiscovery.GetSchemas(GetBaseUrl(context.Request), settings.GetSettings().GroupsEnabled));

    private static ScimResult Schema(HttpContext context, string id, [FromServices] IScimSettingsService settings) =>
        Discovery(context, ScimDiscovery.GetSchema(GetBaseUrl(context.Request), id, settings.GetSettings().GroupsEnabled)
            ?? throw ScimException.NotFound($"Schema '{id}' not found."));

    private static ScimResult ListUsers(HttpContext context, [FromServices] ScimUserService users) =>
        List(context, ScimResourceSchema.User, (filter, page, baseUrl) => users.List(filter, page, baseUrl));

    private static ScimResult GetUser(HttpContext context, Guid id, [FromServices] ScimUserService users)
    {
        SetResource(context, ScimResourceTypeNames.User, id);
        var resource = users.Get(id, GetBaseUrl(context.Request));
        ScimRequestContext.Get(context).Outcome = "Read user";
        return ScimResult.Ok(Project(context, resource, ScimResourceSchema.User));
    }

    private static async Task<ScimResult> CreateUser(HttpContext context, [FromServices] ScimUserService users)
    {
        var body = await ReadBodyAsync(context);
        var result = users.Create(body, GetBaseUrl(context.Request));
        return Created(context, ScimResourceSchema.User, result);
    }

    private static async Task<ScimResult> ReplaceUser(HttpContext context, Guid id, [FromServices] ScimUserService users)
    {
        SetResource(context, ScimResourceTypeNames.User, id);
        var body = await ReadBodyAsync(context);
        return Updated(context, ScimResourceSchema.User, users.Replace(id, body, GetBaseUrl(context.Request)));
    }

    private static async Task<ScimResult> PatchUser(HttpContext context, Guid id, [FromServices] ScimUserService users)
    {
        SetResource(context, ScimResourceTypeNames.User, id);
        var body = await ReadBodyAsync(context);
        return Updated(context, ScimResourceSchema.User, users.Patch(id, body, GetBaseUrl(context.Request)));
    }

    private static ScimResult DeleteUser(HttpContext context, Guid id, [FromServices] ScimUserService users)
    {
        SetResource(context, ScimResourceTypeNames.User, id);
        ScimRequestContext.Get(context).Outcome = users.Delete(id);
        return ScimResult.NoContent();
    }

    private static ScimResult ListGroups(HttpContext context, [FromServices] ScimGroupService groups) =>
        List(context, ScimResourceSchema.Group, (filter, page, baseUrl) => groups.List(filter, page, baseUrl));

    private static ScimResult GetGroup(HttpContext context, Guid id, [FromServices] ScimGroupService groups)
    {
        SetResource(context, ScimResourceTypeNames.Group, id);
        var resource = groups.Get(id, GetBaseUrl(context.Request));
        ScimRequestContext.Get(context).Outcome = "Read group";
        return ScimResult.Ok(Project(context, resource, ScimResourceSchema.Group));
    }

    private static async Task<ScimResult> CreateGroup(HttpContext context, [FromServices] ScimGroupService groups)
    {
        var body = await ReadBodyAsync(context);
        return Created(context, ScimResourceSchema.Group, groups.Create(body, GetBaseUrl(context.Request)));
    }

    private static async Task<ScimResult> ReplaceGroup(HttpContext context, Guid id, [FromServices] ScimGroupService groups)
    {
        SetResource(context, ScimResourceTypeNames.Group, id);
        var body = await ReadBodyAsync(context);
        return Updated(context, ScimResourceSchema.Group, groups.Replace(id, body, GetBaseUrl(context.Request)));
    }

    private static async Task<ScimResult> PatchGroup(HttpContext context, Guid id, [FromServices] ScimGroupService groups)
    {
        SetResource(context, ScimResourceTypeNames.Group, id);
        var body = await ReadBodyAsync(context);
        return Updated(context, ScimResourceSchema.Group, groups.Patch(id, body, GetBaseUrl(context.Request)));
    }

    private static ScimResult DeleteGroup(HttpContext context, Guid id, [FromServices] ScimGroupService groups)
    {
        SetResource(context, ScimResourceTypeNames.Group, id);
        ScimRequestContext.Get(context).Outcome = groups.Delete(id);
        return ScimResult.NoContent();
    }

    private static ScimResult NotImplemented() => throw ScimException.NotImplemented("This operation is not supported.");

    private static ScimResult NotFound() => throw ScimException.NotFound("The requested SCIM endpoint does not exist.");

    private static ScimResult List(HttpContext context, ScimResourceSchema schema, Func<string?, ScimPagination, string, ScimListResult> list)
    {
        var query = context.Request.Query;
        var page = ScimPagination.Parse(query[StartIndex], query[Count]);
        var result = list(query[Filter], page, GetBaseUrl(context.Request));

        ScimRequestContext.Set(context, schema.Name, null, $"Listed {result.Resources.Count} of {result.TotalResults}");
        var resources = result.Resources.Select(r => Project(context, r, schema));
        return ScimResult.Ok(ScimListResponse.Create(resources, result.TotalResults, page));
    }

    private static ScimResult Created(HttpContext context, ScimResourceSchema schema, ScimWriteResult result)
    {
        ScimRequestContext.Set(context, schema.Name, result.Id, result.Outcome);
        return ScimResult.Created(Project(context, result.Resource, schema), schema.GetLocation(GetBaseUrl(context.Request), result.Id));
    }

    private static ScimResult Updated(HttpContext context, ScimResourceSchema schema, ScimWriteResult result)
    {
        ScimRequestContext.Set(context, schema.Name, result.Id, result.Outcome);
        return ScimResult.Ok(Project(context, result.Resource, schema));
    }

    private static ScimResult Discovery(HttpContext context, JsonObject document)
    {
        ScimRequestContext.Set(context, "Discovery", null, "Read discovery document");
        return ScimResult.Ok(document);
    }

    private static void SetResource(HttpContext context, string resourceType, Guid id)
    {
        var requestContext = ScimRequestContext.Get(context);
        requestContext.ResourceType = resourceType;
        requestContext.ResourceId = id.ToString();
    }

    private static JsonObject Project(HttpContext context, JsonObject resource, ScimResourceSchema schema) =>
        ScimProjection.Apply(resource, schema, context.Request.Query[Attributes], context.Request.Query[ExcludedAttributes]);

    /// <summary>
    /// Reads a JSON object body sent as <c>application/scim+json</c> or <c>application/json</c> (or without a content type).
    /// </summary>
    private static async Task<JsonObject> ReadBodyAsync(HttpContext context)
    {
        string? contentType = context.Request.ContentType;
        if (!string.IsNullOrEmpty(contentType)
            && !contentType.StartsWith(ScimMediaTypes.Scim, StringComparison.OrdinalIgnoreCase)
            && !contentType.StartsWith(ScimMediaTypes.Json, StringComparison.OrdinalIgnoreCase))
        {
            throw new ScimException(StatusCodes.Status415UnsupportedMediaType, null, $"Content type '{contentType}' is not supported; use '{ScimMediaTypes.Scim}'.");
        }

        if (context.Request.ContentLength > MaxBodyBytes)
        {
            throw BodyTooLarge();
        }

        // Also caps bodies sent without Content-Length (chunked); the server throws once the limit is passed
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = MaxBodyBytes;
        }

        try
        {
            return await ScimJson.ParseObjectAsync(context.Request.Body, context.RequestAborted);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            throw BodyTooLarge();
        }
    }

    private static ScimException BodyTooLarge() =>
        new(StatusCodes.Status413PayloadTooLarge, null, $"The request body is larger than {MaxBodyBytes / 1024} KB.");

    /// <summary>
    /// Absolute SCIM base URL of the current request, used for <c>meta.location</c> and <c>Location</c>.
    /// </summary>
    public static string GetBaseUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}{request.PathBase}{RoutePrefix}";
}
