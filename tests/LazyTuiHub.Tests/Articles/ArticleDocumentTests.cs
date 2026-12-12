using LazyTuiHub.Plugin.TuiHub.Articles;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class ArticleDocumentTests
{
    [Fact]
    public void PlainTextStripsActiveMarkupAndDecodesMalformedHtml()
    {
        Assert.DoesNotContain(
            "active",
            ArticleHtml.PlainText(
                "<script>active</script><style>active</style><iframe>active</iframe><p>Safe &amp; readable</p>"
            ),
            StringComparison.Ordinal
        );
        Assert.Equal("Safe & readable", ArticleHtml.PlainText("<script>x</script><p>Safe &amp; readable</p>"));
        Assert.Equal("One two three", ArticleHtml.PlainText("<p>One <b>two</p><p>three"));
    }
}
