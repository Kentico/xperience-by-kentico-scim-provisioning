using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

/// <summary>
/// One equality condition of a list filter, with the attribute path in canonical form
/// (<c>userName</c>, <c>externalId</c>, <c>displayName</c>, <c>emails.value</c>, <c>name.givenName</c>, ...).
/// </summary>
/// <param name="AttributePath">Canonical attribute path without URN.</param>
/// <param name="Value">Compared value.</param>
/// <param name="CaseExact">Whether the attribute compares strings case-sensitively.</param>
internal sealed record ScimEqualityTerm(string AttributePath, ScimFilterValue Value, bool CaseExact);

/// <summary>
/// Turns a list filter into equality terms that slice 3 translates into a database query.
/// </summary>
internal static class ScimFilterTranslator
{
    /// <summary>
    /// Parses a <c>filter</c> query parameter into equality terms joined by <c>and</c>.
    /// Returns an empty list for a missing or blank filter.
    /// </summary>
    /// <remarks>
    /// <c>emails[type eq "work" and value eq "x"]</c> becomes two terms (<c>emails.type</c>, <c>emails.value</c>);
    /// the link between them (same email entry) is not kept. <c>emails eq "x"</c> becomes <c>emails.value</c>.
    /// The caller rejects terms on attributes it cannot query with <see cref="ScimException.InvalidFilter"/>.
    /// </remarks>
    /// <exception cref="ScimException">400 <c>invalidFilter</c> on syntax errors, unsupported operators, or unknown attributes.</exception>
    public static IReadOnlyList<ScimEqualityTerm> ParseEqualityTerms(string? filter, ScimResourceSchema schema) =>
        string.IsNullOrWhiteSpace(filter) ? [] : ToEqualityTerms(ScimFilterParser.Parse(filter), schema);

    /// <summary>
    /// Flattens a parsed filter into equality terms joined by <c>and</c>.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidFilter</c> for unknown attributes.</exception>
    public static IReadOnlyList<ScimEqualityTerm> ToEqualityTerms(ScimFilter filter, ScimResourceSchema schema)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(schema);

        var terms = new List<ScimEqualityTerm>();
        Collect(filter, schema, null, terms);
        return terms;
    }

    private static void Collect(ScimFilter filter, ScimResourceSchema schema, ScimAttributeDefinition? parent, List<ScimEqualityTerm> terms)
    {
        switch (filter)
        {
            case ScimAndFilter and:
                Collect(and.Left, schema, parent, terms);
                Collect(and.Right, schema, parent, terms);
                break;
            case ScimValuePathFilter valuePath:
                var attribute = schema.FindAttribute(valuePath.Path.SchemaUrn, valuePath.Path.Name);
                if (attribute is not { IsComplex: true, MultiValued: true })
                {
                    throw ScimException.InvalidFilter($"'{valuePath.Path}' is not a multi-valued complex attribute.");
                }

                Collect(valuePath.Filter, schema, attribute, terms);
                break;
            case ScimEqualityFilter equality:
                terms.Add(parent is null ? ToTerm(equality, schema) : ToValueTerm(equality, parent));
                break;
            default:
                throw ScimException.InvalidFilter($"Unsupported filter '{filter}'.");
        }
    }

    private static ScimEqualityTerm ToTerm(ScimEqualityFilter filter, ScimResourceSchema schema)
    {
        var attribute = schema.FindAttribute(filter.Path.SchemaUrn, filter.Path.Name)
            ?? throw ScimException.InvalidFilter($"Unknown attribute '{filter.Path}'.");

        string? subName = filter.Path.SubAttribute;
        if (subName is null && attribute is { IsComplex: true, MultiValued: true })
        {
            subName = ScimAttributeNames.Value;
        }

        if (subName is null)
        {
            if (attribute.IsComplex)
            {
                throw ScimException.InvalidFilter($"'{attribute.Name}' is a complex attribute; filter on one of its sub-attributes.");
            }

            return new ScimEqualityTerm(attribute.Name, filter.Value, attribute.CaseExact);
        }

        var sub = attribute.FindSubAttribute(subName)
            ?? throw ScimException.InvalidFilter($"Unknown attribute '{filter.Path}'.");

        return new ScimEqualityTerm($"{attribute.Name}.{sub.Name}", filter.Value, sub.CaseExact);
    }

    private static ScimEqualityTerm ToValueTerm(ScimEqualityFilter filter, ScimAttributeDefinition parent)
    {
        var sub = (filter.Path.SubAttribute is null && filter.Path.SchemaUrn is null ? parent.FindSubAttribute(filter.Path.Name) : null)
            ?? throw ScimException.InvalidFilter($"Unknown attribute '{parent.Name}.{filter.Path}'.");

        return new ScimEqualityTerm($"{parent.Name}.{sub.Name}", filter.Value, sub.CaseExact);
    }
}
