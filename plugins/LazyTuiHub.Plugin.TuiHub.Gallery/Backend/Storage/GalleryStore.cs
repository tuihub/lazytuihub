using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed partial class GalleryStore(
    PluginSqliteDatabase db,
    ResourceNode spaceNode,
    GalleryThumbnailer thumbnailer,
    IEnumerable<IGalleryScanner> scanners,
    IEnumerable<IGalleryCatalog> catalogs,
    IEnumerable<GalleryAccountProvider> accountProviders,
    IServiceProvider services,
    HttpClient http,
    IDataProtectionProvider protection,
    IWorkflowExecutor? workflows = null,
    IPluginAvailability? availability = null,
    IWebEventBroadcaster? broadcaster = null
)
{
    internal const string Collection = "items";
    internal const string OriginsCollection = "origins";
    private const string AccountParam = "$account";
    private const string ItemIdParam = "$itemId";
    private const string ItemIdCol = "item_id";
    private const string TitleField = "title";
    private const string SearchSubtitleSeparator = " · ";
    private const int MaxColorSearchResults = 200;

    private static readonly Comparer<double> DescendingDoubleComparer = Comparer<double>.Create(
        static (left, right) => right.CompareTo(left)
    );

    private readonly ResourceNode itemsNode = spaceNode.Child(Collection);
    private readonly ResourceNode originsNode = spaceNode.Child(OriginsCollection);
    private readonly IGalleryScanner[] registeredScanners = scanners.ToArray();
    private readonly IGalleryCatalog[] registeredCatalogs = catalogs.ToArray();
    private readonly GalleryAccountProvider[] registeredAccountProviders = accountProviders.ToArray();
    private readonly ConcurrentDictionary<string, Dictionary<string, byte[]>> palettesByAccount = new(
        StringComparer.Ordinal
    );

    public bool CanEdit => itemsNode.Allows(AccessMode.Read | AccessMode.Write);

    public bool CanManageOrigins => originsNode.Allows(AccessMode.Read | AccessMode.Write);

    public bool CanEditItem(string itemId) => itemsNode.Child(itemId).Allows(AccessMode.Read | AccessMode.Write);

    public string ResourceUriForItem(string itemId) => itemsNode.Child(itemId).ResolveUri();

    public string ThumbnailFilePath(string sha256) => thumbnailer.ThumbnailPath(sha256);

    public GalleryInspection Inspect()
    {
        var items = LoadReadableItems();
        var origins = CanManageOrigins || originsNode.Allows(AccessMode.Read) ? LoadConnections() : [];
        var categories = items
            .Select(item => item.Category)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var creators = items
            .Select(item => item.Creator)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var tags = items
            .SelectMany(item => item.Tags)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var linkedGames = items
            .Where(item => !string.IsNullOrWhiteSpace(item.GameId))
            .GroupBy(item => item.GameId, StringComparer.Ordinal)
            .Select(group => new GalleryInspection.LinkedGameSummary(
                group.Key,
                group.Select(item => item.GameTitle).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)) ?? group.Key,
                group.Count()
            ))
            .OrderBy(facet => facet.GameTitle, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new GalleryInspection(
            CanEdit: CanEdit,
            CanManageOrigins: CanManageOrigins,
            Scanners: registeredScanners
                .Select(s => new GalleryScannerSummary(s.Id, s.DisplayName, s.Description))
                .ToArray(),
            Origins: origins,
            AccountProviders: registeredAccountProviders
                .Select(p => new GalleryAccountProviderSummary(
                    p.Id,
                    p.DisplayName,
                    p.SignInPage.ToString(),
                    p.UsesToken,
                    p.CredentialLabel
                ))
                .ToArray(),
            Catalogs: registeredCatalogs
                .Select(c => new GalleryCatalogSummary(
                    c.ProviderId,
                    c.DisplayName,
                    c.IsAvailable,
                    c.SupportsHashLookup,
                    c.StatusDetail
                ))
                .ToArray(),
            AllCount: items.Length,
            LocalCount: items.Count(item => item.HasLocal),
            OnlineCount: items.Count(item => item.HasOnline),
            SetCount: items.Count(item => item.Pages.Count >= 2),
            NeedsMatchCount: items.Count(item => item.NeedsMatch),
            FavoriteCount: items.Count(item => item.Favorite),
            Categories: categories,
            Creators: creators,
            Tags: tags,
            LinkedGames: linkedGames
        );
    }

    public IReadOnlyList<GalleryItemRecord> Query(GalleryQueryFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var paintedCells = SpatialColorPalette.ParseGrid(filter.ColorGrid);
        var candidates = FilterItemMetadata(LoadReadableItems(), filter);

        var aspectBucket = string.IsNullOrWhiteSpace(filter.AspectBucket)
            ? null
            : filter.AspectBucket.Trim().ToLowerInvariant();
        var originId = string.IsNullOrWhiteSpace(filter.OriginId) ? null : filter.OriginId.Trim();
        var sort = string.IsNullOrWhiteSpace(filter.Sort) ? "recent" : filter.Sort.Trim().ToLowerInvariant();

        if (paintedCells.Length == 0)
        {
            if (aspectBucket is not null || originId is not null)
                candidates = candidates.Where(item => ItemMatchesPageAndOrigin(item, aspectBucket, originId));
            return SortItems(candidates, sort).ToArray();
        }

        return RankByColorGrid(candidates, paintedCells, aspectBucket, originId, sort);
    }

    private static IEnumerable<GalleryItemRecord> FilterItemMetadata(
        IEnumerable<GalleryItemRecord> items,
        GalleryQueryFilter filter
    )
    {
        var scope = string.IsNullOrWhiteSpace(filter.Scope) ? "all" : filter.Scope.Trim().ToLowerInvariant();
        var category = string.IsNullOrWhiteSpace(filter.Category) ? null : filter.Category.Trim();
        var creator = string.IsNullOrWhiteSpace(filter.Creator) ? null : filter.Creator.Trim();
        var tag = string.IsNullOrWhiteSpace(filter.Tag) ? null : filter.Tag.Trim();
        var gameId = string.IsNullOrWhiteSpace(filter.GameId) ? null : filter.GameId.Trim();
        var needle = string.IsNullOrWhiteSpace(filter.Query) ? null : filter.Query.Trim();

        return items.Where(item => MatchesMetadataFilter(item, scope, category, creator, tag, gameId, needle));
    }

    private static bool MatchesMetadataFilter(
        GalleryItemRecord item,
        string scope,
        string? category,
        string? creator,
        string? tag,
        string? gameId,
        string? needle
    ) =>
        MatchesScope(item, scope)
        && (category is null || string.Equals(item.Category, category, StringComparison.OrdinalIgnoreCase))
        && (creator is null || string.Equals(item.Creator, creator, StringComparison.OrdinalIgnoreCase))
        && (tag is null || item.Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)))
        && (gameId is null || string.Equals(item.GameId, gameId, StringComparison.Ordinal))
        && (needle is null || MatchesQuery(item, needle));

    private static bool MatchesScope(GalleryItemRecord item, string scope) =>
        scope switch
        {
            "local" => item.HasLocal,
            "online" => item.HasOnline,
            "sets" => item.Pages.Count >= 2,
            "needs-match" => item.NeedsMatch,
            "favorites" => item.Favorite,
            _ => true,
        };

    private static bool ItemMatchesPageAndOrigin(GalleryItemRecord item, string? aspectBucket, string? originId)
    {
        var matchesOrigin =
            originId is null
            || item.Pages.Any(page =>
                page.Observations.Any(obs => string.Equals(obs.OriginId, originId, StringComparison.Ordinal))
            )
            || (item.AccountObservations ?? []).Any(obs =>
                string.Equals(obs.ConnectionId, originId, StringComparison.Ordinal)
            );
        if (!matchesOrigin)
            return false;
        if (aspectBucket is null)
            return true;
        return item.Pages.Any(page => string.Equals(page.AspectBucket, aspectBucket, StringComparison.Ordinal));
    }

    private static bool PageMatchesColorFilters(
        GalleryItemRecord item,
        GalleryAssetRecord page,
        string? aspectBucket,
        string? originId
    )
    {
        if (aspectBucket is not null && !string.Equals(page.AspectBucket, aspectBucket, StringComparison.Ordinal))
            return false;
        if (originId is null)
            return true;
        return page.Observations.Any(obs => string.Equals(obs.OriginId, originId, StringComparison.Ordinal))
            || (item.AccountObservations ?? []).Any(obs =>
                string.Equals(obs.ConnectionId, originId, StringComparison.Ordinal)
            );
    }

    private static IOrderedEnumerable<GalleryItemRecord> SortItems(IEnumerable<GalleryItemRecord> items, string sort) =>
        sort switch
        {
            "captured" => items
                .OrderByDescending(item => item.CapturedAt ?? item.CreatedAt)
                .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase),
            TitleField => items.OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase),
            "rating" => items
                .OrderByDescending(item => item.Rating)
                .ThenByDescending(item => item.Favorite)
                .ThenByDescending(item => item.CreatedAt),
            "size" => items
                .OrderByDescending(item => item.Pages.Sum(p => p.SizeBytes))
                .ThenByDescending(item => item.CreatedAt),
            _ => items.OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id, StringComparer.Ordinal),
        };

    private GalleryItemRecord[] RankByColorGrid(
        IEnumerable<GalleryItemRecord> candidates,
        SpatialColorPalette.ColorCellQuery[] paintedCells,
        string? aspectBucket,
        string? originId,
        string secondarySort
    )
    {
        var palettes = GetAccountPalettes();
        if (palettes.Count == 0)
            return [];

        var heap = new PriorityQueue<(GalleryItemRecord Item, double Distance), double>(DescendingDoubleComparer);

        foreach (var item in candidates)
        {
            var threshold =
                heap.Count < MaxColorSearchResults ? SpatialColorPalette.MaxNormalizedDistance : heap.Peek().Distance;
            var (bestDistance, bestPageIndex) = ScoreItemPages(
                item,
                palettes,
                paintedCells,
                aspectBucket,
                originId,
                threshold
            );
            if (bestDistance > SpatialColorPalette.MaxNormalizedDistance)
                continue;

            var matched = item with { MatchedPageIndex = bestPageIndex };
            if (heap.Count < MaxColorSearchResults)
                heap.Enqueue((matched, bestDistance), bestDistance);
            else if (bestDistance < heap.Peek().Distance)
                heap.DequeueEnqueue((matched, bestDistance), bestDistance);
        }

        var scored = new List<(GalleryItemRecord Item, double Distance)>(heap.Count);
        while (heap.TryDequeue(out var entry, out _))
            scored.Add(entry);

        return OrderScoredResults(scored, secondarySort);
    }

    private static (double BestDistance, int BestPageIndex) ScoreItemPages(
        GalleryItemRecord item,
        Dictionary<string, byte[]> palettes,
        SpatialColorPalette.ColorCellQuery[] paintedCells,
        string? aspectBucket,
        string? originId,
        double threshold
    )
    {
        var bestDistance = double.PositiveInfinity;
        var bestPageIndex = 0;
        var cutoff = threshold;

        for (var idx = 0; idx < item.Pages.Count; idx++)
        {
            var page = item.Pages[idx];
            if (!PageMatchesColorFilters(item, page, aspectBucket, originId))
                continue;
            if (!palettes.TryGetValue(page.Id, out var blob))
                continue;

            var distance = SpatialColorPalette.ScoreDistance(blob, paintedCells, cutoff);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestPageIndex = idx;
                cutoff = Math.Min(cutoff, distance);
            }
        }

        return (bestDistance, bestPageIndex);
    }

    private static GalleryItemRecord[] OrderScoredResults(
        List<(GalleryItemRecord Item, double Distance)> scored,
        string secondarySort
    )
    {
        var primary = scored.OrderBy(entry => entry.Distance);
        var ordered = secondarySort switch
        {
            "captured" => primary
                .ThenByDescending(entry => entry.Item.CapturedAt ?? entry.Item.CreatedAt)
                .ThenBy(entry => entry.Item.Title, StringComparer.OrdinalIgnoreCase),
            TitleField => primary.ThenBy(entry => entry.Item.Title, StringComparer.OrdinalIgnoreCase),
            "rating" => primary
                .ThenByDescending(entry => entry.Item.Rating)
                .ThenByDescending(entry => entry.Item.Favorite)
                .ThenByDescending(entry => entry.Item.CreatedAt),
            "size" => primary
                .ThenByDescending(entry => entry.Item.Pages.Sum(p => p.SizeBytes))
                .ThenByDescending(entry => entry.Item.CreatedAt),
            _ => primary
                .ThenByDescending(entry => entry.Item.CreatedAt)
                .ThenBy(entry => entry.Item.Id, StringComparer.Ordinal),
        };
        return ordered.Select(entry => entry.Item).ToArray();
    }

    private Dictionary<string, byte[]> GetAccountPalettes() =>
        palettesByAccount.GetOrAdd(itemsNode.CurrentSpace, _ => LoadAccountPalettes());

    private Dictionary<string, byte[]> LoadAccountPalettes()
    {
        var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using var connection = db.OpenScoped(itemsNode);
        using var command = Command(
            connection,
            null,
            """
            SELECT id, spatial_palette
            FROM assets
            WHERE account = $account AND spatial_palette IS NOT NULL
            """
        );
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var blob = (byte[])reader.GetValue(1);
            if (blob.Length == SpatialColorPalette.BlobLength)
                map[reader.GetString(0)] = blob;
        }
        return map;
    }

    private void InvalidateAccountPalettes() => palettesByAccount.TryRemove(itemsNode.CurrentSpace, out _);

    public GalleryItemRecord InspectItem(string itemId)
    {
        var itemNode = itemsNode.Child(itemId);
        if (!itemNode.Allows(AccessMode.Read))
            throw new KeyNotFoundException(ItemNotFoundMessage);
        using var connection = db.OpenScoped(itemNode);
        return LoadSingleItem(connection, null, itemId) ?? throw new KeyNotFoundException(ItemNotFoundMessage);
    }

    public MediaAssetLocation ResolveMediaAsset(string assetId)
    {
        using var connection = db.OpenScoped(itemsNode);
        using var command = Command(
            connection,
            null,
            """
            SELECT a.id, a.item_id, a.sha256, a.format,
                   (SELECT o.path FROM observations o
                    WHERE o.account = a.account AND o.asset_id = a.id AND o.present = 1
                    ORDER BY o.mtime_unix DESC LIMIT 1) AS active_path
            FROM assets a
            WHERE a.account = $account AND a.id = $assetId
            """,
            ("$assetId", assetId)
        );
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new KeyNotFoundException("Gallery asset not found.");

        var itemId = reader.GetString(reader.GetOrdinal(ItemIdCol));
        var sha256 = reader.GetString(reader.GetOrdinal("sha256"));
        var format = reader.GetString(reader.GetOrdinal("format"));
        var pathOrdinal = reader.GetOrdinal("active_path");
        var activePath = reader.IsDBNull(pathOrdinal) ? null : reader.GetString(pathOrdinal);

        if (!itemsNode.Child(itemId).Allows(AccessMode.Read))
            throw new KeyNotFoundException("Gallery asset not found.");
        return new MediaAssetLocation(assetId, itemId, sha256, format, activePath);
    }

    public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string text, int limit)
    {
        if (string.IsNullOrWhiteSpace(text) || limit <= 0)
            return [];
        var needle = text.Trim();
        var items = LoadReadableItems();
        var hits = new List<PluginSearchHit>();
        foreach (var item in items.Where(candidate => MatchesQuery(candidate, needle)).Take(limit))
        {
            var subtitleParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Creator))
                subtitleParts.Add(item.Creator);
            if (!string.IsNullOrWhiteSpace(item.GameTitle))
                subtitleParts.Add(item.GameTitle);
            if (item.Pages.Count > 1)
                subtitleParts.Add(string.Create(CultureInfo.InvariantCulture, $"{item.Pages.Count} pages"));

            hits.Add(
                new PluginSearchHit(
                    "Gallery",
                    item.Title,
                    ResourceUriForItem(item.Id),
                    subtitleParts.Count > 0 ? string.Join(SearchSubtitleSeparator, subtitleParts) : item.Category
                )
            );
        }
        return hits;
    }

    private GalleryItemRecord[] LoadReadableItems()
    {
        using var connection = db.OpenScoped(itemsNode);
        var readableIds = itemsNode.ReadableChildrenJson();
        var excludedIds = itemsNode.ExcludedChildrenJson();
        var itemShells = new List<ItemRow>();

        using (
            var command = Command(
                connection,
                null,
                """
                SELECT id, category, title, creator, source_uri, game_id, game_title, external_hint,
                       tags, favorite, rating, notes, captured_at, created_at
                FROM items
                WHERE account = $account
                  AND ($ids IS NULL OR id IN (SELECT value FROM json_each($ids)))
                  AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
                """,
                ("$ids", readableIds),
                ("$excluded", excludedIds)
            )
        )
        {
            using var reader = command.ExecuteReader();
            while (reader.Read())
                itemShells.Add(ReadItemRow(reader));
        }

        if (itemShells.Count == 0)
            return [];

        var (localObsByAsset, accountObsByItem) = LoadObservations(connection, null);
        var assetsByItem = LoadAssetsByItem(connection, null, localObsByAsset);
        var sourcesByItem = LoadSourcesByItem(connection, null);
        var overridesByItem = LoadOverridesByItem(connection, null);

        return itemShells
            .Select(shell =>
                ResolveItemRecord(
                    shell,
                    assetsByItem.GetValueOrDefault(shell.Id) ?? [],
                    sourcesByItem.GetValueOrDefault(shell.Id) ?? [],
                    accountObsByItem.GetValueOrDefault(shell.Id) ?? [],
                    overridesByItem.GetValueOrDefault(shell.Id)
                )
            )
            .ToArray();
    }

    private GalleryItemRecord? LoadSingleItem(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string itemId
    )
    {
        ItemRow? shell = null;
        using (
            var command = Command(
                connection,
                transaction,
                """
                SELECT id, category, title, creator, source_uri, game_id, game_title, external_hint,
                       tags, favorite, rating, notes, captured_at, created_at
                FROM items
                WHERE account = $account AND id = $itemId
                """,
                (ItemIdParam, itemId)
            )
        )
        {
            using var reader = command.ExecuteReader();
            if (reader.Read())
                shell = ReadItemRow(reader);
        }

        if (shell is null)
            return null;

        var (localObsByAsset, accountObsByItem) = LoadObservations(connection, transaction, itemId);
        var pages = LoadItemAssets(connection, transaction, itemId, localObsByAsset);
        var sources = LoadSourcesByItem(connection, transaction, itemId).GetValueOrDefault(itemId) ?? [];
        var overrides = LoadOverridesByItem(connection, transaction, itemId).GetValueOrDefault(itemId);

        return ResolveItemRecord(shell, pages, sources, accountObsByItem.GetValueOrDefault(itemId) ?? [], overrides);
    }

    private List<GalleryAssetRecord> LoadItemAssets(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string itemId,
        Dictionary<string, List<GalleryObservationRecord>> localObsByAsset
    )
    {
        var result = new List<GalleryAssetRecord>();
        using var command = Command(
            connection,
            transaction,
            """
            SELECT id, item_id, page_index, sha256, md5, width, height, aspect_bucket, format,
                   size_bytes, dominant_color, caption, captured_at
            FROM assets
            WHERE account = $account AND item_id = $itemId
            ORDER BY page_index, id
            """,
            (ItemIdParam, itemId)
        );
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            result.Add(ReadAssetRecord(reader, localObsByAsset.GetValueOrDefault(id) ?? []));
        }
        return result;
    }

    private Dictionary<string, List<GalleryAssetRecord>> LoadAssetsByItem(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        Dictionary<string, List<GalleryObservationRecord>> localObsByAsset
    )
    {
        var map = new Dictionary<string, List<GalleryAssetRecord>>(StringComparer.Ordinal);
        using var command = Command(
            connection,
            transaction,
            """
            SELECT id, item_id, page_index, sha256, md5, width, height, aspect_bucket, format,
                   size_bytes, dominant_color, caption, captured_at
            FROM assets
            WHERE account = $account
            ORDER BY item_id, page_index, id
            """
        );
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetString(0);
            var itemId = reader.GetString(1);
            if (!map.TryGetValue(itemId, out var list))
            {
                list = [];
                map[itemId] = list;
            }
            list.Add(ReadAssetRecord(reader, localObsByAsset.GetValueOrDefault(id) ?? []));
        }
        return map;
    }

    private (
        Dictionary<string, List<GalleryObservationRecord>> LocalByAsset,
        Dictionary<string, List<GalleryAccountObservationRecord>> AccountByItem
    ) LoadObservations(SqliteConnection connection, SqliteTransaction? transaction, string? filterItemId = null)
    {
        var localByAsset = new Dictionary<string, List<GalleryObservationRecord>>(StringComparer.Ordinal);
        var accountByItem = new Dictionary<string, List<GalleryAccountObservationRecord>>(StringComparer.Ordinal);
        using var command = filterItemId is null
            ? Command(
                connection,
                transaction,
                """
                SELECT o.connection_id, o.item_id, o.asset_id, o.provider, o.external_id,
                       o.device, o.path, o.file_size, o.mtime_unix, o.status, o.present,
                       COALESCE(c.label, o.provider) AS connection_label
                FROM observations o
                LEFT JOIN connections c ON c.account = o.account AND c.id = o.connection_id
                WHERE o.account = $account
                ORDER BY o.present DESC, o.path, o.external_id
                """
            )
            : Command(
                connection,
                transaction,
                """
                SELECT o.connection_id, o.item_id, o.asset_id, o.provider, o.external_id,
                       o.device, o.path, o.file_size, o.mtime_unix, o.status, o.present,
                       COALESCE(c.label, o.provider) AS connection_label
                FROM observations o
                LEFT JOIN connections c ON c.account = o.account AND c.id = o.connection_id
                WHERE o.account = $account AND o.item_id = $itemId
                ORDER BY o.present DESC, o.path, o.external_id
                """,
                (ItemIdParam, filterItemId)
            );
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var connectionId = reader.GetString(reader.GetOrdinal("connection_id"));
            var itemId = reader.GetString(reader.GetOrdinal(ItemIdCol));
            var assetId = reader.GetString(reader.GetOrdinal("asset_id"));
            var provider = reader.GetString(reader.GetOrdinal("provider"));
            var externalId = reader.GetString(reader.GetOrdinal("external_id"));
            var device = reader.GetString(reader.GetOrdinal("device"));
            var path = reader.GetString(reader.GetOrdinal("path"));
            var fileSize = reader.GetInt64(reader.GetOrdinal("file_size"));
            var mtimeUnix = reader.GetInt64(reader.GetOrdinal("mtime_unix"));
            var status = reader.GetString(reader.GetOrdinal("status"));
            var present = reader.GetInt64(reader.GetOrdinal("present")) != 0;
            var label = reader.GetString(reader.GetOrdinal("connection_label"));

            if (!string.IsNullOrEmpty(assetId))
            {
                AddToMap(
                    localByAsset,
                    assetId,
                    new GalleryObservationRecord(
                        connectionId,
                        assetId,
                        device,
                        path,
                        fileSize,
                        mtimeUnix,
                        present,
                        provider,
                        externalId,
                        status
                    )
                );
            }
            else
            {
                AddToMap(
                    accountByItem,
                    itemId,
                    new GalleryAccountObservationRecord(
                        connectionId,
                        provider,
                        externalId,
                        status,
                        label,
                        path,
                        present
                    )
                );
            }
        }
        return (localByAsset, accountByItem);
    }

    private Dictionary<string, List<GalleryCatalogLinkRecord>> LoadSourcesByItem(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string? filterItemId = null
    )
    {
        var map = new Dictionary<string, List<GalleryCatalogLinkRecord>>(StringComparer.Ordinal);
        using var command = filterItemId is null
            ? Command(
                connection,
                transaction,
                """
                SELECT item_id, provider, external_id, metadata_json, imported_at
                FROM sources
                WHERE account = $account
                ORDER BY imported_at, provider
                """
            )
            : Command(
                connection,
                transaction,
                """
                SELECT item_id, provider, external_id, metadata_json, imported_at
                FROM sources
                WHERE account = $account AND item_id = $itemId
                ORDER BY imported_at, provider
                """,
                (ItemIdParam, filterItemId)
            );
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var itemId = reader.GetString(reader.GetOrdinal(ItemIdCol));
            var provider = reader.GetString(reader.GetOrdinal("provider"));
            var externalId = reader.GetString(reader.GetOrdinal("external_id"));
            var metadataJson = reader.GetString(reader.GetOrdinal("metadata_json"));
            var importedAt = ParseTimestamp(reader.GetString(reader.GetOrdinal("imported_at")));
            var snapshot = JsonSerializer.Deserialize<GalleryCatalogMetadata>(metadataJson);
            AddToMap(
                map,
                itemId,
                new GalleryCatalogLinkRecord(
                    Provider: provider,
                    ExternalId: externalId,
                    Title: snapshot?.Title ?? string.Empty,
                    Creator: snapshot?.Creator ?? string.Empty,
                    Category: snapshot?.Category ?? string.Empty,
                    SourceUri: snapshot?.SourceUri ?? string.Empty,
                    Tags: snapshot?.Tags?.ToArray() ?? [],
                    Summary: snapshot?.Summary ?? string.Empty,
                    CapturedAt: snapshot?.CapturedAt,
                    ImportedAt: importedAt
                )
            );
        }
        return map;
    }

    private Dictionary<string, Dictionary<string, string>> LoadOverridesByItem(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string? filterItemId = null
    )
    {
        var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        using var command = filterItemId is null
            ? Command(
                connection,
                transaction,
                "SELECT item_id, field, value_json FROM overrides WHERE account = $account"
            )
            : Command(
                connection,
                transaction,
                "SELECT item_id, field, value_json FROM overrides WHERE account = $account AND item_id = $itemId",
                (ItemIdParam, filterItemId)
            );
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var itemId = reader.GetString(reader.GetOrdinal(ItemIdCol));
            if (!map.TryGetValue(itemId, out var fields))
            {
                fields = new Dictionary<string, string>(StringComparer.Ordinal);
                map[itemId] = fields;
            }
            fields[reader.GetString(reader.GetOrdinal("field"))] = reader.GetString(reader.GetOrdinal("value_json"));
        }
        return map;
    }

    private List<GalleryOriginRecord> LoadConnections()
    {
        var activeProviders = registeredAccountProviders.ToDictionary(p => p.Id, StringComparer.Ordinal);
        using var connection = db.OpenScoped(originsNode);
        using var command = Command(
            connection,
            null,
            """
            SELECT c.id, c.provider, c.external_id, c.local, c.root_path, c.label, c.credential, c.last_synced,
                   (SELECT COUNT(*) FROM observations obs
                    WHERE obs.account = c.account AND obs.connection_id = c.id AND obs.present = 1) AS asset_count
            FROM connections c
            WHERE c.account = $account
            ORDER BY c.local DESC, c.label, c.root_path
            """
        );
        using var reader = command.ExecuteReader();
        var list = new List<GalleryOriginRecord>();
        while (reader.Read())
        {
            var provider = reader.GetString(reader.GetOrdinal("provider"));
            var externalId = reader.GetString(reader.GetOrdinal("external_id"));
            var isLocal = reader.GetInt64(reader.GetOrdinal("local")) != 0;
            var credential = reader.GetString(reader.GetOrdinal("credential"));
            var syncedOrdinal = reader.GetOrdinal("last_synced");
            var syncedAt = ParseOptionalTimestamp(
                reader.IsDBNull(syncedOrdinal) ? null : reader.GetString(syncedOrdinal)
            );
            var connected =
                isLocal
                || (
                    activeProviders.TryGetValue(provider, out var accountProvider)
                    && (!accountProvider.UsesToken || !string.IsNullOrEmpty(credential))
                );
            list.Add(
                new GalleryOriginRecord(
                    Id: reader.GetString(reader.GetOrdinal("id")),
                    Scanner: provider,
                    RootPath: reader.GetString(reader.GetOrdinal("root_path")),
                    Label: reader.GetString(reader.GetOrdinal("label")),
                    LastSyncedAt: syncedAt,
                    AssetCount: reader.GetInt32(reader.GetOrdinal("asset_count")),
                    Local: isLocal,
                    Connected: connected,
                    ExternalId: externalId
                )
            );
        }
        return list;
    }

    private void NotifyChanged(string action) =>
        broadcaster?.Publish(PluginProject.Id, "gallery.changed", new { action });

    private void TrySyncCalendarFootprint()
    {
        if (availability is null || !availability.IsActive(GalleryCalendarSync.CalendarPluginId))
            return;
        try
        {
            var items = LoadReadableItems();
            GalleryCalendarSync.SyncDailyFootprint(services, itemsNode, items);
        }
        catch (Exception error) when (error is KeyNotFoundException or AccessDeniedException or AccessRequiredException)
        {
            // Calendar ledger sync is best-effort for accounts with Calendar write grants.
        }
    }

    private static bool MatchesQuery(GalleryItemRecord item, string needle) =>
        item.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || item.Category.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || item.Creator.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || item.GameTitle.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || item.ExternalHint.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || item.Notes.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || item.Tags.Any(tag => tag.Contains(needle, StringComparison.OrdinalIgnoreCase))
        || item.Pages.Any(page => page.Caption.Contains(needle, StringComparison.OrdinalIgnoreCase))
        || (item.CatalogLinks ?? []).Any(link =>
            link.Provider.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || link.ExternalId.Contains(needle, StringComparison.OrdinalIgnoreCase)
        );

    private static GalleryItemRecord ResolveItemRecord(
        ItemRow row,
        List<GalleryAssetRecord> pages,
        List<GalleryCatalogLinkRecord> catalogLinks,
        List<GalleryAccountObservationRecord> accountObservations,
        Dictionary<string, string>? overrides
    )
    {
        var title = ResolveStringOverride(
            overrides,
            TitleField,
            FirstNonEmpty(catalogLinks.Select(s => s.Title)),
            row.Title
        );
        var category = ResolveStringOverride(
            overrides,
            "category",
            FirstNonEmpty(catalogLinks.Select(s => s.Category)),
            row.Category
        );
        var creator = ResolveStringOverride(
            overrides,
            "creator",
            FirstNonEmpty(catalogLinks.Select(s => s.Creator)),
            row.Creator
        );
        var sourceUri = ResolveStringOverride(
            overrides,
            "source_uri",
            FirstNonEmpty(catalogLinks.Select(s => s.SourceUri)),
            row.SourceUri
        );
        var notes = ResolveStringOverride(
            overrides,
            "notes",
            string.IsNullOrWhiteSpace(row.Notes) ? FirstNonEmpty(catalogLinks.Select(s => s.Summary)) : row.Notes,
            row.Notes
        );
        var tags = ResolveTagsOverride(overrides, row.Tags, catalogLinks);
        var (gameId, gameTitle) = ResolveGameOverride(overrides, row.GameId, row.GameTitle);
        var capturedAt = row.CapturedAt ?? catalogLinks.Select(s => s.CapturedAt).FirstOrDefault(t => t.HasValue);

        var hasLocal = pages.Any(page => page.Observations.Any(obs => obs.Present));
        var hasOnline = accountObservations.Any(obs => obs.Present);
        var overriddenKeys = overrides is { Count: > 0 } ? overrides.Keys.Order(StringComparer.Ordinal).ToArray() : [];

        return new GalleryItemRecord(
            Id: row.Id,
            Category: string.IsNullOrWhiteSpace(category) ? GalleryScanner.DefaultCategory : category,
            Title: string.IsNullOrWhiteSpace(title) ? row.Title : title,
            Creator: creator,
            SourceUri: sourceUri,
            GameId: gameId,
            GameTitle: gameTitle,
            ExternalHint: row.ExternalHint,
            Tags: tags,
            Favorite: row.Favorite,
            Rating: row.Rating,
            Notes: notes,
            CapturedAt: capturedAt,
            CreatedAt: row.CreatedAt,
            Pages: pages,
            MatchedPageIndex: 0,
            HasLocal: hasLocal,
            HasOnline: hasOnline,
            NeedsMatch: catalogLinks.Count == 0,
            CatalogLinks: catalogLinks,
            AccountObservations: accountObservations,
            OverriddenFields: overriddenKeys
        );
    }

    private static string ResolveStringOverride(
        Dictionary<string, string>? overrides,
        string key,
        string catalogValue,
        string baseValue
    )
    {
        if (overrides is not null && overrides.TryGetValue(key, out var json))
            return JsonSerializer.Deserialize<string>(json) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(catalogValue) ? catalogValue : baseValue;
    }

    private static string[] ResolveTagsOverride(
        Dictionary<string, string>? overrides,
        string[] baseTags,
        List<GalleryCatalogLinkRecord> links
    )
    {
        if (overrides is not null && overrides.TryGetValue("tags", out var json))
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        return baseTags
            .Concat(links.SelectMany(link => link.Tags))
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static (string GameId, string GameTitle) ResolveGameOverride(
        Dictionary<string, string>? overrides,
        string baseGameId,
        string baseGameTitle
    )
    {
        if (overrides is not null && overrides.TryGetValue("game", out var json))
        {
            var pair = JsonSerializer.Deserialize<GameLinkOverride>(json);
            return (pair?.GameId ?? string.Empty, pair?.GameTitle ?? string.Empty);
        }
        return (baseGameId, baseGameTitle);
    }

    private static ItemRow ReadItemRow(DbDataReader reader)
    {
        var capturedOrdinal = reader.GetOrdinal("captured_at");
        return new(
            Id: reader.GetString(reader.GetOrdinal("id")),
            Category: reader.GetString(reader.GetOrdinal("category")),
            Title: reader.GetString(reader.GetOrdinal(TitleField)),
            Creator: reader.GetString(reader.GetOrdinal("creator")),
            SourceUri: reader.GetString(reader.GetOrdinal("source_uri")),
            GameId: reader.GetString(reader.GetOrdinal("game_id")),
            GameTitle: reader.GetString(reader.GetOrdinal("game_title")),
            ExternalHint: reader.GetString(reader.GetOrdinal("external_hint")),
            Tags: JsonSerializer.Deserialize<string[]>(reader.GetString(reader.GetOrdinal("tags"))) ?? [],
            Favorite: reader.GetInt64(reader.GetOrdinal("favorite")) != 0,
            Rating: reader.GetInt32(reader.GetOrdinal("rating")),
            Notes: reader.GetString(reader.GetOrdinal("notes")),
            CapturedAt: ParseOptionalTimestamp(
                reader.IsDBNull(capturedOrdinal) ? null : reader.GetString(capturedOrdinal)
            ),
            CreatedAt: ParseTimestamp(reader.GetString(reader.GetOrdinal("created_at")))
        );
    }

    private static GalleryAssetRecord ReadAssetRecord(
        DbDataReader reader,
        IReadOnlyList<GalleryObservationRecord> observations
    )
    {
        var capturedOrdinal = reader.GetOrdinal("captured_at");
        return new(
            Id: reader.GetString(reader.GetOrdinal("id")),
            ItemId: reader.GetString(reader.GetOrdinal(ItemIdCol)),
            PageIndex: reader.GetInt32(reader.GetOrdinal("page_index")),
            Sha256: reader.GetString(reader.GetOrdinal("sha256")),
            Md5: reader.GetString(reader.GetOrdinal("md5")),
            Width: reader.GetInt32(reader.GetOrdinal("width")),
            Height: reader.GetInt32(reader.GetOrdinal("height")),
            AspectBucket: reader.GetString(reader.GetOrdinal("aspect_bucket")),
            Format: reader.GetString(reader.GetOrdinal("format")),
            SizeBytes: reader.GetInt64(reader.GetOrdinal("size_bytes")),
            DominantColor: reader.GetString(reader.GetOrdinal("dominant_color")),
            Caption: reader.GetString(reader.GetOrdinal("caption")),
            CapturedAt: ParseOptionalTimestamp(
                reader.IsDBNull(capturedOrdinal) ? null : reader.GetString(capturedOrdinal)
            ),
            Observations: observations
        );
    }

    private static void AddToMap<T>(Dictionary<string, List<T>> map, string key, T value)
    {
        if (!map.TryGetValue(key, out var list))
        {
            list = [];
            map[key] = list;
        }
        list.Add(value);
    }

    private static DateTimeOffset? ParseOptionalTimestamp(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : ParseTimestamp(text);

    private static DateTimeOffset ParseTimestamp(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private static string? FormatOptionalTimestamp(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private IDataProtector Protector(string provider, string externalId) =>
        protection.CreateProtector("LazyTuiHub.Gallery.Bindings", originsNode.CurrentSpace, provider, externalId);

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Callers pass static SQL literals and bind all runtime values as parameters."
    )]
    private SqliteCommand Command(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] values
    )
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.AddValue(AccountParam, itemsNode.CurrentSpace);
        foreach (var (name, value) in values)
            command.AddValue(name, value ?? DBNull.Value);
        return command;
    }

    internal sealed record MediaAssetLocation(
        string AssetId,
        string ItemId,
        string Sha256,
        string Format,
        string? ActivePath
    );

    private sealed record GameLinkOverride(string GameId, string GameTitle);

    private sealed record ItemRow(
        string Id,
        string Category,
        string Title,
        string Creator,
        string SourceUri,
        string GameId,
        string GameTitle,
        string ExternalHint,
        string[] Tags,
        bool Favorite,
        int Rating,
        string Notes,
        DateTimeOffset? CapturedAt,
        DateTimeOffset CreatedAt
    );
}
