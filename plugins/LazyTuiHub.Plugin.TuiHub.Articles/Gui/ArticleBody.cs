using System.Text.RegularExpressions;
using HtmlAgilityPack;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed partial class ArticleBody(Uri? origin)
{
    public static IReadOnlyList<UiBlock> Read(string html, string address)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);

        Uri.TryCreate(address, UriKind.Absolute, out var origin);
        var body = new ArticleBody(origin);
        body.Visit(document.DocumentNode, "paragraph", null);
        body.Flush("paragraph");
        return body.blocks;
    }

    private readonly List<UiBlock> blocks = [];
    private readonly List<UiRun> runs = [];

    private void Flush(string kind)
    {
        if (runs.Any(r => !string.IsNullOrWhiteSpace(r.Text)))
            blocks.Add(new(kind, runs.ToArray()));
        runs.Clear();
    }

    private void Visit(HtmlNode node, string kind, string? link)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            var text = HtmlEntity.DeEntitize(node.InnerText);
            runs.Add(new(kind is "code" ? text : Whitespace().Replace(text, " "), link));
            return;
        }
        if (
            node.Name is "script" or "style" or "template" or "iframe" or "object" or "svg"
            || node.NodeType == HtmlNodeType.Comment
        )
            return;
        if (node.Name is "br")
        {
            runs.Add(new("\n"));
            return;
        }
        if (node.Name is "a" && Resolve(node, "href") is { } href)
            link = href;
        var next = BlockKind(node.Name, kind);
        if (next != null)
            Flush(kind);
        if (next is "image")
        {
            var url = Resolve(node, "src");
            blocks.Add(new("image", [new(HtmlEntity.DeEntitize(node.GetAttributeValue("alt", "Image")))], url));
            return;
        }
        foreach (var child in node.ChildNodes)
            Visit(child, next ?? kind, link);
        if (next != null)
            Flush(next);
    }

    private string? Resolve(HtmlNode node, string attribute)
    {
        var address = node.GetAttributeValue(attribute, "");
        return
            !string.IsNullOrWhiteSpace(address)
            && Uri.TryCreate(origin, address, out var url)
            && url.Scheme is "https" or "http"
            ? url.AbsoluteUri
            : null;
    }

    private static string? BlockKind(string name, string kind) =>
        name switch
        {
            "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => "heading",
            "pre" => "code",
            "blockquote" => "quote",
            "li" => "bullet",
            "img" => "image",
            "p" or "div" => kind,
            _ => null,
        };

    [GeneratedRegex(@"\s+", RegexOptions.NonBacktracking)]
    private static partial Regex Whitespace();
}
