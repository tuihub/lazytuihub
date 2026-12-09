namespace LazyTuiHub.Plugin.TuiHub.Articles;

public interface IArticleSources
{
    Task<ArticleSourceCatalog> CatalogAsync(CancellationToken token);
    Task<string> SubscribeAsync(string url, string title, CancellationToken token);
    Task RenameAsync(string source, string title, CancellationToken token);
    Task UnsubscribeAsync(string source, CancellationToken token);
    Task<int> RefreshAsync(string source, CancellationToken token);
}
