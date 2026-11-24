namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Resource <c>meta</c> attribute (RFC 7643 §3.1).
/// </summary>
internal sealed class ScimMeta
{
    /// <summary><c>User</c> or <c>Group</c>.</summary>
    public string? ResourceType { get; set; }

    public DateTimeOffset? Created { get; set; }

    public DateTimeOffset? LastModified { get; set; }

    /// <summary>Absolute URL of the resource; see <see cref="Schema.ScimResourceSchema.GetLocation"/>.</summary>
    public string? Location { get; set; }

    public string? Version { get; set; }
}
