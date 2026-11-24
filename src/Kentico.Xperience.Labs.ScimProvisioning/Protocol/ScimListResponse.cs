using System.Text.Json.Nodes;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// Builds <c>ListResponse</c> bodies (RFC 7644 §3.4.2). <c>Resources</c> is always written, empty when nothing matched
/// (Okta expects the array).
/// </summary>
internal static class ScimListResponse
{
    /// <summary>
    /// Creates a list response for one page.
    /// </summary>
    /// <param name="resources">The page of resources, already projected (<see cref="ScimProjection"/>).</param>
    /// <param name="totalResults">Total number of matching resources across all pages.</param>
    /// <param name="pagination">The page that was requested.</param>
    public static JsonObject Create(IEnumerable<JsonObject> resources, int totalResults, ScimPagination pagination) =>
        Create(resources, totalResults, pagination.StartIndex);

    /// <summary>
    /// Creates a list response.
    /// </summary>
    public static JsonObject Create(IEnumerable<JsonObject> resources, int totalResults, int startIndex)
    {
        ArgumentNullException.ThrowIfNull(resources);

        var items = new JsonArray();
        foreach (var resource in resources)
        {
            items.Add(resource.Parent is null ? resource : resource.DeepClone());
        }

        var json = ScimJson.CreateObject();
        json[ScimAttributeNames.Schemas] = new JsonArray(ScimJson.String(ScimSchemaUris.ListResponse));
        json["totalResults"] = totalResults;
        json["startIndex"] = startIndex;
        json["itemsPerPage"] = items.Count;
        json["Resources"] = items;
        return json;
    }
}
