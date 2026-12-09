namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed record ArticleParagraph(IReadOnlyList<ArticleRun> Runs) : ArticleBlock;
