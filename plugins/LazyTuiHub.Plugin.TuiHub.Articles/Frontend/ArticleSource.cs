namespace LazyTuiHub.Plugin.TuiHub.Articles;

public sealed record ArticleSource(string Name, string Title, bool CanManage, string? Uri = null);
