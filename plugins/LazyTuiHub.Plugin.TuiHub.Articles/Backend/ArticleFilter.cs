using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Grpc.Core;
using LazyTuiHub.Api;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal static partial class ArticleFilter
{
    private const string Quoted = """("(?:[^"\\]|\\.)*")""";

    public static ArticleQuery Parse(string filter)
    {
        var result = new ArticleQuery();
        var rest = filter.Trim();
        while (rest.Length > 0)
        {
            var match = Predicate().Match(rest);
            if (!match.Success)
                throw InvalidFilter();
            var value = match.Groups["value"].Value;
            try
            {
                result = match.Groups["field"].Value switch
                {
                    "read" when result.Read is null => result with { Read = value is "true" },
                    "source" when result.Source is null => result with
                    {
                        Source = JsonSerializer.Deserialize<string>(value),
                    },
                    "publish_time"
                        when result.Since is null
                            && DateTimeOffset.TryParse(
                                JsonSerializer.Deserialize<string>(value),
                                CultureInfo.InvariantCulture,
                                DateTimeStyles.RoundtripKind,
                                out var since
                            ) => result with
                    {
                        Since = since.ToString("O", CultureInfo.InvariantCulture),
                    },
                    "" when result.Text is null => result with { Text = JsonSerializer.Deserialize<string>(value) },
                    _ => throw InvalidFilter(),
                };
            }
            catch (JsonException)
            {
                throw InvalidFilter();
            }
            rest = rest[match.Length..];
        }
        return result;
    }

    [GeneratedRegex(
        @"^(?:(?<field>read)\s*=\s*(?<value>true|false)|(?:(?<field>source)\s*=\s*|(?<field>publish_time)\s*>=\s*)?(?<value>"
            + Quoted
            + @"))(?:\s+AND\s+|\z)",
        RegexOptions.NonBacktracking | RegexOptions.ExplicitCapture
    )]
    private static partial Regex Predicate();

    private static RpcException InvalidFilter() =>
        RpcErrors.Create(StatusCode.InvalidArgument, "INVALID_FILTER", "Invalid article filter.");
}
