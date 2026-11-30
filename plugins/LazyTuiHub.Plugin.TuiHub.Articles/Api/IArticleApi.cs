using LazyTuiHub.Api.Articles.V1;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Api;

public interface IArticleApi
{
    Task<SummarizeArticlesResponse> SummarizeArticlesAsync(
        SummarizeArticlesRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ListArticlesResponse> ListArticlesAsync(
        ListArticlesRequest request,
        CancellationToken cancellationToken = default
    );
    Task<Article> GetArticleAsync(GetArticleRequest request, CancellationToken cancellationToken = default);
    Task<Article> MarkArticleUnreadAsync(
        MarkArticleUnreadRequest request,
        CancellationToken cancellationToken = default
    );
    Task<Article> MarkArticleReadAsync(MarkArticleReadRequest request, CancellationToken cancellationToken = default);
}
