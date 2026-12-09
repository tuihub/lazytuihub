using AngleSharp.Dom;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal static class ArticleBlockProjection
{
    public static IEnumerable<ArticleBlock> Project(INode parent, Uri? baseUri)
    {
        var pending = new List<INode>();
        foreach (var node in parent.ChildNodes)
        {
            if (node is not IElement element || (!BlockTags.Contains(element.LocalName) && !ContainsImage(element)))
            {
                pending.Add(node);
                continue;
            }
            foreach (var block in FlushPending(pending, baseUri))
                yield return block;
            foreach (var block in ElementBlocks(element, baseUri))
                yield return block;
        }
        foreach (var block in FlushPending(pending, baseUri))
            yield return block;
    }

    private static IEnumerable<ArticleBlock> FlushPending(List<INode> pending, Uri? baseUri)
    {
        if (pending.Count == 0)
            yield break;
        if (ArticleInlineProjection.Project(pending, baseUri) is { Count: > 0 } runs)
            yield return new ArticleParagraph(runs);
        pending.Clear();
    }

    private static IEnumerable<ArticleBlock> ElementBlocks(IElement element, Uri? baseUri)
    {
        switch (element.LocalName)
        {
            case "h1":
            case "h2":
            case "h3":
            case "h4":
            case "h5":
            case "h6":
                if (ArticleInlineProjection.Project(element.ChildNodes, baseUri) is { Count: > 0 } heading)
                    yield return new ArticleHeading(heading, element.LocalName is "h1" or "h2");
                break;
            case "pre":
                yield return new ArticleCode(element.TextContent.TrimEnd('\r', '\n'));
                break;
            case "blockquote":
                if (ArticleInlineProjection.Project(element.ChildNodes, baseUri) is { Count: > 0 } quote)
                    yield return new ArticleQuote(quote);
                foreach (var image in element.QuerySelectorAll("img"))
                    yield return Image(image, baseUri);
                break;
            case "img":
                yield return Image(element, baseUri);
                break;
            case "ul":
            case "ol":
                foreach (var block in ListBlocks(element, baseUri))
                    yield return block;
                break;
            case "p":
                if (ArticleInlineProjection.Project(element.ChildNodes, baseUri) is { Count: > 0 } paragraph)
                    yield return new ArticleParagraph(paragraph);
                foreach (var image in element.QuerySelectorAll("img"))
                    yield return Image(image, baseUri);
                break;
            default:
                foreach (var block in Project(element, baseUri))
                    yield return block;
                break;
        }
    }

    private static IEnumerable<ArticleBlock> ListBlocks(IElement element, Uri? baseUri)
    {
        var ordered = element.LocalName is "ol";
        var items = element
            .Children.Where(child => child.LocalName is "li")
            .Select(
                (child, index) =>
                    new ArticleListItem(
                        ordered ? $"{index + 1}." : "•",
                        ArticleInlineProjection.Project(child.ChildNodes, baseUri)
                    )
            )
            .Where(item => item.Runs.Count > 0)
            .ToArray();
        if (items.Length > 0)
            yield return new ArticleList(items);
        foreach (var image in element.QuerySelectorAll("img"))
            yield return Image(image, baseUri);
    }

    private static bool ContainsImage(IElement element) => element.QuerySelector("img") is not null;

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
