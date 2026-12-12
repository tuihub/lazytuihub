using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed class ArticleApplication(
    IWorkflowExecutor workflows,
    ArticleStore store,
    IDataProtectionProvider protection,
    ILogger<ArticleApplication> logger,
    ResourceAccess access
) : IArticleApi
{
    private readonly PageTokens tokens = new(protection);

    public Task<SummarizeArticlesResponse> SummarizeArticlesAsync(
        SummarizeArticlesRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            var response = new SummarizeArticlesResponse();
            foreach (var row in store.SourceCounts())
            {
                cancellationToken.ThrowIfCancellationRequested();
                response.SourceCounts.Add(
                    new ArticleSourceCount
                    {
                        Source = row.Source,
                        ArticleCount = row.Articles,
                        UnreadCount = row.Unread,
                    }
                );
            }
            return Task.FromResult(response);
        });

    public Task<ListArticlesResponse> ListArticlesAsync(
        ListArticlesRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var size = PageTokens.PageSize(request.PageSize);
            var filter = ArticleFilter.Parse(request.Filter);
            var scope = $"{access.Account}:articles:{request.Filter}";
            var cursor = tokens.Decode(scope, request.PageToken, "").Split('|', 2);
            var sequence = cursor[0].Length > 0 ? long.Parse(cursor[0], CultureInfo.InvariantCulture) : long.MaxValue;
            var articles = await workflows.CollectAsync<ArticleRecord>(
                "articles.list",
                filter with
                {
                    BeforeSequence = sequence,
                    BeforeDate = cursor.ElementAtOrDefault(1),
                    Count = (long)size + 1,
                },
                cancellationToken
            );
            var response = new ListArticlesResponse { TotalSize = store.Count(filter) };
            response.Articles.AddRange(articles.Take(size).Select(ToArticle));
            if (articles.Count > size)
                response.NextPageToken = tokens.Encode(
                    scope,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{articles[size - 1].Sequence}|{articles[size - 1].Article.PublishedAt:O}"
                    )
                );
            return response;
        });

    public Task<Article> GetArticleAsync(GetArticleRequest request, CancellationToken cancellationToken = default) =>
        ReadArticleAsync("articles.get", request.Name, cancellationToken);

    public Task<Article> MarkArticleReadAsync(
        MarkArticleReadRequest request,
        CancellationToken cancellationToken = default
    ) => ReadArticleAsync("articles.mark-read", request.Name, cancellationToken);

    public Task<Article> MarkArticleUnreadAsync(
        MarkArticleUnreadRequest request,
        CancellationToken cancellationToken = default
    ) => ReadArticleAsync("articles.mark-unread", request.Name, cancellationToken);

    private Task<Article> ReadArticleAsync(string pipeline, string name, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var article = ArticleServicePaths.ArticleId(name);
            var articles = await workflows.CollectAsync<ArticleRecord>(pipeline, article, cancellationToken);
            return ToArticle(articles.Single());
        });

    private Task<T> RunAsync<T>(Func<Task<T>> run) => ApiErrors.RunAsync(run, logger);

    private Article ToArticle(ArticleRecord record) =>
        new()
        {
            Name = $"articles/{record.Id}",
            Source = record.Article.Source,
            Title = record.Article.Title,
            Uri = record.Article.Url,
            Content = record.Article.Content,
            Read = record.IsRead,
            CanChangeReadState = access.Allows(
                ResourceUri.InAccount(PluginProject.Id, access.Account, "articles", record.Id),
                AccessMode.Write
            ),
            PublishTime = record.Article.PublishedAt is { } published ? Timestamp.FromDateTimeOffset(published) : null,
        };
}
