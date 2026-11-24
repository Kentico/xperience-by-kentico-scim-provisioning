namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;

/// <summary>Attribute data type (RFC 7643 §2.3).</summary>
internal enum ScimAttributeType
{
    String,
    Boolean,
    Decimal,
    Integer,
    DateTime,
    Binary,
    Reference,
    Complex,
}

/// <summary>Attribute mutability (RFC 7643 §7).</summary>
internal enum ScimMutability
{
    ReadWrite,
    ReadOnly,
    Immutable,
    WriteOnly,
}

/// <summary>When an attribute is returned (RFC 7643 §7).</summary>
internal enum ScimReturned
{
    Default,
    Always,
    Never,
    Request,
}

/// <summary>Attribute uniqueness (RFC 7643 §7).</summary>
internal enum ScimUniqueness
{
    None,
    Server,
    Global,
}

/// <summary>
/// Definition of one attribute or sub-attribute. The single source for the PATCH engine (mutability, types),
/// the filter evaluator (<see cref="CaseExact"/>), projection (<see cref="Returned"/>), and the <c>/Schemas</c> document.
/// </summary>
internal sealed class ScimAttributeDefinition
{
    /// <summary>Canonical attribute name (as written in responses).</summary>
    public required string Name { get; init; }

    public ScimAttributeType Type { get; init; } = ScimAttributeType.String;

    public bool MultiValued { get; init; }

    public string Description { get; init; } = string.Empty;

    public bool Required { get; init; }

    /// <summary>Whether string comparison is case-sensitive. RFC 7643 default is <see langword="false"/>.</summary>
    public bool CaseExact { get; init; }

    public ScimMutability Mutability { get; init; } = ScimMutability.ReadWrite;

    public ScimReturned Returned { get; init; } = ScimReturned.Default;

    public ScimUniqueness Uniqueness { get; init; } = ScimUniqueness.None;

    public IReadOnlyList<string> CanonicalValues { get; init; } = [];

    public IReadOnlyList<string> ReferenceTypes { get; init; } = [];

    public IReadOnlyList<ScimAttributeDefinition> SubAttributes { get; init; } = [];

    /// <summary>
    /// Common attribute (<c>id</c>, <c>externalId</c>, <c>meta</c>; RFC 7643 §3.1): part of every resource but not listed in <c>/Schemas</c>.
    /// </summary>
    public bool IsCommon { get; init; }

    public bool IsReadOnly => Mutability == ScimMutability.ReadOnly;

    public bool IsComplex => Type == ScimAttributeType.Complex;

    /// <summary>
    /// Finds a sub-attribute by name, ignoring case.
    /// </summary>
    public ScimAttributeDefinition? FindSubAttribute(string name) =>
        SubAttributes.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// RFC 7643 §7 names of the schema enumerations, as written in <c>/Schemas</c>.
/// </summary>
internal static class ScimSchemaEnumNames
{
    public static string ToScimName(this ScimAttributeType type) => type switch
    {
        ScimAttributeType.String => "string",
        ScimAttributeType.Boolean => "boolean",
        ScimAttributeType.Decimal => "decimal",
        ScimAttributeType.Integer => "integer",
        ScimAttributeType.DateTime => "dateTime",
        ScimAttributeType.Binary => "binary",
        ScimAttributeType.Reference => "reference",
        ScimAttributeType.Complex => "complex",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public static string ToScimName(this ScimMutability mutability) => mutability switch
    {
        ScimMutability.ReadWrite => "readWrite",
        ScimMutability.ReadOnly => "readOnly",
        ScimMutability.Immutable => "immutable",
        ScimMutability.WriteOnly => "writeOnly",
        _ => throw new ArgumentOutOfRangeException(nameof(mutability)),
    };

    public static string ToScimName(this ScimReturned returned) => returned switch
    {
        ScimReturned.Default => "default",
        ScimReturned.Always => "always",
        ScimReturned.Never => "never",
        ScimReturned.Request => "request",
        _ => throw new ArgumentOutOfRangeException(nameof(returned)),
    };

    public static string ToScimName(this ScimUniqueness uniqueness) => uniqueness switch
    {
        ScimUniqueness.None => "none",
        ScimUniqueness.Server => "server",
        ScimUniqueness.Global => "global",
        _ => throw new ArgumentOutOfRangeException(nameof(uniqueness)),
    };
}
