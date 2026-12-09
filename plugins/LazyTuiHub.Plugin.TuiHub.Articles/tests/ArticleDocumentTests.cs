using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ArticleDocumentTests
{
    [Fact]
    public void UntrustedHtmlBecomesNativeSemanticsWithResolvedSafeLinks()
    {
        var blocks = HtmlArticleSanitizer.Project(
            """
            <h2>News &amp; notes</h2><p>Hello <strong>reader</strong>, <em>welcome</em>.
            <a href="../source">Source</a> <a href="javascript:alert(1)">Unsafe link</a></p>
            <script>active script</script><style>active style</style><iframe>active frame</iframe>
            <object>active object</object><form>active form</form>
            <blockquote>Quoted text</blockquote><pre><code>if (x &lt; 2)\n    return;</code></pre>
            <ol><li>First</li><li>Second</li></ol>
            <img src="images/photo.png" alt="A photo"><img src="data:image/svg+xml,invalid" alt="Unavailable">
            """,
            "https://example.com/news/entry"
        );
        Assert.Equal(
            "News & notes",
            string.Concat(Assert.Single(blocks.OfType<ArticleHeading>()).Runs.Select(run => run.Text))
        );
        var paragraph = Assert.Single(blocks.OfType<ArticleParagraph>());
        Assert.Contains(paragraph.Runs, run => run.Bold && run.Text == "reader");
        Assert.Contains(paragraph.Runs, run => run.Italic && run.Text == "welcome");
        Assert.Equal(
            "https://example.com/source",
            Assert.Single(paragraph.Runs, run => run.Link is not null).Link!.AbsoluteUri
        );
        Assert.Contains(paragraph.Runs, run => run.Text == "Unsafe link" && run.Link is null);
        Assert.Single(blocks.OfType<ArticleQuote>());
        Assert.Contains("if (x < 2)", Assert.Single(blocks.OfType<ArticleCode>()).Text, StringComparison.Ordinal);
        Assert.Equal(["1.", "2."], Assert.Single(blocks.OfType<ArticleList>()).Items.Select(item => item.Marker));
        var images = blocks.OfType<ArticleImage>().ToArray();
        Assert.Equal("https://example.com/news/images/photo.png", images[0].Source);
        Assert.Null(images[1].Source);
        Assert.DoesNotContain(
            "active",
            HtmlArticleSanitizer.PlainText("<script>active</script><p>Safe &amp; readable</p>"),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void PlainTextAndMalformedHtmlDecodeEntitiesWithoutExposingMarkup()
    {
        var paragraphs = HtmlArticleSanitizer
            .Project("First &amp; second\n\nThird&nbsp;paragraph", null)
            .OfType<ArticleParagraph>()
            .ToArray();
        Assert.Equal(2, paragraphs.Length);
        Assert.Equal("First & second", Assert.Single(paragraphs[0].Runs).Text);
        Assert.Equal("Third\u00a0paragraph", Assert.Single(paragraphs[1].Runs).Text);
        Assert.Equal(2, HtmlArticleSanitizer.Project("A < B\n\nC", null).OfType<ArticleParagraph>().Count());
        Assert.Equal("One two three", HtmlArticleSanitizer.PlainText("<p>One <b>two</p><p>three"));
        Assert.Equal(
            "https://example.com/cover.png",
            Assert
                .Single(
                    HtmlArticleSanitizer
                        .Project(
                            "<figure><img src='/cover.png'><figcaption>A caption</figcaption></figure>",
                            "https://example.com/article"
                        )
                        .OfType<ArticleImage>()
                )
                .Source
        );
    }
}
