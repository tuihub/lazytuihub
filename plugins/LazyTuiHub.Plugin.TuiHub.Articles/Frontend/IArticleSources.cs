namespace LazyTuiHub.Plugin.TuiHub.Articles;

public interface IArticleSources
{
    async Task<IReadOnlyList<ArticleSource>> ListAsync(CancellationToken token) => (await CatalogAsync(token)).Sources;
    Task<ArticleSourceCatalog> CatalogAsync(CancellationToken token);
    Task<string> SubscribeAsync(string url, string title, CancellationToken token);
    Task RenameAsync(string name, string title, CancellationToken token);
    Task UnsubscribeAsync(string name, CancellationToken token);
    Task<int> RefreshAsync(string source, CancellationToken token);
}
