using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal static class GamesEndpoints
{
    private const string BasePath = "/api/plugins/" + PluginProject.Id;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(BasePath);
        group.MapGet("/overview", Overview);
        group.MapGet("/shelf", Shelf);
        group.MapGet("/games/{id}", GetGame);
        group.MapPost("/games", AddGameAsync);
        group.MapGet("/catalog/search", SearchCatalogAsync);
        group.MapPost("/catalog/import", ImportCatalogAsync);
        group.MapPost("/connections", BindConnectionAsync);
        group.MapGet("/connections/pending/{pendingId}", PendingConnectionStatus);
        group.MapPost("/connections/{id}/sync", SyncConnectionAsync);
        group.MapDelete("/connections/{id}", DisconnectConnection);
        group.MapPost("/connections/{id}/news", FollowLibraryNewsAsync);
        group.MapPost("/scan", ScanAsync);
        group.MapGet("/games/{id}/candidates", CandidatesAsync);
        group.MapPost("/games/{id}/link", LinkCatalogAsync);
        group.MapDelete("/games/{id}/link", UnlinkCatalog);
        group.MapPost("/games/{id}/fill", FillMetadataAsync);
        group.MapPatch("/games/{id}/fields", PatchFieldsAsync);
        group.MapPost("/observations/assign", AssignObservationAsync);
        group.MapPost("/observations/split", SplitObservationAsync);
        group.MapPost("/games/{id}/news", FollowGameNewsAsync);
    }

    private static IResult Overview(
        GameLibrary library,
        [FromServices] GameConnections connections,
        GameCuration curation,
        IEnumerable<SqliteGameProvider> catalogs
    ) =>
        Handle(() =>
        {
            var shelf = library.Shelf();
            var catalogList = catalogs.ToArray();
            var originCounts = library.CanReadConnections
                ? library.OriginCounts()
                : new Dictionary<string, int>(StringComparer.Ordinal);
            var origins = library.CanReadConnections
                ? library
                    .Origins()
                    .Select(origin => new
                    {
                        id = origin.Id,
                        provider = origin.Provider,
                        externalId = origin.ExternalId,
                        label = origin.Label,
                        local = origin.Local,
                        connected = origin.Connected,
                        lastSync = origin.LastSync,
                        revision = origin.Revision,
                        count = originCounts.GetValueOrDefault(origin.Id),
                        hasNews = curation.HasNews(origin),
                    })
                    .ToArray()
                : [];

            return Json(
                new
                {
                    permissions = new
                    {
                        canAdd = library.CanAddGames,
                        canViewSources = library.CanReadConnections,
                        canManageSources = library.CanManageConnections,
                    },
                    providers = connections
                        .Providers.OrderBy(p => p.Id, StringComparer.Ordinal)
                        .Select(p => new
                        {
                            id = p.Id,
                            usesToken = p.UsesToken,
                            syncOnConnect = p.SyncOnConnect,
                            credentialLabel = p.CredentialLabel,
                            signInPage = p.SignInPage.AbsoluteUri,
                        })
                        .ToArray(),
                    catalogProviders = catalogList
                        .Select(c => c.ProviderId)
                        .Concat(connections.Providers.Select(p => p.Id))
                        .Distinct(StringComparer.Ordinal)
                        .Order(StringComparer.Ordinal)
                        .ToArray(),
                    offlineCatalogs = catalogList
                        .OrderBy(c => c.ProviderId, StringComparer.Ordinal)
                        .Select(c => new
                        {
                            providerId = c.ProviderId,
                            databasePath = c.DatabasePath,
                            available = c.AvailableCatalog is not null,
                        })
                        .ToArray(),
                    scanners = connections
                        .Scanners.OrderBy(s => s.Id, StringComparer.Ordinal)
                        .Select(s => new
                        {
                            id = s.Id,
                            name = s.Name,
                            description = s.Description,
                        })
                        .ToArray(),
                    origins,
                    categories = shelf
                        .SelectMany(item => item.Categories)
                        .Distinct(StringComparer.Ordinal)
                        .Order(StringComparer.Ordinal)
                        .ToArray(),
                    providerFilters = shelf
                        .SelectMany(item => item.Providers)
                        .Distinct(StringComparer.Ordinal)
                        .Order(StringComparer.Ordinal)
                        .ToArray(),
                    scopeCounts = new
                    {
                        all = shelf.Count,
                        installed = shelf.Count(item => item.Installations > 0),
                        online = shelf.Count(item => item.Accounts > 0),
                        needsMatch = shelf.Count(item => item.NeedsMatch),
                    },
                    editableFields = GameField.EditableNames,
                }
            );
        });

    private static IResult Shelf(
        GameLibrary library,
        string? query,
        string? category,
        string? provider,
        string? scope,
        string? sort,
        string? connection
    ) =>
        Handle(() =>
        {
            var items = library.FilteredShelf(
                query ?? string.Empty,
                string.IsNullOrWhiteSpace(category) ? null : category,
                string.IsNullOrWhiteSpace(provider) ? null : provider,
                string.IsNullOrWhiteSpace(scope) ? "All" : scope,
                string.IsNullOrWhiteSpace(sort) ? "Title" : sort,
                string.IsNullOrWhiteSpace(connection) ? null : connection
            );
            return Json(new { items });
        });

    private static IResult GetGame(string id, GameLibrary library, GameCuration curation) =>
        Handle(() => Json(BuildGameDetail(library, curation, id)));

    private static Task<IResult> AddGameAsync(HttpRequest request, GameLibrary library, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.AddGame>(request, token);
            if (string.IsNullOrWhiteSpace(body.Title))
                return BadRequest("A game title is required.");
            var entry = library.Add(body.Title.Trim());
            return Json(entry, StatusCodes.Status201Created);
        });

    private static Task<IResult> SearchCatalogAsync(
        string? provider,
        string? query,
        GameCuration curation,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(query))
                return BadRequest("Both provider and query are required.");
            var items = await curation.SearchAsync(provider, query, token);
            return Json(new { items });
        });

    private static Task<IResult> ImportCatalogAsync(
        HttpRequest request,
        GameCuration curation,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.ImportCatalog>(request, token);
            if (string.IsNullOrWhiteSpace(body.Provider) || string.IsNullOrWhiteSpace(body.SourceId))
                return BadRequest("Both provider and sourceId are required.");
            var entry = await curation.LinkAsync(body.GameId, new(body.Provider, body.SourceId), token);
            return Json(entry, StatusCodes.Status201Created);
        });

    private static Task<IResult> BindConnectionAsync(
        HttpRequest request,
        [FromServices] GameConnections connections,
        ResourceAccess access,
        PendingConnections pending,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.BindConnection>(request, token);
            if (string.IsNullOrWhiteSpace(body.Provider))
                return BadRequest("A provider is required.");
            var result = await pending.StartAsync(
                connections,
                access,
                body.Provider,
                body.PersonalToken ?? string.Empty,
                token
            );
            return Json(
                result,
                string.Equals(result.Status, "pending", StringComparison.Ordinal)
                    ? StatusCodes.Status202Accepted
                    : StatusCodes.Status200OK
            );
        });

    private static IResult PendingConnectionStatus(
        string pendingId,
        ResourceAccess access,
        PendingConnections pending
    ) => Handle(() => Json(pending.GetStatus(pendingId, access.Account)));

    private static Task<IResult> SyncConnectionAsync(
        string id,
        [FromServices] GameConnections connections,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var syncedCount = await connections.SyncAsync(id, token);
            return Json(new { connectionId = id, syncedCount });
        });

    private static IResult DisconnectConnection(string id, GameLibrary library) =>
        Handle(() =>
        {
            library.Disconnect(id);
            return Json(new { connectionId = id, disconnected = true });
        });

    private static Task<IResult> FollowLibraryNewsAsync(
        string id,
        HttpRequest request,
        GameCuration curation,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var refresh = true;
            if (request.ContentLength is not 0)
            {
                var body = await TryReadJsonAsync<GamesRequests.FollowLibraryNews>(request, token);
                if (body is not null)
                    refresh = body.Refresh;
            }
            var followedCount = await curation.FollowLibraryNewsAsync(id, token, refresh);
            return Json(new { connectionId = id, followedCount });
        });

    private static Task<IResult> ScanAsync(
        HttpRequest request,
        [FromServices] GameConnections connections,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.Scan>(request, token);
            if (string.IsNullOrWhiteSpace(body.Scanner) || string.IsNullOrWhiteSpace(body.Root))
                return BadRequest("Both scanner and root are required.");
            var summary = await connections.ScanAsync(body.Scanner, body.Root, token);
            return Json(summary);
        });

    private static Task<IResult> CandidatesAsync(string id, GameCuration curation, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var candidates = await curation.CandidatesAsync(id, token);
            return Json(new { candidates });
        });

    private static Task<IResult> LinkCatalogAsync(
        string id,
        HttpRequest request,
        GameLibrary library,
        GameCuration curation,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.LinkCatalog>(request, token);
            if (string.IsNullOrWhiteSpace(body.Provider) || string.IsNullOrWhiteSpace(body.SourceId))
                return BadRequest("Both provider and sourceId are required.");
            await curation.LinkAsync(id, new(body.Provider, body.SourceId), token);
            return Json(BuildGameDetail(library, curation, id));
        });

    private static IResult UnlinkCatalog(
        string id,
        string? provider,
        string? sourceId,
        GameLibrary library,
        GameCuration curation
    ) =>
        Handle(() =>
        {
            if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(sourceId))
                return BadRequest("Both provider and sourceId are required.");
            library.Unlink(id, provider, sourceId);
            return Json(BuildGameDetail(library, curation, id));
        });

    private static Task<IResult> FillMetadataAsync(
        string id,
        GameLibrary library,
        GameCuration curation,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var linkedCount = await curation.FillAsync(id, token);
            return Json(
                new
                {
                    gameId = id,
                    linkedCount,
                    game = BuildGameDetail(library, curation, id),
                }
            );
        });

    private static Task<IResult> PatchFieldsAsync(
        string id,
        HttpRequest request,
        GameLibrary library,
        GameCuration curation,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.PatchFields>(request, token);
            if (body.Title is null && body.Categories is null && (body.Fields is null || body.Fields.Count == 0))
                return BadRequest("Provide at least one field, title or categories update.");
            library.UpdateMetadata(id, body.Title, body.Categories, body.Fields);
            return Json(BuildGameDetail(library, curation, id));
        });

    private static Task<IResult> AssignObservationAsync(
        HttpRequest request,
        GameLibrary library,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.AssignObservation>(request, token);
            library.Assign(body.Connection, body.Evidence, body.GameId);
            return Json(new { assigned = true });
        });

    private static Task<IResult> SplitObservationAsync(
        HttpRequest request,
        GameLibrary library,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.SplitObservation>(request, token);
            var entry = library.Split(body.Connection, body.Evidence, body.Title);
            return Json(entry, StatusCodes.Status201Created);
        });

    private static Task<IResult> FollowGameNewsAsync(string id, GameCuration curation, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var feeds = await curation.FollowNewsAsync(id, token);
            return Json(new { gameId = id, feeds });
        });

    private static object BuildGameDetail(GameLibrary library, GameCuration curation, string id)
    {
        var details = library.Show(id);
        return new
        {
            entry = details.Entry,
            canEdit = library.CanEditGame(id),
            hasNews = curation.HasNews(details),
            fields = details.Fields,
            overrides = details.Overrides,
            sources = details.Sources,
            sessions = details.Sessions,
            availability = details.Availability,
        };
    }

    private static IResult Json(object value, int statusCode = StatusCodes.Status200OK) =>
        Results.Json(value, JsonOptions, statusCode: statusCode);

    private static IResult BadRequest(string message) => Json(new { error = message }, StatusCodes.Status400BadRequest);

    private static async Task<T> ReadJsonAsync<T>(HttpRequest request, CancellationToken token) =>
        await JsonSerializer.DeserializeAsync<T>(request.Body, JsonOptions, token)
        ?? throw new ArgumentException("Request body is required.", nameof(request));

    private static async Task<T?> TryReadJsonAsync<T>(HttpRequest request, CancellationToken token)
    {
        using var reader = new StreamReader(request.Body, leaveOpen: true);
        var text = await reader.ReadToEndAsync(token);
        return string.IsNullOrWhiteSpace(text) ? default : JsonSerializer.Deserialize<T>(text, JsonOptions);
    }

    private static IResult Handle(Func<IResult> call)
    {
        try
        {
            return call();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return ErrorResult(error);
        }
    }

    private static async Task<IResult> HandleAsync(Func<Task<IResult>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return ErrorResult(error);
        }
    }

    private static IResult ErrorResult(Exception error)
    {
        var code = error switch
        {
            AccessRequiredException => StatusCodes.Status401Unauthorized,
            AccessDeniedException => StatusCodes.Status403Forbidden,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            ArgumentException or FormatException or JsonException => StatusCodes.Status400BadRequest,
            InstanceUnavailableException => StatusCodes.Status503ServiceUnavailable,
            InvalidOperationException or WorkflowUnavailableException => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };
        return Json(new { error = error.GetBaseException().Message }, code);
    }
}
