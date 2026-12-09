using AngleSharp.Dom;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal static class ArticleBlockProjection
{
    public static IEnumerable<ArticleBlock> Project(INode parent, Uri? baseUri)
    {
        var pending = new List<INode>();
        foreach (var node in parent.ChildNodes)
        {
            if (node is not IElement element || !BlockTags.Contains(element.LocalName))
            {
                pending.Add(node);
                continue;
            }
            if (ArticleInlineProjection.Project(pending, baseUri) is { Count: > 0 } before)
                yield return new ArticleParagraph(before);
            pending.Clear();
            foreach (var block in ElementBlocks(element, baseUri))
                yield return block;
        }
        if (ArticleInlineProjection.Project(pending, baseUri) is { Count: > 0 } after)
            yield return new ArticleParagraph(after);
    }

    private static IEnumerable<ArticleBlock> ElementBlocks(IElement element, Uri? baseUri)
    {
        var runs = ArticleInlineProjection.Project(element.ChildNodes, baseUri);
        switch (element.LocalName)
        {
            case "h1":
            case "h2":
            case "h3":
            case "h4":
            case "h5":
            case "h6":
                yield return new ArticleHeading(runs, element.LocalName is "h1" or "h2");
                break;
            case "pre":
                yield return new ArticleCode(element.TextContent);
                break;
            case "blockquote":
                yield return new ArticleQuote(runs);
                break;
            case "img":
                yield return Image(element, baseUri);
                break;
            case "ul":
            case "ol":
                yield return new ArticleList(
                    element
                        .Children.Where(child => child.LocalName is "li")
                        .Select(
                            (child, index) =>
                                new ArticleListItem(
                                    element.LocalName is "ol" ? $"{index + 1}." : "•",
                                    ArticleInlineProjection.Project(child.ChildNodes, baseUri)
                                )
                        )
                        .ToArray()
                );
                break;
            case "p":
                if (runs.Count > 0)
                    yield return new ArticleParagraph(runs);
                foreach (var image in element.QuerySelectorAll("img"))
                    yield return Image(image, baseUri);
                break;
            default:
                foreach (var block in Project(element, baseUri))
                    yield return block;
                break;
        }
    }

    private static readonly HashSet<string> BlockTags = new(
        "p div section article main header footer figure figcaption picture h1 h2 h3 h4 h5 h6 pre blockquote ul ol img table tr td".Split(
            ' '
        ),
        StringComparer.Ordinal
    );

    private static ArticleImage Image(IElement element, Uri? baseUri) =>
        new(
            HtmlArticleSanitizer.HttpUri(element.GetAttribute("src"), baseUri)?.AbsoluteUri,
            element.GetAttribute("alt") ?? "Article image"
        );
}
