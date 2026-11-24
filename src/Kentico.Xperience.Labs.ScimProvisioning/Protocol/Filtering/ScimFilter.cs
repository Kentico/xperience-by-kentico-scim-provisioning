using System.Globalization;
using System.Text.Json.Nodes;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

/// <summary>
/// Filter AST (RFC 7644 §3.4.2.2), limited to what the provider supports: <c>eq</c>, <c>and</c>, grouping, and value paths.
/// Produced by <see cref="ScimFilterParser"/>.
/// </summary>
internal abstract record ScimFilter
{
    /// <summary>
    /// Whether a whole resource matches the filter (see <see cref="ScimFilterEvaluator"/>).
    /// </summary>
    public bool Matches(JsonObject resource, ScimResourceSchema schema) => ScimFilterEvaluator.Matches(this, resource, schema);
}

/// <summary>
/// <c>attrPath eq compValue</c>.
/// </summary>
internal sealed record ScimEqualityFilter(ScimAttributePath Path, ScimFilterValue Value) : ScimFilter
{
    public override string ToString() => $"{Path} eq {Value}";
}

/// <summary>
/// <c>left and right</c>.
/// </summary>
internal sealed record ScimAndFilter(ScimFilter Left, ScimFilter Right) : ScimFilter
{
    public override string ToString() => $"({Left}) and ({Right})";
}

/// <summary>
/// <c>attrPath[valFilter]</c>: matches when any value of the multi-valued attribute matches <see cref="Filter"/>,
/// whose paths are relative to the attribute (sub-attribute names).
/// </summary>
internal sealed record ScimValuePathFilter(ScimAttributePath Path, ScimFilter Filter) : ScimFilter
{
    public override string ToString() => $"{Path}[{Filter}]";
}

/// <summary>Kind of a filter comparison value.</summary>
internal enum ScimFilterValueKind
{
    Null,
    String,
    Boolean,
    Number,
}

/// <summary>
/// A comparison value in a filter: a JSON string, boolean, number, or <c>null</c>.
/// </summary>
internal sealed record ScimFilterValue(ScimFilterValueKind Kind, string? StringValue, bool? BooleanValue, decimal? NumberValue)
{
    public static ScimFilterValue Null { get; } = new(ScimFilterValueKind.Null, null, null, null);

    public static ScimFilterValue FromString(string value) => new(ScimFilterValueKind.String, value, null, null);

    public static ScimFilterValue FromBoolean(bool value) => new(ScimFilterValueKind.Boolean, null, value, null);

    public static ScimFilterValue FromNumber(decimal value) => new(ScimFilterValueKind.Number, null, null, value);

    /// <summary>
    /// The value as JSON.
    /// </summary>
    public JsonNode? ToJsonNode() => Kind switch
    {
        ScimFilterValueKind.String => JsonValue.Create(StringValue),
        ScimFilterValueKind.Boolean => JsonValue.Create(BooleanValue!.Value),
        ScimFilterValueKind.Number => JsonValue.Create(NumberValue!.Value),
        ScimFilterValueKind.Null => null,
        _ => null,
    };

    /// <summary>
    /// The value as filter literal (strings quoted and escaped).
    /// </summary>
    public override string ToString() => Kind switch
    {
        ScimFilterValueKind.String => ScimJson.ToStringLiteral(StringValue!),
        ScimFilterValueKind.Boolean => BooleanValue!.Value ? "true" : "false",
        ScimFilterValueKind.Number => NumberValue!.Value.ToString(CultureInfo.InvariantCulture),
        ScimFilterValueKind.Null => "null",
        _ => "null",
    };
}
