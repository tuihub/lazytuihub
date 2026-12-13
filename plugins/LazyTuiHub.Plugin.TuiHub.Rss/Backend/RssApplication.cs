using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Api.Rss.V1;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssApplication(
    RssOperations workspace,
    RssStore store,
    IDataProtectionProvider protection,
    ILogger<RssApplication> logger,
    ResourceAccess access,
    IWebEventBroadcaster? broadcaster = null
) : IRssApi
{
    private const string FeedCollection = "feeds";
    private const int RequestUuidVersion = 4;
    private const int MinimumRequestUuidVariant = 8;
    private const int MaximumRequestUuidVariant = 11;
    private readonly PageTokens tokens = new(protection);

    public Task<Feed> CreateFeedAsync(CreateFeedRequest request, CancellationToken cancellationToken = default) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (
                request.Feed is null
                || !Uri.TryCreate(request.Feed.Uri, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https")
            )
                throw RpcErrors.Create(
                    StatusCode.InvalidArgument,
                    "INVALID_FEED_URI",
                    "Provide an absolute HTTP or HTTPS feed URI."
                );
            if (
                !string.IsNullOrEmpty(request.FeedId)
                && (
                    !Guid.TryParseExact(request.FeedId, "D", out var id)
                    || !request.FeedId.Equals(id.ToString("D"), StringComparison.Ordinal)
                )
            )
                throw RpcErrors.Create(
                    StatusCode.InvalidArgument,
                    "INVALID_FEED_ID",
                    "The feed ID must be a lowercase, hyphenated UUID."
                );
            var requestId = NormalizeRequestId(request.RequestId);
            var feed = store.Subscribe(new SubscribeFeed(request.FeedId, uri, request.Feed.DisplayName, requestId));
            broadcaster?.Publish(PluginProject.Articles, "feeds.changed");
            return Task.FromResult(ToFeed(feed));
        });

    public Task<ListFeedsResponse> ListFeedsAsync(
        ListFeedsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var size = PageTokens.PageSize(request.PageSize);
            var scope = ResourceUri.InAccount(PluginProject.Id, access.Account, FeedCollection);
            var after = tokens.Decode(scope, request.PageToken, string.Empty);
            var feeds = store.ReadFeeds(new FeedSelection(AfterId: after, Count: (long)size + 1)).ToArray();
            var response = new ListFeedsResponse();
            response.Feeds.AddRange(feeds.Take(size).Select(ToFeed));
            if (feeds.Length > size)
                response.NextPageToken = tokens.Encode(scope, feeds[size - 1].Id);
            return Task.FromResult(response);
        });

    public Task<CheckFeedAccessResponse> CheckFeedAccessAsync(
        CheckFeedAccessRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(
                new CheckFeedAccessResponse
                {
                    CanSubscribe = access.Allows(
                        ResourceUri.InAccount(PluginProject.Id, access.Account, FeedCollection),
                        AccessMode.Read | AccessMode.Write
                    ),
                }
            );
        });

    public Task<Feed> UpdateFeedAsync(UpdateFeedRequest request, CancellationToken cancellationToken = default) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var feed = request.Feed
                ?? throw RpcErrors.Create(StatusCode.InvalidArgument, "MISSING_FEED", "Provide a feed.");
            if (request.UpdateMask?.Paths.Any(p => p is not ("display_name" or "displayName" or "*")) == true)
                throw RpcErrors.Create(
                    StatusCode.InvalidArgument,
                    "INVALID_UPDATE_MASK",
                    "Only display_name is mutable."
                );
            var record = store.Rename(RssServicePaths.FeedId(feed.Name), feed.DisplayName);
            broadcaster?.Publish(PluginProject.Articles, "feeds.changed");
            return Task.FromResult(ToFeed(record));
        });

    public Task<Google.Protobuf.WellKnownTypes.Empty> DeleteFeedAsync(
        DeleteFeedRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            store.Delete(RssServicePaths.FeedId(request.Name));
            broadcaster?.Publish(PluginProject.Articles, "feeds.changed");
            return Task.FromResult(new Google.Protobuf.WellKnownTypes.Empty());
        });

    public Task<Feed> GetFeedAsync(GetFeedRequest request, CancellationToken cancellationToken = default) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ToFeed(FindFeed(RssServicePaths.FeedId(request.Name))));
        });

    public Task<RefreshFeedResponse> RefreshFeedAsync(
        RefreshFeedRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var id = RssServicePaths.FeedId(request.Name);
            access.Require(
                ResourceUri.InAccount(PluginProject.Id, access.Account, FeedCollection, id),
                AccessMode.Write
            );
            FindFeed(id);
            return new RefreshFeedResponse
            {
                ProcessedArticleCount = await workspace.RefreshAsync(new(id), cancellationToken),
            };
        });

    private FeedRecord FindFeed(string id) =>
        store.ReadFeeds(new FeedSelection(id)).SingleOrDefault()
        ?? throw RpcErrors.Create(StatusCode.NotFound, "FEED_NOT_FOUND", "The subscription does not exist.");

    private static string NormalizeRequestId(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        if (
            !Guid.TryParseExact(value, "D", out var id)
            || id.Version != RequestUuidVersion
            || id.Variant is < MinimumRequestUuidVariant or > MaximumRequestUuidVariant
        )
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_REQUEST_ID",
                "The request ID must be a UUID version 4."
            );
        return id.ToString("D");
    }

    private Feed ToFeed(FeedRecord feed) =>
        new()
        {
            Name = $"feeds/{feed.Id}",
            Uri = feed.Url,
            DisplayName = feed.ResolvedTitle,
            CanManage = access.Allows(
                ResourceUri.InAccount(PluginProject.Id, access.Account, FeedCollection, feed.Id),
                AccessMode.Read | AccessMode.Write
            ),
        };

    private Task<T> RunAsync<T>(Func<Task<T>> run) => ApiErrors.RunAsync(run, logger, error => error switch
            {
                RssConflictException { Reason: "FEED_EXISTS" } conflict => RpcErrors.Create(
                    StatusCode.AlreadyExists,
                    conflict.Reason,
                    conflict.Message
                ),
                RssConflictException conflict => RpcErrors.Create(
                    StatusCode.InvalidArgument,
                    conflict.Reason,
                    conflict.Message
                ),
                _ => null,
            });
}
