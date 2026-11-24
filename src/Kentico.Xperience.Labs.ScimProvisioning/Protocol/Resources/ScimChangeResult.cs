using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;

/// <summary>
/// Result of a PATCH or PUT: the updated, validated resource and what changed compared with the current one.
/// Slice 3 writes only <see cref="ChangedAttributes"/> to Xperience and uses <see cref="MembersAdded"/> /
/// <see cref="MembersRemoved"/> for group memberships, without diffing on its own.
/// </summary>
internal sealed class ScimChangeResult
{
    private ScimChangeResult(JsonObject resource, IReadOnlySet<string> changedAttributes, IReadOnlyList<string> membersAdded, IReadOnlyList<string> membersRemoved)
    {
        Resource = resource;
        ChangedAttributes = changedAttributes;
        MembersAdded = membersAdded;
        MembersRemoved = membersRemoved;
    }

    /// <summary>
    /// The updated resource (a new object; the input is not modified). Read it with <see cref="ScimUser.FromJson"/> or <see cref="ScimGroup.FromJson"/>.
    /// </summary>
    public JsonObject Resource { get; }

    /// <summary>
    /// Canonical names of top-level attributes whose value changed (e.g. <c>active</c>, <c>name</c>, <c>members</c>). Case-insensitive.
    /// </summary>
    public IReadOnlySet<string> ChangedAttributes { get; }

    /// <summary>
    /// <c>members.value</c> entries present after but not before (Group only; empty for User). Compared case-insensitively.
    /// </summary>
    public IReadOnlyList<string> MembersAdded { get; }

    /// <summary>
    /// <c>members.value</c> entries present before but not after (Group only; empty for User).
    /// </summary>
    public IReadOnlyList<string> MembersRemoved { get; }

    /// <summary>
    /// Whether any attribute changed.
    /// </summary>
    public bool HasChanges => ChangedAttributes.Count > 0;

    /// <summary>
    /// Whether the given top-level attribute changed.
    /// </summary>
    public bool IsChanged(string attributeName) => ChangedAttributes.Contains(attributeName);

    /// <summary>
    /// Compares two canonical resources.
    /// </summary>
    internal static ScimChangeResult Create(ScimResourceSchema schema, JsonObject before, JsonObject after)
    {
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var keys = before.Select(p => p.Key).Concat(after.Select(p => p.Key));
        foreach (string key in keys.Where(k => !JsonNode.DeepEquals(before[k], after[k])))
        {
            changed.Add(schema.FindAttribute(key)?.Name ?? key);
        }

        var beforeMembers = MemberValues(before);
        var afterMembers = MemberValues(after);
        var beforeSet = new HashSet<string>(beforeMembers, StringComparer.OrdinalIgnoreCase);
        var afterSet = new HashSet<string>(afterMembers, StringComparer.OrdinalIgnoreCase);

        return new ScimChangeResult(
            after,
            changed,
            [.. afterMembers.Where(m => !beforeSet.Contains(m))],
            [.. beforeMembers.Where(m => !afterSet.Contains(m))]);
    }

    private static List<string> MemberValues(JsonObject resource) =>
        resource[ScimAttributeNames.Members] is JsonArray members
            ? [.. members
                .OfType<JsonObject>()
                .Select(m => ScimJson.GetString(m[ScimAttributeNames.Value]))
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)]
            : [];
}
