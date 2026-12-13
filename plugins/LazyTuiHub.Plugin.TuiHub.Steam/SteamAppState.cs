using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

// Steam library import and directory discovery apply different criteria to the same ACF fields.
internal static partial class SteamAppState
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static bool IsSafeInstallDirectoryName([NotNullWhen(true)] string? folder) =>
        !string.IsNullOrWhiteSpace(folder) && folder is not ("." or "..") && folder.IndexOfAny(['/', '\\']) < 0;

    public static IReadOnlyDictionary<string, string>? Read(string path)
    {
        try
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (depth, key, value) in ReadFields(path, "AppState"))
                if (depth == 1)
                    fields[key] = value;
            return fields;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    public static IReadOnlyList<string> ReadLibraryPaths(string path) =>
        ReadFields(path, "libraryfolders")
            .Where(field => field.Key.Equals("path", StringComparison.OrdinalIgnoreCase))
            .Select(field => field.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToArray();

    private static IEnumerable<(int Depth, string Key, string Value)> ReadFields(string path, string root)
    {
        string text;
        try
        {
            text = Utf8.GetString(File.ReadAllBytes(path));
        }
        catch (DecoderFallbackException error)
        {
            throw new InvalidDataException($"Invalid UTF-8 in {path}.", error);
        }

        using var tokens = Tokens(text, path).GetEnumerator();
        string? Next() => tokens.MoveNext() ? tokens.Current : null;
        if (!string.Equals(Next(), root, StringComparison.OrdinalIgnoreCase) || Next() is not "{")
            throw new InvalidDataException($"Missing {root} section in {path}.");

        var depth = 1;
        while (depth > 0 && Next() is { } key)
        {
            if (key is "}")
            {
                depth--;
                continue;
            }
            var value = Next();
            if (key is "{" || value is null or "}")
                throw new InvalidDataException($"Incomplete field in {path}.");
            if (value is "{")
                depth++;
            else
                yield return (depth, key, value);
        }
        if (depth != 0 || Next() is not null)
            throw new InvalidDataException($"Invalid {root} section in {path}.");
    }

    private static IEnumerable<string> Tokens(string text, string path)
    {
        var index = text.StartsWith('\uFEFF') ? 1 : 0;
        for (var token = TokenPattern().Match(text, index); token.Success; token = token.NextMatch())
        {
            if (index != token.Index)
                break;
            index += token.Length;
            var first = text[token.Index];
            if (char.IsWhiteSpace(first) || token.Value.StartsWith("//", StringComparison.Ordinal))
                continue;
            yield return first == '"' ? Unquote(token.Value) : token.Value;
        }
        if (index != text.Length)
            throw new InvalidDataException($"Invalid token in {path}.");
    }

    private static string Unquote(string token)
    {
        if (!token.Contains('\\', StringComparison.Ordinal))
            return token[1..^1];
        var result = new StringBuilder();
        var index = 1;
        while (index < token.Length - 1)
        {
            var c = token[index++];
            if (c == '\\')
                c = token[index++] switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    var escaped => escaped,
                };
            result.Append(c);
        }
        return result.ToString();
    }

    [GeneratedRegex(
        """\s+|//[^\n]*|[{}]|"(?:\\[\s\S]|[^"\\])*"|[^\s{}"]+""",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant
    )]
    private static partial Regex TokenPattern();
}
