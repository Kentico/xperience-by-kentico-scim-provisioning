using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;

/// <summary>
/// A parsed PATCH <c>path</c> (RFC 7644 §3.5.2, <c>PATH = attrPath / valuePath [subAttr]</c>).
/// Examples: <c>active</c>, <c>name.familyName</c>, <c>members[value eq "42"]</c>, <c>emails[type eq "work"].value</c>.
/// </summary>
/// <param name="SchemaUrn">Schema URN prefix, or <see langword="null"/>.</param>
/// <param name="AttributeName">Top-level attribute name (empty when the path is a schema URN alone).</param>
/// <param name="ValueFilter">Value selection filter in brackets, or <see langword="null"/>.</param>
/// <param name="SubAttributeName">Sub-attribute (after the dot, or after the closing bracket), or <see langword="null"/>.</param>
internal sealed record ScimPatchPath(string? SchemaUrn, string AttributeName, ScimFilter? ValueFilter, string? SubAttributeName)
{
    public override string ToString()
    {
        string attribute = SchemaUrn is null ? AttributeName : $"{SchemaUrn}:{AttributeName}";
        string filter = ValueFilter is null ? string.Empty : $"[{ValueFilter}]";
        string sub = SubAttributeName is null ? string.Empty : $".{SubAttributeName}";
        return attribute + filter + sub;
    }
}
