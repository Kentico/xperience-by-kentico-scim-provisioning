using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;

/// <summary>
/// Applies PATCH operations (RFC 7644 §3.5.2) to an in-memory resource. Spec-strict: run the request normalizers first
/// to accept known IdP deviations (see <see cref="Normalization.IScimRequestNormalizer"/>).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>add</c>/<c>replace</c> without <c>path</c>: the value is an object of attributes; read-only attributes in it are ignored.</item>
/// <item><c>add</c> on a multi-valued attribute appends values, merging into an existing value with the same <c>value</c> sub-attribute.</item>
/// <item><c>replace</c> on a multi-valued attribute replaces the whole collection; on a single complex attribute it merges sub-attributes.</item>
/// <item>Value filters (<c>members[value eq "x"]</c>, <c>emails[type eq "work"].value</c>) select values. <c>replace</c> with no match fails
/// with <c>noTarget</c>; <c>add</c> with no match creates a value from the filter's equality terms; <c>remove</c> with no match does nothing.</item>
/// <item><c>remove</c> without <c>path</c> fails with <c>noTarget</c>. A <c>null</c> <c>replace</c> value unassigns the target.</item>
/// <item>A path naming a read-only attribute fails with <c>mutability</c>; an unknown attribute with <c>invalidPath</c>.</item>
/// <item>Setting <c>primary: true</c> on one value sets it to <c>false</c> on the others.</item>
/// </list>
/// </remarks>
internal static class ScimPatchEngine
{
    private enum OperationKind
    {
        Add,
        Remove,
        Replace,
    }

    /// <summary>
    /// Applies all operations to a copy of <paramref name="resource"/>, validates the result, and reports what changed.
    /// Operations apply in order; any failure aborts the whole request (RFC 7644 §3.5.2: PATCH is atomic).
    /// </summary>
    /// <param name="schema">Schema of the resource.</param>
    /// <param name="resource">Current resource (not modified).</param>
    /// <param name="request">Normalized request.</param>
    /// <exception cref="ScimException">400 with <c>invalidSyntax</c>, <c>invalidPath</c>, <c>invalidFilter</c>, <c>invalidValue</c>, <c>mutability</c>, or <c>noTarget</c>.</exception>
    public static ScimChangeResult Apply(ScimResourceSchema schema, JsonObject resource, ScimPatchRequest request)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(request);

        var before = ScimResourceCanonicalizer.Canonicalize(schema, resource);
        var working = ScimJson.CloneObject(before);
        foreach (var operation in request.Operations)
        {
            ApplyOperation(schema, working, operation);
        }

        ScimResourceValidator.Validate(schema, working);
        return ScimChangeResult.Create(schema, before, working);
    }

    private static void ApplyOperation(ScimResourceSchema schema, JsonObject resource, ScimPatchOperation operation)
    {
        var kind = operation.Op switch
        {
            ScimPatchOperation.Add => OperationKind.Add,
            ScimPatchOperation.Remove => OperationKind.Remove,
            ScimPatchOperation.Replace => OperationKind.Replace,
            _ => throw ScimException.InvalidSyntax($"Unsupported operation '{operation.Op}'. Expected 'add', 'remove', or 'replace'."),
        };

        if (operation.Path is null)
        {
            if (kind == OperationKind.Remove)
            {
                throw ScimException.NoTarget("A 'remove' operation requires a 'path'.");
            }

            ApplyPathless(schema, resource, operation.Value, kind == OperationKind.Replace);
            return;
        }

        var target = ResolveTarget(schema, operation.Path);
        switch (kind)
        {
            case OperationKind.Remove:
                Remove(resource, target);
                break;
            case OperationKind.Add when operation.Value is null:
                throw ScimException.InvalidValue($"The 'add' operation on '{operation.Path}' requires a 'value'.");
            case OperationKind.Replace when operation.Value is null:
                Remove(resource, target);
                break;
            case OperationKind.Add:
            case OperationKind.Replace:
                AddOrReplace(resource, target, operation.Value, kind == OperationKind.Replace);
                break;
            default:
                break;
        }
    }

    private static void ApplyPathless(ScimResourceSchema schema, JsonObject resource, JsonNode? value, bool isReplace)
    {
        if (value is not JsonObject attributes)
        {
            throw ScimException.InvalidValue("An operation without 'path' requires a JSON object 'value'.");
        }

        foreach (var (key, attributeValue) in attributes)
        {
            if (string.Equals(key, ScimAttributeNames.Schemas, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(key, schema.Id, StringComparison.OrdinalIgnoreCase))
            {
                ApplyPathless(schema, resource, attributeValue, isReplace);
                continue;
            }

            var attribute = schema.FindAttribute(key)
                ?? throw ScimException.InvalidValue($"Unknown attribute '{key}' in the operation value.");
            if (attribute.IsReadOnly)
            {
                continue;
            }

            SetAttribute(resource, attribute, attributeValue, isReplace, attribute.Name);
        }
    }

    private static Target ResolveTarget(ScimResourceSchema schema, string text)
    {
        var path = ScimFilterParser.ParsePatchPath(text);
        if (path.AttributeName.Length == 0)
        {
            throw ScimException.InvalidPath($"Path '{text}' must name an attribute.");
        }

        var attribute = schema.FindAttribute(path.SchemaUrn, path.AttributeName)
            ?? throw ScimException.InvalidPath($"Unknown attribute '{text}'.");
        if (attribute.IsReadOnly)
        {
            throw ScimException.Mutability($"Attribute '{attribute.Name}' is read-only.");
        }

        ScimAttributeDefinition? sub = null;
        if (path.SubAttributeName is { } subName)
        {
            sub = (attribute.IsComplex ? attribute.FindSubAttribute(subName) : null)
                ?? throw ScimException.InvalidPath($"Unknown attribute '{text}'.");
            if (sub.IsReadOnly)
            {
                throw ScimException.Mutability($"Attribute '{attribute.Name}.{sub.Name}' is read-only.");
            }
        }

        if (path.ValueFilter is not null)
        {
            if (!attribute.IsComplex || !attribute.MultiValued)
            {
                throw ScimException.InvalidPath($"A value filter can only select values of a multi-valued complex attribute ('{text}').");
            }

            ValidateValueFilter(path.ValueFilter, attribute, text);
        }
        else if (sub is not null && attribute.MultiValued)
        {
            throw ScimException.InvalidPath($"A sub-attribute of the multi-valued attribute '{attribute.Name}' needs a value filter, e.g. {attribute.Name}[type eq \"work\"].{sub.Name} ('{text}').");
        }

        return new Target(path, attribute, sub, text);
    }

    private static void ValidateValueFilter(ScimFilter filter, ScimAttributeDefinition attribute, string text)
    {
        switch (filter)
        {
            case ScimAndFilter and:
                ValidateValueFilter(and.Left, attribute, text);
                ValidateValueFilter(and.Right, attribute, text);
                break;
            case ScimEqualityFilter { Path: { SchemaUrn: null, SubAttribute: null } path } when attribute.FindSubAttribute(path.Name) is not null:
                break;
            default:
                throw ScimException.InvalidPath($"The value filter in '{text}' must compare sub-attributes of '{attribute.Name}'.");
        }
    }

    private static void Remove(JsonObject resource, Target target)
    {
        string name = target.Attribute.Name;
        if (target.Path.ValueFilter is null)
        {
            if (target.SubAttribute is null)
            {
                resource.Remove(name);
            }
            else if (resource[name] is JsonObject parent)
            {
                parent.Remove(target.SubAttribute.Name);
                RemoveIfEmpty(resource, name);
            }

            return;
        }

        if (resource[name] is not JsonArray values)
        {
            return;
        }

        foreach (var match in FindMatches(values, target))
        {
            if (target.SubAttribute is null)
            {
                values.Remove(match);
            }
            else
            {
                match.Remove(target.SubAttribute.Name);
            }
        }

        RemoveIfEmpty(resource, name);
    }

    private static void AddOrReplace(JsonObject resource, Target target, JsonNode? value, bool isReplace)
    {
        var attribute = target.Attribute;
        if (target.Path.ValueFilter is not null)
        {
            ApplyToMatches(resource, target, value, isReplace);
            return;
        }

        if (target.SubAttribute is { } sub)
        {
            if (resource[attribute.Name] is not JsonObject parent)
            {
                parent = ScimJson.CreateObject();
                ScimJson.SetProperty(resource, attribute.Name, parent);
            }

            SetOrRemove(parent, sub.Name, ScimValueCoercion.CoerceSimple(sub, value, target.Text));
            RemoveIfEmpty(resource, attribute.Name);
            return;
        }

        SetAttribute(resource, attribute, value, isReplace, target.Text);
    }

    private static void SetAttribute(JsonObject resource, ScimAttributeDefinition attribute, JsonNode? value, bool isReplace, string path)
    {
        if (value is null)
        {
            if (isReplace)
            {
                resource.Remove(attribute.Name);
            }

            return;
        }

        if (attribute.MultiValued)
        {
            SetMultiValued(resource, attribute, value, isReplace, path);
            return;
        }

        if (attribute.IsComplex)
        {
            var source = ScimValueCoercion.CoerceComplex(attribute, value, path)!;
            if (resource[attribute.Name] is not JsonObject existing)
            {
                existing = ScimJson.CreateObject();
                ScimJson.SetProperty(resource, attribute.Name, existing);
            }

            Merge(existing, source);
            RemoveIfEmpty(resource, attribute.Name);
            return;
        }

        SetOrRemove(resource, attribute.Name, ScimValueCoercion.CoerceSimple(attribute, value, path));
    }

    private static void SetMultiValued(JsonObject resource, ScimAttributeDefinition attribute, JsonNode value, bool isReplace, string path)
    {
        var items = ScimValueCoercion.CoerceMulti(attribute, value, path);
        if (isReplace)
        {
            if (items.Count == 0)
            {
                resource.Remove(attribute.Name);
                return;
            }

            var replaced = new JsonArray([.. items]);
            ScimJson.SetProperty(resource, attribute.Name, replaced);
            EnsureSinglePrimary(replaced, items.OfType<JsonObject>().LastOrDefault(IsPrimary));
            return;
        }

        if (items.Count == 0)
        {
            return;
        }

        var values = GetOrCreateArray(resource, attribute);
        var index = IndexByValue(values, attribute);
        JsonObject? preferred = null;
        foreach (var item in items)
        {
            var element = AppendOrMerge(values, index, attribute, item);
            if (element is not null && IsPrimary(element))
            {
                preferred = element;
            }
        }

        EnsureSinglePrimary(values, preferred);
    }

    private static void ApplyToMatches(JsonObject resource, Target target, JsonNode? value, bool isReplace)
    {
        var attribute = target.Attribute;
        var values = resource[attribute.Name] as JsonArray;
        var matches = values is null ? [] : FindMatches(values, target);
        if (matches.Count == 0)
        {
            if (isReplace)
            {
                throw ScimException.NoTarget($"No value of '{attribute.Name}' matches the filter in '{target.Text}'.");
            }

            var created = CreateFromFilter(target.Path.ValueFilter!, attribute, target.Text)
                ?? throw ScimException.NoTarget($"No value of '{attribute.Name}' matches the filter in '{target.Text}', and the filter does not describe a new value.");
            values = GetOrCreateArray(resource, attribute);
            values.Add(created);
            matches = [created];
        }

        foreach (var match in matches)
        {
            if (target.SubAttribute is { } sub)
            {
                SetOrRemove(match, sub.Name, ScimValueCoercion.CoerceSimple(sub, value, target.Text));
            }
            else
            {
                Merge(match, ScimValueCoercion.CoerceComplex(attribute, value, target.Text)!);
            }
        }

        EnsureSinglePrimary(values!, matches.LastOrDefault(IsPrimary));
        RemoveIfEmpty(resource, attribute.Name);
    }

    private static JsonObject? CreateFromFilter(ScimFilter filter, ScimAttributeDefinition attribute, string text)
    {
        var element = ScimJson.CreateObject();
        return Fill(filter) ? element : null;

        bool Fill(ScimFilter current)
        {
            switch (current)
            {
                case ScimAndFilter and:
                    return Fill(and.Left) && Fill(and.Right);
                case ScimEqualityFilter equality when equality.Value.Kind != ScimFilterValueKind.Null
                    && attribute.FindSubAttribute(equality.Path.Name) is { } sub:
                    ScimJson.SetProperty(element, sub.Name, ScimValueCoercion.CoerceSimple(sub, equality.Value.ToJsonNode(), text));
                    return true;
                default:
                    return false;
            }
        }
    }

    private static List<JsonObject> FindMatches(JsonArray values, Target target) =>
        [.. values.OfType<JsonObject>().Where(v => ScimFilterEvaluator.MatchesValue(target.Path.ValueFilter!, v, target.Attribute))];

    /// <summary>
    /// Complex values by their string <c>value</c> sub-attribute (first one wins), so adding many members stays linear.
    /// </summary>
    private static Dictionary<string, JsonObject> IndexByValue(JsonArray values, ScimAttributeDefinition attribute)
    {
        var index = new Dictionary<string, JsonObject>(IsCaseExactValue(attribute) ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        foreach (var value in values.OfType<JsonObject>())
        {
            if (ScimJson.GetString(value[ScimAttributeNames.Value]) is { } key)
            {
                index.TryAdd(key, value);
            }
        }

        return index;
    }

    private static bool IsCaseExactValue(ScimAttributeDefinition attribute) =>
        attribute.FindSubAttribute(ScimAttributeNames.Value)?.CaseExact ?? false;

    private static JsonObject? AppendOrMerge(JsonArray values, Dictionary<string, JsonObject> index, ScimAttributeDefinition attribute, JsonNode item)
    {
        if (item is not JsonObject obj)
        {
            if (!values.Any(v => JsonNode.DeepEquals(v, item)))
            {
                values.Add(item);
            }

            return null;
        }

        var itemValue = obj[ScimAttributeNames.Value];
        string? key = ScimJson.GetString(itemValue);
        var existing = (itemValue, key) switch
        {
            (null, _) => values.OfType<JsonObject>().FirstOrDefault(v => JsonNode.DeepEquals(v, obj)),
            (_, not null) => index.GetValueOrDefault(key),
            _ => values.OfType<JsonObject>().FirstOrDefault(v => SameValue(v[ScimAttributeNames.Value], itemValue, IsCaseExactValue(attribute))),
        };

        if (existing is null)
        {
            values.Add(obj);
            if (key is not null)
            {
                index.TryAdd(key, obj);
            }

            return obj;
        }

        // Same value already present: update its other sub-attributes, keep the stored "value" as is.
        obj.Remove(ScimAttributeNames.Value);
        Merge(existing, obj);
        return existing;
    }

    private static bool SameValue(JsonNode? left, JsonNode? right, bool caseExact)
    {
        string? leftText = ScimJson.GetString(left);
        string? rightText = ScimJson.GetString(right);
        if (leftText is not null && rightText is not null)
        {
            return string.Equals(leftText, rightText, caseExact ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        }

        return JsonNode.DeepEquals(left, right);
    }

    private static void EnsureSinglePrimary(JsonArray values, JsonObject? preferred)
    {
        var primaries = values.OfType<JsonObject>().Where(IsPrimary).ToList();
        if (primaries.Count <= 1)
        {
            return;
        }

        var keep = preferred is not null && primaries.Contains(preferred) ? preferred : primaries[^1];
        foreach (var other in primaries.Where(p => !ReferenceEquals(p, keep)))
        {
            other[ScimAttributeNames.Primary] = false;
        }
    }

    private static bool IsPrimary(JsonObject value) => ScimJson.GetBoolean(value[ScimAttributeNames.Primary]) == true;

    private static void Merge(JsonObject target, JsonObject source)
    {
        foreach (var (key, value) in source)
        {
            if (value is null)
            {
                target.Remove(key);
            }
            else
            {
                ScimJson.SetProperty(target, key, value.DeepClone());
            }
        }
    }

    private static JsonArray GetOrCreateArray(JsonObject resource, ScimAttributeDefinition attribute)
    {
        if (resource[attribute.Name] is JsonArray values)
        {
            return values;
        }

        values = [];
        ScimJson.SetProperty(resource, attribute.Name, values);
        return values;
    }

    private static void SetOrRemove(JsonObject target, string name, JsonNode? value)
    {
        if (value is null)
        {
            target.Remove(name);
        }
        else
        {
            ScimJson.SetProperty(target, name, value);
        }
    }

    private static void RemoveIfEmpty(JsonObject resource, string name)
    {
        if (resource[name] is JsonObject { Count: 0 } or JsonArray { Count: 0 })
        {
            resource.Remove(name);
        }
    }

    private sealed record Target(ScimPatchPath Path, ScimAttributeDefinition Attribute, ScimAttributeDefinition? SubAttribute, string Text);
}
