using System.Globalization;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// Pagination parameters (RFC 7644 §3.4.2.4): 1-based <see cref="StartIndex"/> and page size <see cref="Count"/>.
/// </summary>
/// <param name="StartIndex">1-based index of the first result.</param>
/// <param name="Count">Maximum number of results on the page (0 returns only <c>totalResults</c>).</param>
internal readonly record struct ScimPagination(int StartIndex, int Count)
{
    /// <summary>
    /// Server maximum page size, also declared as <c>filter.maxResults</c> in <c>/ServiceProviderConfig</c>.
    /// </summary>
    public const int MaxCount = 100;

    /// <summary>
    /// Number of results to skip (<c>StartIndex - 1</c>).
    /// </summary>
    public int Skip => StartIndex - 1;

    /// <summary>
    /// Applies the RFC rules: <c>startIndex</c> below 1 → 1; <c>count</c> missing → <paramref name="maxCount"/>,
    /// negative → 0, above <paramref name="maxCount"/> → <paramref name="maxCount"/>.
    /// </summary>
    public static ScimPagination Create(int? startIndex, int? count, int maxCount = MaxCount) =>
        new(Math.Max(1, startIndex ?? 1), Math.Clamp(count ?? maxCount, 0, maxCount));

    /// <summary>
    /// Parses the raw query string values.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c> when a value is not an integer.</exception>
    public static ScimPagination Parse(string? startIndex, string? count, int maxCount = MaxCount) =>
        Create(ParseInteger(startIndex, "startIndex"), ParseInteger(count, "count"), maxCount);

    private static int? ParseInteger(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!long.TryParse(value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed))
        {
            throw ScimException.InvalidValue($"The '{name}' parameter must be an integer.");
        }

        return (int)Math.Clamp(parsed, int.MinValue, int.MaxValue);
    }
}
