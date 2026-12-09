using System.Text;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Games;

// Steam library import and rules-based discovery apply different criteria to the same ACF fields.
public static partial class SteamAppState
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static IReadOnlyDictionary<string, string>? Read(string path)
    {
        try
        {
            var text = Utf8.GetString(File.ReadAllBytes(path));
            using var tokens = Tokens(text).GetEnumerator();
            string? Next() => tokens.MoveNext() ? tokens.Current : null;
            if (!string.Equals(Next(), "AppState", StringComparison.OrdinalIgnoreCase) || Next() is not "{")
                return null;

            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (Next() is { } key && key is not "{")
            {
                if (key is "}")
                    return fields;
                var value = Next();
                if (value is null or "}")
                    return null;
                if (value is not "{")
                    fields[key] = value;
                else if (!SkipGroup(tokens))
                    return null;
            }
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
        return null;
    }

    public static IReadOnlyList<string> ReadLibraryPaths(string path)
    {
        var paths = new List<string>();
        var parents = new List<string>();
        string? pending = null;
        foreach (var token in Tokens(Utf8.GetString(File.ReadAllBytes(path))))
        {
            if (token is "{")
            {
                if (pending is null)
                    return paths;
                parents.Add(pending);
                pending = null;
            }
            else if (token is "}")
            {
                if (parents.Count == 0 || pending is not null)
                    return paths;
                parents.RemoveAt(parents.Count - 1);
            }
            else if (pending is null)
            {
                pending = token;
            }
            else
            {
                if (
                    parents.Count > 0
                    && string.Equals(parents[0], "libraryfolders", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(pending, "path", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(token)
                )
                    paths.Add(token);
                pending = null;
            }
        }
        return paths;
    }

    private static bool SkipGroup(IEnumerator<string> tokens)
    {
        var depth = 1;
        while (tokens.MoveNext())
        {
            if (tokens.Current is "{")
                depth++;
            else if (tokens.Current is "}" && --depth == 0)
                return true;
        }
        return false;
    }

    private static IEnumerable<string> Tokens(string text)
    {
        var index = text.StartsWith('\uFEFF') ? 1 : 0;
        for (var token = TokenPattern().Match(text, index); token.Success; token = token.NextMatch())
        {
            if (index != token.Index)
                yield break;
            index += token.Length;
            var first = text[token.Index];
            if (char.IsWhiteSpace(first) || token.Value.StartsWith("//", StringComparison.Ordinal))
                continue;
            yield return first == '"' ? Unquote(token.Value) : token.Value;
        }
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
