namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed record ArticleHeading(IReadOnlyList<ArticleRun> Runs, bool IsMajor) : ArticleBlock;
