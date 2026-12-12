using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Frontend;

internal class ArticleOperations(IArticleApi api)
{
    [Capability("Count visible articles and unread articles by source.")]
    public Task<SummarizeArticlesResponse> Summary(CancellationToken token) => api.SummarizeArticlesAsync(new(), token);

    [Capability("List articles, optionally filtered by source and read status.")]
    public Task<ListArticlesResponse> List(
        CancellationToken token,
        string? source = null,
        string? filter = null,
        bool unread = false,
        string pageToken = "",
        int pageSize = 0
    ) =>
        api.ListArticlesAsync(
            new()
            {
                Filter = ArticleFilters.ForSource(source, filter ?? (unread ? "read = false" : string.Empty)),
                PageToken = pageToken,
                PageSize = pageSize,
            },
            token
        );

    [Capability("Open an article by its resource name.")]
    public Task<Article> Get(string name, CancellationToken token) => api.GetArticleAsync(new() { Name = name }, token);

    [Capability("Mark an article as unread.")]
    public Task<Article> Unread(string name, CancellationToken token) =>
        api.MarkArticleUnreadAsync(new() { Name = name }, token);

    [Capability("Mark an article as read.")]
    public Task<Article> Read(string name, CancellationToken token) =>
        api.MarkArticleReadAsync(new() { Name = name }, token);
}
