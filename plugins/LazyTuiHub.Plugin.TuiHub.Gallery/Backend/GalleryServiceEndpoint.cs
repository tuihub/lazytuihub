using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Gallery.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed class GalleryServiceEndpoint(
    GalleryStore store,
    ILogger<GalleryServiceEndpoint> logger,
    IMediaTicketService? tickets = null
) : GalleryService.GalleryServiceBase
{
    private const string ItemsResource = "items";
    private const string InvalidItemCode = "INVALID_ITEM_NAME";
    private const string ConnectionsResource = "connections";
    private const string InvalidConnectionCode = "INVALID_CONNECTION_NAME";

    public override Task<InspectGalleryResponse> InspectGallery(
        InspectGalleryRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var inspection = store.Inspect();
                    var response = new InspectGalleryResponse
                    {
                        Permissions = new GalleryPermissions
                        {
                            CanEdit = inspection.CanEdit,
                            CanManageOrigins = inspection.CanManageOrigins,
                        },
                        ScopeCounts = new GalleryScopeCounts
                        {
                            All = inspection.AllCount,
                            Local = inspection.LocalCount,
                            Online = inspection.OnlineCount,
                            Sets = inspection.SetCount,
                            NeedsMatch = inspection.NeedsMatchCount,
                            Favorites = inspection.FavoriteCount,
                        },
                    };
                    response.Scanners.AddRange(
                        inspection.Scanners.Select(descriptor => new GalleryScannerInfo
                        {
                            Id = descriptor.Id,
                            DisplayName = descriptor.DisplayName,
                            Description = descriptor.Description,
                        })
                    );
                    response.Origins.AddRange(inspection.Origins.Select(GalleryProtoMapper.ToOriginInfo));
                    response.AccountProviders.AddRange(
                        inspection.AccountProviders.Select(provider => new GalleryAccountProviderInfo
                        {
                            Id = provider.Id,
                            DisplayName = provider.DisplayName,
                            LoginUri = provider.SignInPage,
                            UsesToken = provider.UsesToken,
                            CredentialLabel = provider.CredentialLabel,
                        })
                    );
                    response.Catalogs.AddRange(
                        inspection.Catalogs.Select(catalog => new GalleryCatalogInfo
                        {
                            Id = catalog.Id,
                            DisplayName = catalog.DisplayName,
                            Available = catalog.Available,
                            SupportsHashLookup = catalog.SupportsHashLookup,
                            StatusText = catalog.StatusText,
                        })
                    );
                    response.Categories.AddRange(inspection.Categories);
                    response.Creators.AddRange(inspection.Creators);
                    response.Tags.AddRange(inspection.Tags);
                    response.LinkedGames.AddRange(
                        inspection.LinkedGames.Select(game => new GalleryLinkedGameFacet
                        {
                            GameId = game.GameId,
                            GameTitle = game.GameTitle,
                            ItemCount = game.ItemCount,
                        })
                    );
                    return response;
                },
                logger
            )
        );

    public override Task<QueryGalleryItemsResponse> QueryGalleryItems(
        QueryGalleryItemsRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var items = store.Query(
                        new GalleryQueryFilter(
                            Query: request.Query ?? string.Empty,
                            Scope: string.IsNullOrWhiteSpace(request.Scope) ? "all" : request.Scope,
                            Category: NullIfBlank(request.Category),
                            Creator: NullIfBlank(request.Creator),
                            Tag: NullIfBlank(request.Tag),
                            AspectBucket: NullIfBlank(request.AspectBucket),
                            GameId: NullIfBlank(request.GameId),
                            OriginId: NullIfBlank(request.OriginId),
                            Sort: string.IsNullOrWhiteSpace(request.Sort) ? "recent" : request.Sort,
                            ColorGrid: NullIfBlank(request.ColorGrid)
                        )
                    );
                    var response = new QueryGalleryItemsResponse();
                    response.Items.AddRange(
                        items.Select(item => GalleryProtoMapper.ToItemSummary(item, store, tickets))
                    );
                    return response;
                },
                logger,
                TranslateQueryErrors
            )
        );

    public override Task<InspectGalleryItemResponse> InspectGalleryItem(
        InspectGalleryItemRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var itemId = ApiErrors.ParseResourceId(request.Item, ItemsResource, InvalidItemCode);
                    var item = store.InspectItem(itemId);
                    return new InspectGalleryItemResponse
                    {
                        Detail = GalleryProtoMapper.ToItemDetail(item, store, tickets),
                    };
                },
                logger
            )
        );

    public override Task<ScanGalleryOriginResponse> ScanGalleryOrigin(
        ScanGalleryOriginRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                if (string.IsNullOrWhiteSpace(request.RootPath))
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "MISSING_ROOT_PATH",
                        "A folder path is required to scan."
                    );
                var summary = await store.ScanOriginAsync(
                    request.Scanner,
                    request.RootPath,
                    NullIfBlank(request.Label),
                    context.CancellationToken
                );
                var response = new ScanGalleryOriginResponse
                {
                    Origin = GalleryProtoMapper.ToOriginInfo(summary.Origin),
                    ScannedFiles = summary.ScannedFiles,
                    ItemsAffected = summary.ItemsAffected,
                };
                response.UnreadablePaths.AddRange(summary.UnreadablePaths);
                return response;
            },
            logger,
            TranslateGalleryErrors
        );

    public override Task<RemoveGalleryOriginResponse> RemoveGalleryOrigin(
        RemoveGalleryOriginRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var originId = ApiErrors.ParseResourceId(request.Origin, "origins", "INVALID_ORIGIN_NAME");
                    store.RemoveOrigin(originId);
                    return new RemoveGalleryOriginResponse { OriginId = originId };
                },
                logger
            )
        );

    public override Task<EditGalleryItemResponse> EditGalleryItem(
        EditGalleryItemRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var itemId = ApiErrors.ParseResourceId(request.Item, ItemsResource, InvalidItemCode);
                    var updated = store.EditItem(
                        itemId,
                        title: NullIfBlank(request.Title),
                        category: NullIfBlank(request.Category),
                        creator: request.HasCreator ? request.Creator : null,
                        sourceUri: request.HasSourceUri ? request.SourceUri : null,
                        updateGameLink: request.UpdateGameLink,
                        gameId: request.GameId,
                        gameTitle: request.GameTitle,
                        updateTags: request.UpdateTags,
                        tags: request.Tags,
                        updateFavorite: request.UpdateFavorite,
                        favorite: request.Favorite,
                        updateRating: request.UpdateRating,
                        rating: request.Rating,
                        updateNotes: request.UpdateNotes,
                        notes: request.Notes
                    );
                    return new EditGalleryItemResponse
                    {
                        Detail = GalleryProtoMapper.ToItemDetail(updated, store, tickets),
                    };
                },
                logger
            )
        );

    public override Task<GroupGalleryItemsResponse> GroupGalleryItems(
        GroupGalleryItemsRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var merged = store.GroupItems(request.ItemIds, NullIfBlank(request.Title));
                    return new GroupGalleryItemsResponse
                    {
                        Detail = GalleryProtoMapper.ToItemDetail(merged, store, tickets),
                    };
                },
                logger
            )
        );

    public override Task<SplitGalleryItemResponse> SplitGalleryItem(
        SplitGalleryItemRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var itemId = ApiErrors.ParseResourceId(request.Item, ItemsResource, InvalidItemCode);
                    var split = store.SplitItem(itemId);
                    var response = new SplitGalleryItemResponse();
                    response.Items.AddRange(
                        split.Select(item => GalleryProtoMapper.ToItemSummary(item, store, tickets))
                    );
                    return response;
                },
                logger
            )
        );

    public override Task<SearchGalleryCatalogResponse> SearchGalleryCatalog(
        SearchGalleryCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var hits = await store.SearchCatalogAsync(request.Provider, request.Query, context.CancellationToken);
                return GalleryProtoMapper.SliceCatalogHits(hits, request.PageSize, request.PageToken);
            },
            logger,
            TranslateGalleryErrors
        );

    public override Task<LinkGalleryCatalogResponse> LinkGalleryCatalog(
        LinkGalleryCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var itemId = ApiErrors.ParseResourceId(request.Item, ItemsResource, InvalidItemCode);
                var updated = await store.LinkCatalogAsync(
                    itemId,
                    request.Provider,
                    request.ExternalId,
                    context.CancellationToken
                );
                return new LinkGalleryCatalogResponse
                {
                    Detail = GalleryProtoMapper.ToItemDetail(updated, store, tickets),
                };
            },
            logger,
            TranslateGalleryErrors
        );

    public override Task<UnlinkGalleryCatalogResponse> UnlinkGalleryCatalog(
        UnlinkGalleryCatalogRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var itemId = ApiErrors.ParseResourceId(request.Item, ItemsResource, InvalidItemCode);
                    var updated = store.UnlinkCatalog(itemId, request.Provider);
                    return new UnlinkGalleryCatalogResponse
                    {
                        Detail = GalleryProtoMapper.ToItemDetail(updated, store, tickets),
                    };
                },
                logger
            )
        );

    public override Task<FillGalleryItemResponse> FillGalleryItem(
        FillGalleryItemRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var itemId = ApiErrors.ParseResourceId(request.Item, ItemsResource, InvalidItemCode);
                var (updated, linkedCount) = await store.FillItemAsync(itemId, context.CancellationToken);
                return new FillGalleryItemResponse
                {
                    Detail = GalleryProtoMapper.ToItemDetail(updated, store, tickets),
                    LinkedCount = linkedCount,
                };
            },
            logger,
            TranslateGalleryErrors
        );

    public override Task<ConnectGalleryAccountResponse> ConnectGalleryAccount(
        ConnectGalleryAccountRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var (connection, syncedCount) = await store.ConnectAccountAsync(
                    request.Provider,
                    request.Secret,
                    context.CancellationToken
                );
                return new ConnectGalleryAccountResponse
                {
                    Connection = GalleryProtoMapper.ToOriginInfo(connection),
                    SyncedCount = syncedCount,
                };
            },
            logger,
            TranslateGalleryErrors
        );

    public override Task<SyncGalleryConnectionResponse> SyncGalleryConnection(
        SyncGalleryConnectionRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var connectionId = ApiErrors.ParseResourceId(
                    request.Connection,
                    ConnectionsResource,
                    InvalidConnectionCode
                );
                var (connection, syncedCount) = await store.SyncConnectionAsync(
                    connectionId,
                    context.CancellationToken
                );
                return new SyncGalleryConnectionResponse
                {
                    Connection = GalleryProtoMapper.ToOriginInfo(connection),
                    SyncedCount = syncedCount,
                };
            },
            logger,
            TranslateGalleryErrors
        );

    public override Task<DisconnectGalleryConnectionResponse> DisconnectGalleryConnection(
        DisconnectGalleryConnectionRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var connectionId = ApiErrors.ParseResourceId(
                        request.Connection,
                        ConnectionsResource,
                        InvalidConnectionCode
                    );
                    var connection = store.DisconnectConnection(connectionId);
                    return new DisconnectGalleryConnectionResponse
                    {
                        Connection = GalleryProtoMapper.ToOriginInfo(connection),
                    };
                },
                logger
            )
        );

    private static RpcException? TranslateGalleryErrors(Exception error) =>
        error switch
        {
            DirectoryNotFoundException => RpcErrors.Create(
                StatusCode.InvalidArgument,
                "DIRECTORY_NOT_FOUND",
                error.Message
            ),
            HttpRequestException => RpcErrors.Create(StatusCode.Unavailable, "UPSTREAM_UNAVAILABLE", error.Message),
            _ => null,
        };

    private static RpcException? TranslateQueryErrors(Exception error) =>
        error is ArgumentException
            ? RpcErrors.Create(StatusCode.InvalidArgument, "INVALID_COLOR_GRID", error.Message)
            : null;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
