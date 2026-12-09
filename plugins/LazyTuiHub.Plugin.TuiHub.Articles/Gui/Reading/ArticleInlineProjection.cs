using System.Text;
using AngleSharp.Dom;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal static class ArticleInlineProjection
{
    public static IReadOnlyList<ArticleRun> Project(IEnumerable<INode> nodes, Uri? baseUri, ArticleRun? style = null)
    {
        var result = new List<ArticleRun>();
        Collect(nodes, baseUri, style, result);
        if (!result.Any(run => !string.IsNullOrWhiteSpace(run.Text)))
            return [];
        if (result.Count > 0)
            result[0] = result[0] with { Text = result[0].Text.TrimStart(' ') };
        if (result.Count > 0)
            result[^1] = result[^1] with { Text = result[^1].Text.TrimEnd(' ') };
        return result.Where(run => run.Text.Length > 0).ToArray();
    }

    private static void Collect(IEnumerable<INode> nodes, Uri? baseUri, ArticleRun? style, List<ArticleRun> result)
    {
        foreach (var node in nodes)
        {
            if (node is IText text)
            {
                var value = CollapseWhitespace(text.Data);
                if (value.Length > 0)
                    result.Add((style ?? new ArticleRun(string.Empty)) with { Text = value });
            }
            else if (node is IElement element && element.LocalName is not "img")
            {
                var next = style ?? new ArticleRun(string.Empty);
                next = element.LocalName switch
                {
                    "strong" or "b" => next with { Bold = true },
                    "em" or "i" => next with { Italic = true },
                    "code" => next with { Code = true },
                    "a" => next with { Link = HtmlArticleSanitizer.HttpUri(element.GetAttribute("href"), baseUri) },
                    _ => next,
                };
                if (element.LocalName is "br")
                    result.Add(next with { Text = "\n" });
                else
                    Collect(element.ChildNodes, baseUri, next, result);
            }
        }
    }

    private static string CollapseWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        var inSpace = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!inSpace)
                {
                    builder.Append(' ');
                    inSpace = true;
                }
            }
            else
            {
                builder.Append(ch);
                inSpace = false;
            }
        }
        return builder.ToString();
    }
}
