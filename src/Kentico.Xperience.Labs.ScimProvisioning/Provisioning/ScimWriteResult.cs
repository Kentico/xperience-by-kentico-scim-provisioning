using System.Text.Json.Nodes;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// Result of a SCIM write.
/// </summary>
/// <param name="Resource">The resource after the write (unprojected).</param>
/// <param name="Id">The resource's SCIM id.</param>
/// <param name="Outcome">Short description for the request log.</param>
internal sealed record ScimWriteResult(JsonObject Resource, string Id, string Outcome);

/// <summary>
/// One page of a list query.
/// </summary>
/// <param name="Resources">The resources on the page (unprojected).</param>
/// <param name="TotalResults">Number of matching resources across all pages.</param>
internal sealed record ScimListResult(IReadOnlyList<JsonObject> Resources, int TotalResults);
