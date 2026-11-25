using System.Globalization;
using System.Text;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Patch;

namespace Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;

/// <summary>
/// Parses SCIM filters (RFC 7644 §3.4.2.2) and PATCH paths (RFC 7644 §3.5.2).
/// Supports <c>eq</c>, <c>and</c>, and one level of value path (<c>emails[type eq "work"]</c>): what Okta and Entra send.
/// Every other operator (<c>ne co sw ew gt ge lt le pr or not</c>) and grouping parentheses fail with 400 <c>invalidFilter</c>.
/// Input is capped at <see cref="MaxLength"/> characters and <see cref="MaxAndOperators"/> <c>and</c> operators,
/// so parsing and every walk of the result stay shallow.
/// Operators, keywords, and attribute names are case-insensitive.
/// </summary>
internal static class ScimFilterParser
{
    /// <summary>
    /// Longest filter or PATCH path accepted, in characters.
    /// </summary>
    public const int MaxLength = 512;

    /// <summary>
    /// Most <c>and</c> operators accepted in one filter or PATCH path.
    /// </summary>
    public const int MaxAndOperators = 3;

    private static readonly HashSet<string> unsupportedComparisons = new(StringComparer.OrdinalIgnoreCase)
    {
        "ne", "co", "sw", "ew", "gt", "ge", "lt", "le", "pr",
    };

    /// <summary>
    /// Parses a <c>filter</c> query parameter.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidFilter</c> on syntax errors or unsupported operators.</exception>
    public static ScimFilter Parse(string filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        EnsureLength(filter, "filter", ScimException.InvalidFilter);

        var parser = new Parser(Lexer.Tokenize(filter, ScimException.InvalidFilter), ScimException.InvalidFilter);
        var result = parser.ParseFilter(insideValuePath: false);
        parser.ExpectEnd();
        return result;
    }

    /// <summary>
    /// Parses a PATCH operation <c>path</c>.
    /// </summary>
    /// <exception cref="ScimException">400 <c>invalidPath</c> on syntax errors; 400 <c>invalidFilter</c> for unsupported operators in a value filter.</exception>
    public static ScimPatchPath ParsePatchPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        EnsureLength(path, "path", ScimException.InvalidPath);

        var parser = new Parser(Lexer.Tokenize(path, ScimException.InvalidPath), ScimException.InvalidPath);
        var result = parser.ReadPatchPath();
        parser.ExpectEnd();
        return result;
    }

    private static void EnsureLength(string text, string name, Func<string, ScimException> error)
    {
        if (text.Length > MaxLength)
        {
            throw error($"The {name} is longer than {MaxLength} characters.");
        }
    }

    private enum TokenKind
    {
        Word,
        String,
        LeftParen,
        RightParen,
        LeftBracket,
        RightBracket,
        End,
    }

    private sealed record Token(TokenKind Kind, string Text, int Position)
    {
        public bool IsWord(string keyword) => Kind == TokenKind.Word && string.Equals(Text, keyword, StringComparison.OrdinalIgnoreCase);

        public string Describe() => Kind == TokenKind.End ? "end of input" : $"'{Text}' at position {Position + 1}";
    }

    private static class Lexer
    {
        public static List<Token> Tokenize(string text, Func<string, ScimException> error)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                switch (c)
                {
                    case '(':
                        tokens.Add(new Token(TokenKind.LeftParen, "(", i++));
                        break;
                    case ')':
                        tokens.Add(new Token(TokenKind.RightParen, ")", i++));
                        break;
                    case '[':
                        tokens.Add(new Token(TokenKind.LeftBracket, "[", i++));
                        break;
                    case ']':
                        tokens.Add(new Token(TokenKind.RightBracket, "]", i++));
                        break;
                    case '"':
                        tokens.Add(ReadString(text, ref i, error));
                        break;
                    default:
                        tokens.Add(ReadWord(text, ref i));
                        break;
                }
            }

            tokens.Add(new Token(TokenKind.End, string.Empty, text.Length));
            return tokens;
        }

        private static Token ReadWord(string text, ref int i)
        {
            int start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('(' or ')' or '[' or ']' or '"'))
            {
                i++;
            }

            return new Token(TokenKind.Word, text[start..i], start);
        }

        private static Token ReadString(string text, ref int i, Func<string, ScimException> error)
        {
            int start = i;
            i++;
            var value = new StringBuilder();
            while (i < text.Length)
            {
                char c = text[i++];
                if (c == '"')
                {
                    return new Token(TokenKind.String, value.ToString(), start);
                }

                if (c != '\\')
                {
                    value.Append(c);
                    continue;
                }

                if (i >= text.Length)
                {
                    break;
                }

                char escaped = text[i++];
                switch (escaped)
                {
                    case '"':
                    case '\\':
                    case '/':
                        value.Append(escaped);
                        break;
                    case 'b':
                        value.Append('\b');
                        break;
                    case 'f':
                        value.Append('\f');
                        break;
                    case 'n':
                        value.Append('\n');
                        break;
                    case 'r':
                        value.Append('\r');
                        break;
                    case 't':
                        value.Append('\t');
                        break;
                    case 'u' when i + 4 <= text.Length
                        && int.TryParse(text.AsSpan(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code):
                        value.Append((char)code);
                        i += 4;
                        break;
                    default:
                        throw error($"Invalid escape sequence '\\{escaped}' at position {i}.");
                }
            }

            throw error($"Unterminated string starting at position {start + 1}.");
        }
    }

    private sealed class Parser(List<Token> tokens, Func<string, ScimException> error)
    {
        private int index;
        private int andOperators;

        private Token Peek => tokens[index];

        private Token Next() => tokens[index++];

        public void ExpectEnd()
        {
            if (Peek.Kind != TokenKind.End)
            {
                throw error($"Unexpected {Peek.Describe()}.");
            }
        }

        public ScimPatchPath ReadPatchPath()
        {
            var token = Next();
            if (token.Kind != TokenKind.Word)
            {
                throw error($"Expected an attribute path but found {token.Describe()}.");
            }

            var attribute = ParseAttributePath(token);
            if (Peek.Kind != TokenKind.LeftBracket)
            {
                return new ScimPatchPath(attribute.SchemaUrn, attribute.Name, null, attribute.SubAttribute);
            }

            if (attribute.SubAttribute is not null || attribute.Name.Length == 0)
            {
                throw error($"A value filter cannot follow '{attribute}'.");
            }

            Next();
            var filter = ParseFilter(insideValuePath: true);
            Expect(TokenKind.RightBracket, "']'");

            string? subAttribute = null;
            if (Peek.Kind == TokenKind.Word && Peek.Text.StartsWith('.'))
            {
                var sub = Next();
                subAttribute = sub.Text[1..];
                if (!ScimAttributePath.IsAttributeName(subAttribute))
                {
                    throw error($"'{subAttribute}' is not a valid sub-attribute name.");
                }
            }

            return new ScimPatchPath(attribute.SchemaUrn, attribute.Name, filter, subAttribute);
        }

        public ScimFilter ParseFilter(bool insideValuePath)
        {
            var left = ParseUnary(insideValuePath);
            while (Peek.IsWord("and"))
            {
                Next();
                if (++andOperators > MaxAndOperators)
                {
                    throw ScimException.InvalidFilter($"A filter can combine at most {MaxAndOperators + 1} conditions with 'and'.");
                }

                left = new ScimAndFilter(left, ParseUnary(insideValuePath));
            }

            if (Peek.IsWord("or"))
            {
                throw Unsupported("or");
            }

            return left;
        }

        private ScimFilter ParseUnary(bool insideValuePath)
        {
            var token = Next();
            if (token.Kind == TokenKind.LeftParen)
            {
                throw ScimException.InvalidFilter("Grouping with parentheses is not supported.");
            }

            if (token.IsWord("not"))
            {
                throw Unsupported("not");
            }

            if (token.Kind != TokenKind.Word)
            {
                throw error($"Expected an attribute path but found {token.Describe()}.");
            }

            var path = ParseAttributePath(token);
            if (Peek.Kind == TokenKind.LeftBracket)
            {
                if (insideValuePath)
                {
                    throw error("Value filters cannot be nested.");
                }

                if (path.SubAttribute is not null || path.Name.Length == 0)
                {
                    throw error($"A value filter cannot follow '{path}'.");
                }

                Next();
                var inner = ParseFilter(insideValuePath: true);
                Expect(TokenKind.RightBracket, "']'");
                return new ScimValuePathFilter(path, inner);
            }

            var op = Next();
            if (op.IsWord("eq"))
            {
                return new ScimEqualityFilter(path, ParseValue());
            }

            if (op.Kind == TokenKind.Word && unsupportedComparisons.Contains(op.Text))
            {
                throw Unsupported(op.Text);
            }

            throw error($"Expected a comparison operator after '{path}' but found {op.Describe()}.");
        }

        private ScimFilterValue ParseValue()
        {
            var token = Next();
            if (token.Kind == TokenKind.String)
            {
                return ScimFilterValue.FromString(token.Text);
            }

            if (token.Kind == TokenKind.Word)
            {
                if (token.IsWord("true"))
                {
                    return ScimFilterValue.FromBoolean(true);
                }

                if (token.IsWord("false"))
                {
                    return ScimFilterValue.FromBoolean(false);
                }

                if (token.IsWord("null"))
                {
                    return ScimFilterValue.Null;
                }

                if (decimal.TryParse(token.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number))
                {
                    return ScimFilterValue.FromNumber(number);
                }
            }

            throw error($"Expected a comparison value but found {token.Describe()}.");
        }

        private ScimAttributePath ParseAttributePath(Token token) =>
            ScimAttributePath.TryParse(token.Text, out var path, out string? message)
                ? path
                : throw error(message);

        private void Expect(TokenKind kind, string description)
        {
            var token = Next();
            if (token.Kind != kind)
            {
                throw error($"Expected {description} but found {token.Describe()}.");
            }
        }

        private static ScimException Unsupported(string op) =>
            ScimException.InvalidFilter($"The '{op}' operator is not supported. Supported operators: 'eq' and 'and'.");
    }
}
