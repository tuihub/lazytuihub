namespace LazyTuiHub.Plugin.TuiHub.Articles;

public sealed record ArticleSourceCatalog(IReadOnlyList<ArticleSource> Sources, bool CanSubscribe);
