namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// A SCIM protocol error. The SCIM endpoint filter turns it into an RFC 7644 §3.12 <c>Error</c> response
/// with <see cref="StatusCode"/>, <see cref="ScimType"/>, and <see cref="Detail"/>.
/// </summary>
public sealed class ScimException : Exception
{
    /// <summary>
    /// Creates a 500 error with a generic detail.
    /// </summary>
    public ScimException()
        : this(500, null, "An unexpected error occurred.")
    {
    }

    /// <summary>
    /// Creates a 500 error with the given detail.
    /// </summary>
    public ScimException(string message)
        : this(500, null, message)
    {
    }

    /// <summary>
    /// Creates a 500 error with the given detail and inner exception.
    /// </summary>
    public ScimException(string message, Exception innerException)
        : base(message, innerException) => StatusCode = 500;

    /// <summary>
    /// Creates an error with an HTTP status, an optional <c>scimType</c>, and a human-readable detail.
    /// </summary>
    public ScimException(int statusCode, string? scimType, string detail)
        : base(detail)
    {
        StatusCode = statusCode;
        ScimType = scimType;
    }

    /// <summary>
    /// HTTP status code of the response.
    /// </summary>
    public int StatusCode { get; }

    /// <summary>
    /// RFC 7644 <c>scimType</c> code (only used with 400 and 409), or <see langword="null"/>.
    /// </summary>
    public string? ScimType { get; }

    /// <summary>
    /// Human-readable error detail.
    /// </summary>
    public string Detail => Message;

    /// <summary>404: the resource does not exist (or is not managed by SCIM).</summary>
    public static ScimException NotFound(string detail = "Resource not found.") => new(404, null, detail);

    /// <summary>400 with an explicit <c>scimType</c>.</summary>
    public static ScimException BadRequest(string? scimType, string detail) => new(400, scimType, detail);

    /// <summary>409 <c>uniqueness</c>: a resource with the same unique attribute already exists.</summary>
    public static ScimException Conflict(string detail) => new(409, ScimErrorTypes.Uniqueness, detail);

    /// <summary>400 <c>invalidFilter</c>: the filter syntax is invalid or uses an unsupported operator.</summary>
    public static ScimException InvalidFilter(string detail) => BadRequest(ScimErrorTypes.InvalidFilter, detail);

    /// <summary>400 <c>invalidPath</c>: the PATCH path is invalid or names an unknown attribute.</summary>
    public static ScimException InvalidPath(string detail) => BadRequest(ScimErrorTypes.InvalidPath, detail);

    /// <summary>400 <c>invalidValue</c>: a value is missing, of the wrong type, or not allowed.</summary>
    public static ScimException InvalidValue(string detail) => BadRequest(ScimErrorTypes.InvalidValue, detail);

    /// <summary>400 <c>invalidSyntax</c>: the request body does not match the message schema.</summary>
    public static ScimException InvalidSyntax(string detail) => BadRequest(ScimErrorTypes.InvalidSyntax, detail);

    /// <summary>400 <c>mutability</c>: the request tries to change a read-only attribute (also used for the last-administrator rule).</summary>
    public static ScimException Mutability(string detail) => BadRequest(ScimErrorTypes.Mutability, detail);

    /// <summary>400 <c>noTarget</c>: the PATCH path did not select anything to operate on.</summary>
    public static ScimException NoTarget(string detail) => BadRequest(ScimErrorTypes.NoTarget, detail);

    /// <summary>400 <c>tooMany</c>: the query would return more results than the server allows.</summary>
    public static ScimException TooMany(string detail) => BadRequest(ScimErrorTypes.TooMany, detail);

    /// <summary>401: missing, invalid, revoked, or expired bearer token. The response also needs <c>WWW-Authenticate: Bearer</c>.</summary>
    public static ScimException Unauthorized(string detail = "Authorization failure.") => new(401, null, detail);

    /// <summary>403: the request is not allowed (for example, not sent over HTTPS).</summary>
    public static ScimException Forbidden(string detail) => new(403, null, detail);

    /// <summary>429: the per-token rate limit was exceeded. The response also needs <c>Retry-After</c>.</summary>
    public static ScimException TooManyRequests(string detail = "Too many requests.") => new(429, null, detail);

    /// <summary>501: the operation is not supported (for example, <c>/Me</c> or <c>/Bulk</c>).</summary>
    public static ScimException NotImplemented(string detail = "Not implemented.") => new(501, null, detail);

    /// <summary>
    /// Converts the exception to the SCIM <c>Error</c> response body.
    /// </summary>
    internal ScimError ToError() => new(StatusCode, ScimType, Detail);
}
