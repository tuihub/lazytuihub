using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal static class HtmlArticleSanitizer
{
    private const string ActiveContent =
        "script,style,iframe,object,embed,form,template,noscript,svg,math,link,meta,base";

    public static IReadOnlyList<ArticleBlock> Project(string content, string? articleUri)
    {
        using var document = Parse(content);
        if (document.Body!.Children.Length == 0)
            return document
                .Body.TextContent.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries)
                .Select(text => (ArticleBlock)new ArticleParagraph([new(text.Trim())]))
                .ToArray();
        return ArticleBlockProjection.Project(document.Body, HttpUri(articleUri)).ToArray();
    }

    public static string PlainText(string content)
    {
        using var document = Parse(content);
        foreach (var block in document.QuerySelectorAll("p,div,br,li,blockquote,h1,h2,h3,h4,h5,h6"))
            block.AppendChild(document.CreateTextNode(" "));
        return string.Join(' ', document.Body!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static Uri? HttpUri(string? value, Uri? baseUri = null)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (Uri.TryCreate(baseUri, value, out var relative) && relative.Scheme is "http" or "https")
            return relative;
        return Uri.TryCreate(value, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https"
            ? absolute
            : null;
    }

    private static IDocument Parse(string content)
    {
        var document = new HtmlParser().ParseDocument(content);
        foreach (var node in document.QuerySelectorAll(ActiveContent))
            node.Remove();
        return document;
    }
}
