namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed record ArticleList(IReadOnlyList<ArticleListItem> Items) : ArticleBlock;
