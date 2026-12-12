using System.Globalization;
using Grpc.Core;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Games.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class GamesServiceEndpoint(
    GameLibrary library,
    GameConnections connections,
    GameCuration curation,
    IEnumerable<SqliteGameProvider> catalogs,
    ResourceAccess access,
    PendingConnections pending,
    IDataProtectionProvider protection,
    ILogger<GamesServiceEndpoint> logger
) : GamesService.GamesServiceBase
{
    private readonly PageTokens tokens = new(protection);

    public override Task<InspectLibraryResponse> InspectLibrary(
        InspectLibraryRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var shelf = library.Shelf();
                    var catalogList = catalogs.ToArray();
                    var originCounts = library.CanReadConnections
                        ? library.OriginCounts()
                        : new Dictionary<string, int>(StringComparer.Ordinal);

                    var response = new InspectLibraryResponse
                    {
                        Permissions = new GamesPermissions
                        {
                            CanAdd = library.CanAddGames,
                            CanViewSources = library.CanReadConnections,
                            CanManageSources = library.CanManageConnections,
                        },
                        ScopeCounts = new LibraryScopeCounts
                        {
                            AllCount = shelf.Count,
                            InstalledCount = shelf.Count(item => item.Installations > 0),
                            OnlineCount = shelf.Count(item => item.Accounts > 0),
                            NeedsMatchCount = shelf.Count(item => item.NeedsMatch),
                        },
                    };
                    response.Providers.AddRange(
                        connections
                            .Providers.OrderBy(provider => provider.Id, StringComparer.Ordinal)
                            .Select(GamesProtoMapper.ToProviderInfo)
                    );
                    response.CatalogProviders.AddRange(
                        catalogList
                            .Select(catalog => catalog.ProviderId)
                            .Concat(connections.Providers.Select(provider => provider.Id))
                            .Distinct(StringComparer.Ordinal)
                            .Order(StringComparer.Ordinal)
                    );
                    response.OfflineCatalogs.AddRange(
                        catalogList
                            .OrderBy(catalog => catalog.ProviderId, StringComparer.Ordinal)
                            .Select(GamesProtoMapper.ToOfflineCatalogInfo)
                    );
                    response.Scanners.AddRange(
                        connections
                            .Scanners.OrderBy(scanner => scanner.Id, StringComparer.Ordinal)
                            .Select(GamesProtoMapper.ToScannerInfo)
                    );
                    if (library.CanReadConnections)
                        response.Origins.AddRange(
                            library
                                .Origins()
                                .Select(origin =>
                                    GamesProtoMapper.ToOriginView(
                                        origin,
                                        originCounts.GetValueOrDefault(origin.Id),
                                        curation.HasNews(origin)
                                    )
                                )
                        );
                    response.Categories.AddRange(
                        shelf
                            .SelectMany(item => item.Categories)
                            .Distinct(StringComparer.Ordinal)
                            .Order(StringComparer.Ordinal)
                    );
                    response.ProviderFilters.AddRange(
                        shelf
                            .SelectMany(item => item.Providers)
                            .Distinct(StringComparer.Ordinal)
                            .Order(StringComparer.Ordinal)
                    );
                    response.EditableFields.AddRange(GameField.EditableNames);
                    return response;
                },
                logger
            )
        );

    public override Task<QueryShelfResponse> QueryShelf(QueryShelfRequest request, ServerCallContext context) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var items = library.FilteredShelf(
                        request.Query ?? string.Empty,
                        NullIfBlank(request.Category),
                        NullIfBlank(request.Provider),
                        string.IsNullOrWhiteSpace(request.Scope) ? "All" : request.Scope,
                        string.IsNullOrWhiteSpace(request.Sort) ? "Title" : request.Sort,
                        NullIfBlank(request.Connection)
                    );
                    var response = new QueryShelfResponse();
                    response.Items.AddRange(items.Select(GamesProtoMapper.ToShelfItem));
                    return response;
                },
                logger
            )
        );

    public override Task<InspectGameResponse> InspectGame(InspectGameRequest request, ServerCallContext context) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var id = ParseGameId(request.Game);
                    return new InspectGameResponse { Game = BuildGameDetail(id) };
                },
                logger
            )
        );

    public override Task<AddGameResponse> AddGame(AddGameRequest request, ServerCallContext context) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    if (string.IsNullOrWhiteSpace(request.Title))
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "MISSING_TITLE",
                            "A game title is required."
                        );
                    var entry = library.Add(request.Title.Trim());
                    return new AddGameResponse { Entry = GamesProtoMapper.ToGameEntry(entry) };
                },
                logger
            )
        );

    public override Task<SearchCatalogResponse> SearchCatalog(
        SearchCatalogRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                if (string.IsNullOrWhiteSpace(request.Provider) || string.IsNullOrWhiteSpace(request.Query))
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_CATALOG_QUERY",
                        "Both provider and query are required."
                    );
                if (request.PageSize < 0)
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_PAGE_SIZE",
                        "Page size cannot be negative."
                    );

                var items = await curation.SearchAsync(request.Provider, request.Query, context.CancellationToken);
                var response = new SearchCatalogResponse();
                if (request.PageSize == 0 && string.IsNullOrEmpty(request.PageToken))
                {
                    response.Items.AddRange(items.Select(GamesProtoMapper.ToGameMetadata));
                    return response;
                }

                var scope = $"{access.Account}:games:catalog:{request.Provider}:{request.Query}";
                var offsetText = tokens.Decode(scope, request.PageToken, "0");
                if (!int.TryParse(offsetText, NumberStyles.None, CultureInfo.InvariantCulture, out var offset))
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_PAGE_TOKEN",
                        "The page token is invalid for this query."
                    );

                var size = request.PageSize > 0 ? request.PageSize : items.Length;
                response.Items.AddRange(items.Skip(offset).Take(size).Select(GamesProtoMapper.ToGameMetadata));
                if (size > 0 && offset + size < items.Length)
                    response.NextPageToken = tokens.Encode(
                        scope,
                        (offset + size).ToString(CultureInfo.InvariantCulture)
                    );
                return response;
            },
            logger
        );

    public override Task<ImportCatalogEntryResponse> ImportCatalogEntry(
        ImportCatalogEntryRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                RequireProviderAndSource(request.Provider, request.SourceId);
                var entry = await curation.LinkAsync(
                    NullIfBlank(request.GameId),
                    new(request.Provider, request.SourceId),
                    context.CancellationToken
                );
                return new ImportCatalogEntryResponse { Entry = GamesProtoMapper.ToGameEntry(entry) };
            },
            logger
        );

    public override Task<ConnectAccountResponse> ConnectAccount(
        ConnectAccountRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                if (string.IsNullOrWhiteSpace(request.Provider))
                    throw RpcErrors.Create(StatusCode.InvalidArgument, "MISSING_PROVIDER", "A provider is required.");
                var result = await pending.StartAsync(
                    connections,
                    access,
                    request.Provider,
                    request.PersonalToken ?? string.Empty,
                    context.CancellationToken
                );
                return new ConnectAccountResponse
                {
                    Status = result.Status,
                    Origin = result.Origin is { } origin ? GamesProtoMapper.ToOriginInfo(origin) : null,
                    PendingId = result.PendingId ?? string.Empty,
                    AuthorizationUri = result.AuthorizationUrl ?? string.Empty,
                };
            },
            logger
        );

    public override Task<InspectPendingConnectionResponse> InspectPendingConnection(
        InspectPendingConnectionRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var pendingId = ApiErrors.ParseResourceId(
                        request.PendingConnection,
                        "pendingConnections",
                        "INVALID_PENDING_CONNECTION_NAME"
                    );
                    var status = pending.GetStatus(pendingId, access.Account);
                    return new InspectPendingConnectionResponse
                    {
                        Status = status.Status,
                        Origin = status.Origin is { } origin ? GamesProtoMapper.ToOriginInfo(origin) : null,
                        Error = status.Error ?? string.Empty,
                    };
                },
                logger
            )
        );

    public override Task<SyncConnectionResponse> SyncConnection(
        SyncConnectionRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var id = ParseConnectionId(request.Connection);
                var syncedCount = await connections.SyncAsync(id, context.CancellationToken);
                return new SyncConnectionResponse { ConnectionId = id, SyncedCount = syncedCount };
            },
            logger
        );

    public override Task<DisconnectConnectionResponse> DisconnectConnection(
        DisconnectConnectionRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var id = ParseConnectionId(request.Connection);
                    library.Disconnect(id);
                    return new DisconnectConnectionResponse { ConnectionId = id, Disconnected = true };
                },
                logger
            )
        );

    public override Task<FollowConnectionNewsResponse> FollowConnectionNews(
        FollowConnectionNewsRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var id = ParseConnectionId(request.Connection);
                var refresh = !request.HasRefresh || request.Refresh;
                var followedCount = await curation.FollowLibraryNewsAsync(id, context.CancellationToken, refresh);
                return new FollowConnectionNewsResponse { ConnectionId = id, FollowedCount = followedCount };
            },
            logger
        );

    public override Task<ScanInstallationsResponse> ScanInstallations(
        ScanInstallationsRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                if (string.IsNullOrWhiteSpace(request.Scanner) || string.IsNullOrWhiteSpace(request.Root))
                    throw RpcErrors.Create(
                        StatusCode.InvalidArgument,
                        "INVALID_SCAN_REQUEST",
                        "Both scanner and root are required."
                    );
                var summary = await connections.ScanAsync(request.Scanner, request.Root, context.CancellationToken);
                var response = new ScanInstallationsResponse { FoundCount = summary.Found };
                response.Unreadable.AddRange(summary.Unreadable);
                return response;
            },
            logger
        );

    public override Task<SuggestCandidatesResponse> SuggestCandidates(
        SuggestCandidatesRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var id = ParseGameId(request.Game);
                var candidates = await curation.CandidatesAsync(id, context.CancellationToken);
                var response = new SuggestCandidatesResponse();
                response.Candidates.AddRange(
                    candidates.Select(candidate => new CatalogCandidate
                    {
                        Provider = candidate.Provider,
                        Id = candidate.Id,
                    })
                );
                return response;
            },
            logger
        );

    public override Task<LinkCatalogResponse> LinkCatalog(LinkCatalogRequest request, ServerCallContext context) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var id = ParseGameId(request.Game);
                RequireProviderAndSource(request.Provider, request.SourceId);
                await curation.LinkAsync(id, new(request.Provider, request.SourceId), context.CancellationToken);
                return new LinkCatalogResponse { Game = BuildGameDetail(id) };
            },
            logger
        );

    public override Task<UnlinkCatalogResponse> UnlinkCatalog(
        UnlinkCatalogRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var id = ParseGameId(request.Game);
                    RequireProviderAndSource(request.Provider, request.SourceId);
                    library.Unlink(id, request.Provider, request.SourceId);
                    return new UnlinkCatalogResponse { Game = BuildGameDetail(id) };
                },
                logger
            )
        );

    public override Task<FillGameMetadataResponse> FillGameMetadata(
        FillGameMetadataRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var id = ParseGameId(request.Game);
                var linkedCount = await curation.FillAsync(id, context.CancellationToken);
                return new FillGameMetadataResponse
                {
                    GameId = id,
                    LinkedCount = linkedCount,
                    Game = BuildGameDetail(id),
                };
            },
            logger
        );

    public override Task<EditGameMetadataResponse> EditGameMetadata(
        EditGameMetadataRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var id = ParseGameId(request.Game);
                    if (
                        !request.HasTitle
                        && !request.ReplaceCategories
                        && request.SetFields.Count == 0
                        && request.ClearFields.Count == 0
                    )
                        throw RpcErrors.Create(
                            StatusCode.InvalidArgument,
                            "EMPTY_METADATA_EDIT",
                            "Provide at least one field, title or categories update."
                        );

                    Dictionary<string, string?>? fields = null;
                    if (request.SetFields.Count > 0 || request.ClearFields.Count > 0)
                    {
                        fields = new Dictionary<string, string?>(StringComparer.Ordinal);
                        foreach (var (key, value) in request.SetFields)
                            fields[key] = value;
                        foreach (var key in request.ClearFields)
                            fields[key] = null;
                    }

                    library.UpdateMetadata(
                        id,
                        request.HasTitle ? request.Title : null,
                        request.ReplaceCategories ? request.Categories.ToArray() : null,
                        fields
                    );
                    return new EditGameMetadataResponse { Game = BuildGameDetail(id) };
                },
                logger
            )
        );

    public override Task<AssignObservationResponse> AssignObservation(
        AssignObservationRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    library.Assign(request.Connection, request.Evidence, request.GameId);
                    return new AssignObservationResponse { Assigned = true };
                },
                logger
            )
        );

    public override Task<SplitObservationResponse> SplitObservation(
        SplitObservationRequest request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            ApiErrors.Run(
                () =>
                {
                    var entry = library.Split(request.Connection, request.Evidence, request.Title);
                    return new SplitObservationResponse { Entry = GamesProtoMapper.ToGameEntry(entry) };
                },
                logger
            )
        );

    public override Task<FollowGameNewsResponse> FollowGameNews(
        FollowGameNewsRequest request,
        ServerCallContext context
    ) =>
        ApiErrors.RunAsync(
            async () =>
            {
                var id = ParseGameId(request.Game);
                var feeds = await curation.FollowNewsAsync(id, context.CancellationToken);
                var response = new FollowGameNewsResponse { GameId = id };
                response.Feeds.AddRange(feeds);
                return response;
            },
            logger
        );

    private GameDetail BuildGameDetail(string id)
    {
        var details = library.Show(id);
        return GamesProtoMapper.ToGameDetail(details, library.CanEditGame(id), curation.HasNews(details));
    }

    private static string ParseGameId(string name) => ApiErrors.ParseResourceId(name, "games", "INVALID_GAME_NAME");

    private static string ParseConnectionId(string name) =>
        ApiErrors.ParseResourceId(name, "connections", "INVALID_CONNECTION_NAME");

    private static void RequireProviderAndSource(string provider, string sourceId)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(sourceId))
            throw RpcErrors.Create(
                StatusCode.InvalidArgument,
                "INVALID_CATALOG_REFERENCE",
                "Both provider and sourceId are required."
            );
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
