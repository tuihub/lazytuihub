using AngleSharp.Dom;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal static class ArticleInlineProjection
{
    public static IReadOnlyList<ArticleRun> Project(IEnumerable<INode> nodes, Uri? baseUri, ArticleRun? style = null)
    {
        var result = new List<ArticleRun>();
        foreach (var node in nodes)
        {
            if (node is IText text)
            {
                var value = text.Data.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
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
                    result.AddRange(Project(element.ChildNodes, baseUri, next));
            }
        }
        return result.Any(run => !string.IsNullOrWhiteSpace(run.Text)) ? result : [];
    }
}
