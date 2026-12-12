using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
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
        group.MapDelete("/games/{id}/link", UnlinkCatalogAsync);
        group.MapPost("/games/{id}/fill", FillMetadataAsync);
        group.MapPatch("/games/{id}/fields", PatchFieldsAsync);
        group.MapPost("/observations/assign", AssignObservationAsync);
        group.MapPost("/observations/split", SplitObservationAsync);
        group.MapPost("/games/{id}/news", FollowGameNewsAsync);
    }

    private static IResult Overview(
        GameOperations operations,
        GameLibrary library,
        IEnumerable<SqliteGameProvider> catalogs
    ) =>
        Handle(() =>
        {
            var shelf = library.Shelf();
            var catalogList = catalogs.ToArray();
            var originCounts = operations.CanViewSources
                ? operations.ConnectionCounts()
                : new Dictionary<string, int>(StringComparer.Ordinal);
            var origins = operations.CanViewSources
                ? operations
                    .Connections()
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
                        hasNews = operations.HasNews(origin),
                    })
                    .ToArray()
                : [];

            return Json(
                new
                {
                    permissions = new
                    {
                        canAdd = operations.CanAdd,
                        canViewSources = operations.CanViewSources,
                        canManageSources = operations.CanManageSources,
                    },
                    providers = operations
                        .Platforms.OrderBy(p => p.Id, StringComparer.Ordinal)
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
                        .Concat(operations.Platforms.Select(p => p.Id))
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
                    scanners = operations
                        .InstallationScanners.OrderBy(s => s.Id, StringComparer.Ordinal)
                        .Select(s => new { id = s.Id })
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
        GameOperations operations,
        string? query,
        string? category,
        string? provider,
        string? scope,
        string? sort,
        string? connection
    ) =>
        Handle(() =>
        {
            var items = operations.Shelf(
                query ?? string.Empty,
                string.IsNullOrWhiteSpace(category) ? null : category,
                string.IsNullOrWhiteSpace(provider) ? null : provider,
                string.IsNullOrWhiteSpace(scope) ? "All" : scope,
                string.IsNullOrWhiteSpace(sort) ? "Title" : sort,
                string.IsNullOrWhiteSpace(connection) ? null : connection
            );
            return Json(new { items });
        });

    private static IResult GetGame(string id, GameOperations operations) =>
        Handle(() => Json(BuildGameDetail(operations, id)));

    private static Task<IResult> AddGameAsync(
        HttpRequest request,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.AddGame>(request, token);
            if (string.IsNullOrWhiteSpace(body.Title))
                return BadRequest("A game title is required.");
            var entry = operations.Add(body.Title.Trim());
            return Json(entry, StatusCodes.Status201Created);
        });

    private static Task<IResult> SearchCatalogAsync(
        string? provider,
        string? query,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(query))
                return BadRequest("Both provider and query are required.");
            var items = await operations.Search(provider, query, token);
            return Json(new { items });
        });

    private static Task<IResult> ImportCatalogAsync(
        HttpRequest request,
        IWorkflowExecutor workflows,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.ImportCatalog>(request, token);
            if (string.IsNullOrWhiteSpace(body.Provider) || string.IsNullOrWhiteSpace(body.SourceId))
                return BadRequest("Both provider and sourceId are required.");
            var entry = await new ProviderOperations(body.Provider, workflows).Import(
                body.SourceId,
                token,
                body.GameId
            );
            return Json(entry, StatusCodes.Status201Created);
        });

    private static Task<IResult> BindConnectionAsync(
        HttpRequest request,
        GameOperations operations,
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
                operations,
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

    private static Task<IResult> SyncConnectionAsync(string id, GameOperations operations, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var syncedCount = await operations.Sync(id, token);
            return Json(new { connectionId = id, syncedCount });
        });

    private static IResult DisconnectConnection(string id, GameOperations operations) =>
        Handle(() =>
        {
            operations.Disconnect(id);
            return Json(new { connectionId = id, disconnected = true });
        });

    private static Task<IResult> FollowLibraryNewsAsync(
        string id,
        HttpRequest request,
        GameOperations operations,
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
            var followedCount = await operations.FollowLibraryNews(id, token, refresh);
            return Json(new { connectionId = id, followedCount });
        });

    private static Task<IResult> ScanAsync(HttpRequest request, GameOperations operations, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.Scan>(request, token);
            if (string.IsNullOrWhiteSpace(body.Scanner) || string.IsNullOrWhiteSpace(body.Root))
                return BadRequest("Both scanner and root are required.");
            var summary = await operations.Scan(body.Scanner, body.Root, token);
            return Json(summary);
        });

    private static Task<IResult> CandidatesAsync(string id, GameOperations operations, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var candidates = await operations.Candidates(id, token);
            return Json(new { candidates });
        });

    private static Task<IResult> LinkCatalogAsync(
        string id,
        HttpRequest request,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.LinkCatalog>(request, token);
            if (string.IsNullOrWhiteSpace(body.Provider) || string.IsNullOrWhiteSpace(body.SourceId))
                return BadRequest("Both provider and sourceId are required.");
            await operations.Link(id, body.Provider, body.SourceId, token);
            return Json(BuildGameDetail(operations, id));
        });

    private static Task<IResult> UnlinkCatalogAsync(
        string id,
        string? provider,
        string? sourceId,
        HttpRequest request,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(sourceId))
            {
                var body = await TryReadJsonAsync<GamesRequests.LinkCatalog>(request, token);
                provider ??= body?.Provider;
                sourceId ??= body?.SourceId;
            }
            if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(sourceId))
                return BadRequest("Both provider and sourceId are required.");
            operations.Unlink(id, provider, sourceId);
            return Json(BuildGameDetail(operations, id));
        });

    private static Task<IResult> FillMetadataAsync(string id, GameOperations operations, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var linkedCount = await operations.Fill(id, token);
            return Json(
                new
                {
                    gameId = id,
                    linkedCount,
                    game = BuildGameDetail(operations, id),
                }
            );
        });

    private static Task<IResult> PatchFieldsAsync(
        string id,
        HttpRequest request,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.PatchFields>(request, token);
            var updates = new Dictionary<string, string?>(StringComparer.Ordinal);
            if (body.Fields is not null)
                foreach (var (key, value) in body.Fields)
                    updates[key] = value;
            if (!string.IsNullOrWhiteSpace(body.Field))
                updates[body.Field] = body.Value;

            if (body.Title is not null || body.Categories is not null)
            {
                var current = operations.Show(id);
                var title = body.Title is not null ? body.Title.Trim() : current.Entry.Title;
                var categories = body.Categories ?? current.Entry.Categories;
                operations.EditInfo(id, title, categories, updates);
            }
            else if (updates.Count > 0)
            {
                foreach (var (field, value) in updates)
                    operations.SetField(id, field, value);
            }
            else
                return BadRequest("Provide at least one field, title or categories update.");

            return Json(BuildGameDetail(operations, id));
        });

    private static Task<IResult> AssignObservationAsync(
        HttpRequest request,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.AssignObservation>(request, token);
            operations.Assign(body.Connection, body.Evidence, body.GameId);
            return Json(new { assigned = true });
        });

    private static Task<IResult> SplitObservationAsync(
        HttpRequest request,
        GameOperations operations,
        CancellationToken token
    ) =>
        HandleAsync(async () =>
        {
            var body = await ReadJsonAsync<GamesRequests.SplitObservation>(request, token);
            var entry = operations.Split(body.Connection, body.Evidence, body.Title);
            return Json(entry, StatusCodes.Status201Created);
        });

    private static Task<IResult> FollowGameNewsAsync(string id, GameOperations operations, CancellationToken token) =>
        HandleAsync(async () =>
        {
            var feeds = await operations.FollowNews(id, token);
            return Json(new { gameId = id, feeds });
        });

    private static object BuildGameDetail(GameOperations operations, string id)
    {
        var details = operations.Show(id);
        return new
        {
            entry = details.Entry,
            canEdit = operations.CanEdit(id),
            hasNews = operations.HasNews(details),
            fields = details.Fields,
            overrides = details.Overrides,
            sources = details.Sources,
            sessions = details.Sessions,
            availability = details.Availability,
            installations = details.Availability.Where(item => item.Location is not null).ToArray(),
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
