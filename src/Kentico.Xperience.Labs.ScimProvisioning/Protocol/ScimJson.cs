using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol;

/// <summary>
/// Shared JSON settings and helpers. SCIM attribute names are case-insensitive (RFC 7643 §2.1),
/// so every <see cref="JsonObject"/> the protocol layer creates looks up properties case-insensitively.
/// </summary>
internal static class ScimJson
{
    /// <summary>
    /// Node options for case-insensitive property lookup.
    /// </summary>
    public static JsonNodeOptions NodeOptions { get; } = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Serializer options for SCIM DTOs: camelCase names, nulls omitted, case-insensitive reads.
    /// </summary>
    public static JsonSerializerOptions SerializerOptions { get; } = CreateSerializerOptions();

    /// <summary>
    /// Options for writing response bodies: compact, and without escaping non-ASCII characters (<c>é</c> stays <c>é</c>).
    /// Quotes, backslashes, and control characters are still escaped.
    /// </summary>
    public static JsonSerializerOptions WriterOptions { get; } = CreateWriterOptions();

    /// <summary>
    /// Writes a response body with <see cref="WriterOptions"/>.
    /// </summary>
    public static string Serialize(JsonNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return node.ToJsonString(WriterOptions);
    }

    /// <summary>
    /// Formats a string as a JSON string literal (quoted, with <c>"</c> and <c>\</c> escaped), for building filters and paths.
    /// </summary>
    public static string ToStringLiteral(string value) => JsonSerializer.Serialize(value, WriterOptions);

    /// <summary>
    /// Creates an empty case-insensitive JSON object.
    /// </summary>
    public static JsonObject CreateObject() => new(NodeOptions);

    /// <summary>
    /// Parses a request body that must be a JSON object.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidSyntax</c> when the text is not a JSON object.</exception>
    public static JsonObject ParseObject(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            return AsObject(JsonNode.Parse(json, NodeOptions));
        }
        catch (JsonException ex)
        {
            throw ScimException.InvalidSyntax($"The request body is not valid JSON: {ex.Message}");
        }
    }

    /// <summary>
    /// Reads a request body stream that must contain a JSON object.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidSyntax</c> when the body is not a JSON object.</exception>
    public static async Task<JsonObject> ParseObjectAsync(Stream utf8Json, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(utf8Json);

        try
        {
            var node = await JsonNode.ParseAsync(utf8Json, NodeOptions, cancellationToken: cancellationToken).ConfigureAwait(false);
            return AsObject(node);
        }
        catch (JsonException ex)
        {
            throw ScimException.InvalidSyntax($"The request body is not valid JSON: {ex.Message}");
        }
    }

    /// <summary>
    /// Deep-copies a node into a tree whose objects look up properties case-insensitively.
    /// </summary>
    public static JsonNode? Clone(JsonNode? node) => node is null ? null : Materialize(JsonNode.Parse(node.ToJsonString(), NodeOptions));

    /// <summary>
    /// Deep-copies an object into a case-insensitive tree.
    /// </summary>
    public static JsonObject CloneObject(JsonObject value) => (JsonObject)Clone(value)!;

    /// <summary>
    /// Serializes a DTO into a case-insensitive JSON object.
    /// </summary>
    public static JsonObject ToJsonObject<T>(T value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);
        return (JsonObject)Materialize(JsonNode.Parse(bytes, NodeOptions))!;
    }

    /// <summary>
    /// Deserializes a JSON object into a DTO.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidValue</c> when a value has the wrong JSON type.</exception>
    public static T FromJsonObject<T>(JsonObject value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);

        try
        {
            return value.Deserialize<T>(SerializerOptions)
                ?? throw ScimException.InvalidValue("The resource is empty.");
        }
        catch (JsonException ex)
        {
            throw ScimException.InvalidValue($"The resource contains a value of the wrong type: {ex.Message}");
        }
    }

    /// <summary>
    /// Creates a JSON string value.
    /// </summary>
    public static JsonValue String(string value) => JsonValue.Create(value);

    /// <summary>
    /// Returns the string content of a JSON string value, or <see langword="null"/>.
    /// </summary>
    public static string? GetString(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    /// <summary>
    /// Returns the value of a JSON boolean, or <see langword="null"/>.
    /// </summary>
    public static bool? GetBoolean(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? value.GetValue<bool>() : null;

    /// <summary>
    /// Sets a property, storing it under <paramref name="name"/> exactly even when the object already
    /// has the property under a different letter case.
    /// </summary>
    public static void SetProperty(JsonObject target, string name, JsonNode? value)
    {
        int index = target.IndexOf(name);
        if (index < 0)
        {
            target.Add(name, value);
        }
        else
        {
            target.SetAt(index, name, value);
        }
    }

    private static JsonObject AsObject(JsonNode? node)
    {
        if (node is not JsonObject obj)
        {
            throw ScimException.InvalidSyntax("The request body must be a JSON object.");
        }

        return (JsonObject)Materialize(obj)!;
    }

    /// <summary>
    /// Forces lazy JSON nodes to build their property maps, so duplicate property names (which can differ only by case)
    /// fail here with a SCIM error rather than later inside the PATCH engine.
    /// </summary>
    private static JsonNode? Materialize(JsonNode? node)
    {
        try
        {
            Walk(node);
        }
        catch (ArgumentException ex)
        {
            throw ScimException.InvalidSyntax($"The request body contains duplicate attributes: {ex.Message}");
        }

        return node;

        static void Walk(JsonNode? current)
        {
            switch (current)
            {
                case JsonObject obj:
                    foreach (var property in obj)
                    {
                        Walk(property.Value);
                    }

                    break;
                case JsonArray array:
                    foreach (var item in array)
                    {
                        Walk(item);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static JsonSerializerOptions CreateWriterOptions()
    {
        var options = new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        options.MakeReadOnly();
        return options;
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        options.MakeReadOnly();
        return options;
    }
}
