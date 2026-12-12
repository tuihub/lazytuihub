using AngleSharp.Html.Parser;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal static class ArticleHtml
{
    private const string ActiveContent =
        "script,style,iframe,object,embed,form,template,noscript,svg,math,link,meta,base";

    public static string PlainText(string content)
    {
        using var document = new HtmlParser().ParseDocument(content);
        foreach (var node in document.QuerySelectorAll(ActiveContent))
            node.Remove();
        foreach (var block in document.QuerySelectorAll("p,div,br,li,blockquote,h1,h2,h3,h4,h5,h6"))
            block.AppendChild(document.CreateTextNode(" "));
        return string.Join(' ', document.Body!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
