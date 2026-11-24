using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// Applies the <c>attributes</c> / <c>excludedAttributes</c> query parameters to a serialized resource (RFC 7644 §3.4.2.5).
/// </summary>
/// <remarks>
/// <c>schemas</c>, <c>id</c> (and any attribute with <c>returned: always</c>), and <c>meta.resourceType</c> are always returned;
/// <c>returned: never</c> attributes never are. When both parameters are given, <c>attributes</c> wins.
/// Names are case-insensitive and may carry the schema URN (<c>urn:ietf:params:scim:schemas:core:2.0:User:userName</c>)
/// or a sub-attribute (<c>name.givenName</c>, <c>emails.value</c>). Invalid names are ignored.
/// </remarks>
internal static class ScimProjection
{
    /// <summary>
    /// Returns a projected copy of <paramref name="resource"/>.
    /// </summary>
    /// <param name="resource">Full resource, e.g. from <see cref="Resources.ScimUser.ToJson"/>.</param>
    /// <param name="schema">Schema of the resource.</param>
    /// <param name="attributes">Comma-separated <c>attributes</c> query parameter, or <see langword="null"/>.</param>
    /// <param name="excludedAttributes">Comma-separated <c>excludedAttributes</c> query parameter, or <see langword="null"/> (Entra sends <c>members</c> for groups).</param>
    public static JsonObject Apply(JsonObject resource, ScimResourceSchema schema, string? attributes, string? excludedAttributes)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(schema);

        var source = ScimJson.CloneObject(resource);
        RemoveByReturned(source, schema, ScimReturned.Never);

        var included = ParseList(attributes, schema);
        if (included.Children.Count > 0)
        {
            AddAlwaysReturned(included, schema);
            return Include(source, included);
        }

        RemoveByReturned(source, schema, ScimReturned.Request);
        var excluded = ParseList(excludedAttributes, schema);
        Exclude(source, excluded, schema);
        return source;
    }

    private static void RemoveByReturned(JsonObject resource, ScimResourceSchema schema, ScimReturned returned)
    {
        foreach (var attribute in schema.Attributes)
        {
            if (attribute.Returned == returned)
            {
                resource.Remove(attribute.Name);
            }
            else if (resource[attribute.Name] is { } value)
            {
                foreach (var sub in attribute.SubAttributes.Where(s => s.Returned == returned))
                {
                    RemoveSubAttribute(value, sub.Name);
                }
            }
        }
    }

    private static void RemoveSubAttribute(JsonNode value, string name)
    {
        switch (value)
        {
            case JsonObject obj:
                obj.Remove(name);
                break;
            case JsonArray array:
                foreach (var item in array.OfType<JsonObject>())
                {
                    item.Remove(name);
                }

                break;
            default:
                break;
        }
    }

    private static PathNode ParseList(string? list, ScimResourceSchema schema)
    {
        var root = new PathNode();
        if (string.IsNullOrWhiteSpace(list))
        {
            return root;
        }

        foreach (string item in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!ScimAttributePath.TryParse(item, out var path, out _))
            {
                continue;
            }

            bool isCore = path.SchemaUrn is null || string.Equals(path.SchemaUrn, schema.Id, StringComparison.OrdinalIgnoreCase);
            var segments = new List<string>();
            if (!isCore)
            {
                segments.Add(path.SchemaUrn!);
            }

            if (path.Name.Length > 0)
            {
                segments.Add(path.Name);
            }

            if (path.SubAttribute is not null)
            {
                segments.Add(path.SubAttribute);
            }

            if (segments.Count > 0)
            {
                root.Add(segments);
            }
        }

        return root;
    }

    private static void AddAlwaysReturned(PathNode included, ScimResourceSchema schema)
    {
        included.Add([ScimAttributeNames.Schemas]);
        foreach (var attribute in schema.Attributes.Where(a => a.Returned == ScimReturned.Always))
        {
            included.Add([attribute.Name]);
        }

        included.Add([ScimAttributeNames.Meta, ScimAttributeNames.ResourceType]);
    }

    private static JsonObject Include(JsonObject source, PathNode tree)
    {
        var result = ScimJson.CreateObject();
        foreach (var (key, value) in source)
        {
            if (!tree.Children.TryGetValue(key, out var child))
            {
                continue;
            }

            if (child.IsLeaf || value is not (JsonObject or JsonArray))
            {
                result[key] = value?.DeepClone();
                continue;
            }

            if (value is JsonObject obj)
            {
                var projected = Include(obj, child);
                if (projected.Count > 0)
                {
                    result[key] = projected;
                }

                continue;
            }

            var items = new JsonArray();
            foreach (var item in (JsonArray)value)
            {
                if (item is JsonObject element)
                {
                    var projected = Include(element, child);
                    if (projected.Count > 0)
                    {
                        items.Add(projected);
                    }
                }
                else
                {
                    items.Add(item?.DeepClone());
                }
            }

            if (items.Count > 0)
            {
                result[key] = items;
            }
        }

        return result;
    }

    private static void Exclude(JsonObject resource, PathNode tree, ScimResourceSchema schema)
    {
        foreach (var (key, child) in tree.Children)
        {
            if (IsAlwaysReturned(key, schema))
            {
                continue;
            }

            bool isMeta = string.Equals(key, ScimAttributeNames.Meta, StringComparison.OrdinalIgnoreCase);
            if (child.IsLeaf)
            {
                if (isMeta && resource[key] is JsonObject meta && meta[ScimAttributeNames.ResourceType] is { } resourceType)
                {
                    var kept = ScimJson.CreateObject();
                    kept[ScimAttributeNames.ResourceType] = resourceType.DeepClone();
                    ScimJson.SetProperty(resource, ScimAttributeNames.Meta, kept);
                }
                else
                {
                    resource.Remove(key);
                }

                continue;
            }

            switch (resource[key])
            {
                case JsonObject obj:
                    ExcludeNested(obj, child, isMeta);
                    break;
                case JsonArray array:
                    foreach (var item in array.OfType<JsonObject>())
                    {
                        ExcludeNested(item, child, false);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static void ExcludeNested(JsonObject value, PathNode tree, bool isMeta)
    {
        foreach (var (key, child) in tree.Children)
        {
            if (isMeta && string.Equals(key, ScimAttributeNames.ResourceType, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (child.IsLeaf)
            {
                value.Remove(key);
            }
            else if (value[key] is JsonObject nested)
            {
                ExcludeNested(nested, child, false);
            }
        }
    }

    private static bool IsAlwaysReturned(string key, ScimResourceSchema schema) =>
        string.Equals(key, ScimAttributeNames.Schemas, StringComparison.OrdinalIgnoreCase)
        || schema.FindAttribute(key)?.Returned == ScimReturned.Always;

    /// <summary>
    /// Tree of requested attribute paths. A leaf selects the whole attribute.
    /// </summary>
    private sealed class PathNode
    {
        public Dictionary<string, PathNode> Children { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsLeaf { get; private set; }

        public void Add(IReadOnlyList<string> segments)
        {
            var node = this;
            foreach (string segment in segments)
            {
                if (node.IsLeaf)
                {
                    return;
                }

                if (!node.Children.TryGetValue(segment, out var child))
                {
                    child = new PathNode();
                    node.Children[segment] = child;
                }

                node = child;
            }

            node.IsLeaf = true;
            node.Children.Clear();
        }
    }
}
